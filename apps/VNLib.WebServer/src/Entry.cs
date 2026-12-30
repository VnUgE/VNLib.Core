/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: Entry.cs 
*
* Entry.cs is part of VNLib.WebServer which is part of the larger 
* VNLib collection of libraries and utilities.
*
* VNLib.WebServer is free software: you can redistribute it and/or modify 
* it under the terms of the GNU General Public License as published
* by the Free Software Foundation, either version 2 of the License,
* or (at your option) any later version.
*
* VNLib.WebServer is distributed in the hope that it will be useful,
* but WITHOUT ANY WARRANTY; without even the implied warranty of
* MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU 
* General Public License for more details.
*
* You should have received a copy of the GNU General Public License 
* along with VNLib.WebServer. If not, see http://www.gnu.org/licenses/.
*/

using System;
using System.IO;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using System.Threading;

using VNLib.Hashing;
using VNLib.Hashing.Native.MonoCypher;
using VNLib.Utils.IO;
using VNLib.Utils.Logging;
using VNLib.Utils.Memory;
using VNLib.WebServer.Config;
using VNLib.WebServer.Hosting;
using VNLib.WebServer.Hosting.Middleware;
using VNLib.WebServer.Hosting.Middleware.Config;
using VNLib.WebServer.Hosting.Middleware.Logging;
using VNLib.WebServer.Hosting.Middleware.Plugins;
using VNLib.WebServer.Hosting.Middleware.Terminal;
using VNLib.WebServer.RuntimeLoading;

namespace VNLib.WebServer
{
    static class Entry
    {
        const string STARTUP_MESSAGE =
@"VNLib.WebServer - runtime host Copyright (C) Vaughn Nugent
This program comes with ABSOLUTELY NO WARRANTY.
Licensing for this software and other libraries can be found at https://www.vaughnnugent.com/resources/software
Starting...
";

        private static readonly DirectoryInfo EXE_DIR = new(Environment.CurrentDirectory);

        private const string DEFAULT_CONFIG_PATH = "config.json";
        private const int EXIT_SUCCESS = 0;
        private const int EXIT_ERROR = 1;

        static int Main(string[] args)
        {
            ProcessArguments procArgs = new(args);

            //Print the help menu
            if (args.Length == 0 || procArgs.HasArgument("-h") || procArgs.HasArgument("--help"))
            {
                PrintHelpMenu();
                return EXIT_SUCCESS;
            }

            Console.WriteLine(STARTUP_MESSAGE);

            //Init log config builder
            ServerLogBuilder logBuilder = new();
            logBuilder.BuildForConsole(procArgs);

            //try to load the json configuration file
            IHostConfig? config = LoadConfig(procArgs);
            if (config is null)
            {
                logBuilder.AppLogConfig
                    .CreateLogger()
                    .Fatal("Failed to load configuration data. Cannot continue");

                return EXIT_ERROR;
            }

            //Build logs from config
            logBuilder.BuildFromConfig(config);

            //Create the logger
            using ServerLogger logger = logBuilder.GetLogger();

            //Dump config to console
            if (procArgs.HasArgument("--dump-config"))
            {
                DumpConfig(config.GetDocumentRoot(), logger);
            }

#if !DEBUG
            if (procArgs.LogHttp)
            {
                logger.AppLog.Warn("HTTP Logging is only enabled in builds compiled with DEBUG symbols");
            }
#endif

            if (procArgs.ZeroAllocations && !MemoryUtil.Shared.CreationFlags.HasFlag(HeapCreation.GlobalZero))
            {
                logger.SysLog.Debug("Zero allocation flag was set, but the shared heap was not created with the GlobalZero flag, consider enabling zero allocations globally");
            }

            Config.Model.DynamicHostServiceConfig? srvConf = config.GetConfigProperty<Config.Model.DynamicHostServiceConfig>();
            if (srvConf is null)
            {
                logger.SysLog.Fatal("No host services were configured, nothing to do");
                return EXIT_ERROR;
            }

            // Default to true to avoid deadlock if host service fails to attach
            using ManualResetEvent shutdownEvent = new(initialState: true);

            // Main service runner/loader
            using DynamicHostServiceManager dsm = new()
            {
                Services = srvConf.ToServices(AssemblyLoadContext.Default), // Capture current default ALC as service ALC

                // Inject internal services 
                InternalServices = [ 
                    new HostService(shutdownEvent),     // Host service does host work and event handling
                    new PluginHostService(), 
                    new CommandListenerService()
                ],

                Middleware = [
                    new DynamicHostServiceDebugMiddleware(logger.SysLog),
                    new DynamicServiceConfigMiddleware(config),
                    new DynamicHostServiceLoggerMiddleware(logger.AppLog),
                    new DynamicServiceConsoleMiddleware(),   // Support shims for console handler, must be set to connect console service
                    new PluginServiceSupportMiddleware()     // Support shims for plugin service, must be set to connect plugins to services
                ]
            };

            if (!InitializeManager(dsm, logger.SysLog))
            {
                return EXIT_ERROR;
            }
           
            if (!LoadServices(dsm, logger.SysLog))
            {
                return EXIT_ERROR;
            }

            if (!ActivateServices(dsm, logger.SysLog))
            {
                return EXIT_ERROR;
            }

            logger.SysLog.Information("Main thread waiting for exit signal, press ctrl + c to exit");

#if DEBUG

            /*
             * In debug mode, the caller can specify the --dev-test flag to prevent the main thread from blocking
             * and allow the process to exit immediately after starting the server. 
             * 
             * The exit code can be used to determine if the server started successfully or not
             * 
             * The delay gives some time for listener threads to start and bind before exiting
             */
            if (procArgs.HasArgument("--dev-test"))
            {
                logger.SysLog.Information("Dev-test mode enabled, exiting immediately");
                shutdownEvent.WaitOne(200);
            }
            else
            {              
                shutdownEvent.WaitOne();
            }
#else
            //Wait for user signal to exit
            shutdownEvent.WaitOne();
#endif

            return DeactivateServices(dsm, logger.SysLog) 
                ? EXIT_SUCCESS
                : EXIT_ERROR;
        }

        private static bool InitializeManager(DynamicHostServiceManager srv, ILogProvider logger)
        {
            try
            {
                srv.Initialize();                
                return true;
            }           
            catch (Exception ex) when (ex.InnerException is ServerConfigurationException sce)
            {
                logger.Fatal("Failed to configure host environment. Reason: {sce}", sce.Message);
            }
            catch (Exception ex)
            {
                logger.Fatal(ex, "Failed to configure host environment");
            }

            return false;
        }

        private static bool LoadServices(DynamicHostServiceManager srv, ILogProvider logger)
        {
            try
            {               
                srv.LoadServices();
                return true;
            }
            catch (ServerConfigurationException sce) when (sce.InnerException is not null)
            {
                logger.Fatal("Failed to load host services. Reason: {sce}", sce.InnerException.Message);
            }
            catch (ServerConfigurationException sce)
            {
                logger.Fatal("Failed to load host services. Reason: {sce}", sce.Message);
            }
            catch (Exception ex) when (ex.InnerException is ServerConfigurationException sce)
            {
                logger.Fatal("Failed to load host services. Reason: {sce}", sce.Message);
            }
            catch (Exception ex)
            {
                logger.Fatal(ex, "Failed to load host services.");
            }

            return false;
        }

        private static bool ActivateServices(DynamicHostServiceManager srv, ILogProvider logger)
        {
            try
            {
                srv.ActivateServices();
                return true;
            }            
            catch (Exception ex)
            {
                logger.Fatal(ex, "Failed to activate services.");
            }

            return false;
        }

        private static bool DeactivateServices(DynamicHostServiceManager srv, ILogProvider logger)
        {
            try
            {
                srv.DeactivateServices();

                //Wait for all plugins to unload and cleanup (temporary)
                Thread.Sleep(500);

                return true;
            }
            catch (Exception ex)
            {
                logger.Fatal(ex, "Exception occurred while deactivating services");
            }

            return false;
        }      

        private static void PrintHelpMenu()
        {
            const string TEMPLATE =
@$"
    VNLib.WebServer Copyright (C) 2026 Vaughn Nugent

    A high-performance, cross-platform, single process, reference webserver built on the .NET 8.0 Core runtime.

    Option flags:
        --config         <path>     - Specifies the path to the configuration file (relative or absolute) use '--' to read from stdin
        --input-off                 - Disables the STDIN listener, no runtime commands will be processed
        --inline-scheduler          - Enables inline scheduling for TCP transport IO processing (not available when using TLS)
        --no-plugins                - Disables loading of dynamic plugins
        --log-http                  - Enables logging of HTTP request and response headers to the system logger (debug builds only)
        --log-transport             - Enables logging of transport events to the system logger (debug builds only)
        --dump-config               - Dumps the JSON configuration to the console during loading
        --compression-off           - Disables dynamic response compression
        --zero-alloc                - Forces all http/tcp memory pool allocations to be zeroed before use (reduced performance)
        --sequential-load           - Loads all plugins sequentially (default is concurrently)
        --no-reuse-socket           - Disables socket reuse for TCP connections (Windows only)
        --reuse-address             - Enables address reuse for TCP connections
        -h, --help                  - Prints this help menu
        -t, --threads    <num>      - Specifies the number of socket accept threads. Defaults to processor count
        -s, --silent                - Disables all console logging
        -v, --verbose               - Enables verbose logging
        -d, --debug                 - Enables debug logging for the process and all plugins
        -vv                         - Enables very verbose logging (attaches listeners for app-domain events and logs them to the output)

    Your configuration file must be a JSON or YAML encoded file and be readable to the process. You may consider keeping it in a safe 
    location outside the application and only readable to this process. The file must have a valid extension of .json or .yaml/.yml.

    You should disable hot-reload for production environments, for security and performance reasons.

    You may consider using the --input-off flag to disable STDIN listening for production environments for security reasons.

    Optional environment variables:
        {MemoryUtil.SHARED_HEAP_FILE_PATH} - Specifies the path to the native heap allocator library
        {MemoryUtil.SHARED_HEAP_ENABLE_DIAGNOSTICS_ENV} - Enables heap diagnostics for the shared heap 1 = enabled, 0 = disabled
        {MemoryUtil.SHARED_HEAP_GLOBAL_ZERO} - Enables zeroing of all allocations from the shared heap 1 = enabled, 0 = disabled
        {MemoryUtil.SHARED_HEAP_RAW_FLAGS} - Raw flags to pass to the shared heap allocator's HeapCreate function, hexadecimal encoded
        {VnArgon2.ARGON2_LIB_ENVIRONMENT_VAR_NAME} - Specifies the path to the Argon2 native library
        {MonoCypherLibrary.MONOCYPHER_LIB_ENVIRONMENT_VAR_NAME} - Specifies the path to the Monocypher native library

    Usage:
        VNLib.WebServer --config <path> ... (other options)     #Starts the server from the configuration (basic usage)

";
            Console.WriteLine(TEMPLATE);
        }

        #region config

        /// <summary>
        /// Initializes the configuration DOM from the specified cmd args 
        /// or the default configuration path
        /// </summary>
        /// <param name="args">The command-line-arguments</param>
        /// <returns>A new <see cref="JsonDocument"/> that contains the application configuration</returns>
        private static IHostConfig? LoadConfig(ProcessArguments args)
        {
            //Get the config path or default config
            string configPath = args.GetArgument("--config") ?? Path.Combine(EXE_DIR.FullName, DEFAULT_CONFIG_PATH);

            //Allow reading from stdin
            return configPath == "--" 
                ? JsonServerConfig.FromStdin() 
                : JsonServerConfig.FromFile(configPath);
        }       

        private static void DumpConfig(JsonElement doc, ServerLogger logger)
        {
            //Dump the config to the console
            using VnMemoryStream ms = new();
            using (Utf8JsonWriter writer = new(ms, new() { Indented = true }))
            {
                doc.WriteTo(writer);
            }

            string json = Encoding.UTF8.GetString(ms.AsSpan());
            logger.AppLog.Information("Dumping configuration to console...\n{c}", json);
        }

        #endregion

    }
}
