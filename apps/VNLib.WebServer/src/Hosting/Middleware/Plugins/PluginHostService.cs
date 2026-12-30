/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: PluginServiceMiddleware.cs 
*
* PluginServiceMiddleware.cs is part of VNLib.WebServer which is part of the larger 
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
using System.Collections.Generic;
using System.IO;

using VNLib.Plugins.Essentials.ServiceStack.Plugins;
using VNLib.Plugins.Essentials.ServiceStack.Plugins.Ipc;
using VNLib.Plugins.Runtime.Batteries;
using VNLib.Plugins.Runtime.Construction;
using VNLib.Plugins.Runtime.Events;
using VNLib.Utils.Logging;
using VNLib.WebServer.Config;
using VNLib.WebServer.Config.Model;
using VNLib.WebServer.Hosting.Middleware.Config;
using VNLib.WebServer.Hosting.Middleware.Logging;
using VNLib.WebServer.Hosting.Middleware.Terminal;
using VNLib.WebServer.Plugins;
using VNLib.WebServer.RuntimeLoading;

namespace VNLib.WebServer.Hosting.Middleware.Plugins
{
    internal sealed class PluginHostService : IDynamicHostService
    {
        private const string PLUGIN_DATA_TEMPLATE =
@"
Plugin summary: 
- Enabled: {enabled}
- Binary dir: {dir}
- Config dir: {conf}
- Hot reload: {hr}
- Reload delay: {delay}s
- IPC shared memory: {status}
- IPC reserved regions: {regions}
";
        private readonly PluginConsoleEventHandler _consoleHandler = new();

        private PluginSharedMemoryProvider? _pluginSharedMem;
        private PluginManager? _plugins;
        private bool _loadConcurrent;
       
        internal List<IPluginEventListener> ExternalListeners = [];

        // Injected log service
        [DynamicServiceLog]
        public ILogProvider Logger { get; set; } = null!;

        // Injected host config
        [DynamicServiceConfig]
        public IHostConfig HostConfig { get; set; } = null!;

        public void OnLoad()
        {
            ProcessArguments args = new(Environment.GetCommandLineArgs());

            _loadConcurrent = args.HasArgument("--sequential-load");

            // Prepare optional plugin loading middleware
            if (args.HasArgument("--no-plugins"))
            {
                Logger.Information("Plugin loading disabled by command line.");
            }
            else if (HostConfig.GetConfigProperty<ServerPluginConfig>() is ServerPluginConfig spc && spc.Enabled)
            {              
                // Load plugin configuration reader from the host config with
                // optional plugin configuration directory
                IPluginConfigReader configReader = PluginConfigLoader.CreateConfigReader(
                    hostConfig: HostConfig.GetDocumentRoot(),
                    configDir: spc.ConfigDir
                );               

                // If IPC shared memory is enabled, add it to the event handler list
                if (spc.IpcSharedMem is PluginSharedMemoryJson psmc && psmc.Enabled)
                {
                    _pluginSharedMem = new(psmc.GetConfig());

                    // Add the listener to the store
                    ExternalListeners.Add(_pluginSharedMem.GetListener());
                }

                PluginStack ps = new(
                    resolver: new PluginAssemblyResolver(spc, Logger),
                    debugLog: Logger,
                    listeners: [

                        // Config initializer must be added first to handle config events before other listeners
                        new PluginConfigInitializer(configReader),
                        _consoleHandler,

                        // Add any external listeners last
                        ..ExternalListeners
                    ]
                );

                Logger.Information(
                    PLUGIN_DATA_TEMPLATE,
                    true,
                    spc.Path,
                    spc.HotReload,
                    spc.ReloadDelaySec,
                    spc.ConfigDir ?? "(local)",
                    spc.IpcSharedMem?.Enabled == true ? $"({spc.IpcSharedMem.MinRegionSize}, {spc.IpcSharedMem.MaxRegionSize})" : "Disabled",
                    spc.IpcSharedMem?.Enabled == true ? spc.IpcSharedMem.ReservedRegions : "[]"
                );

                if (spc.HotReload)
                {
                    Logger.Warn("Plugin hot-reload is not recommended for production deployments!");
                }

                _plugins = new(pluginStack: ps, debugLog: Logger);
            }
            else
            {
                Logger.Information("Plugin loading disabled via configuration flag");
            }
        }

        /// <inheritdoc/>
        public void Activate() => _plugins?.LoadPlugins(_loadConcurrent);

        /// <inheritdoc/>
        public void Deactivate()
        {
            try
            {
                _plugins?.UnloadPlugins();
            }
            finally
            {
                _pluginSharedMem?.Dispose();
                _plugins?.Dispose();
            }
        }

        // Handle console events
        [DynamicServiceConsoleHandler]
        public void OnConsoleCommand(string[] s, TextReader input, TextWriter output)
        {
            // Plugins weren't loaded/configured
            if (_plugins is null)
            {
                return;
            }

            switch (s[0].ToLowerInvariant())
            {
                //handle plugin command directly
                case "p":
                    {
                        if (s.Length < 3)
                        {
                            output.WriteLine("Plugin name and command are required");
                            break;
                        }

                        string message = string.Join(' ', s[2..]);

                        if (!TrySendPluginCommand(output, s[1], message))
                        {
                            output.WriteLine("Plugin not found");
                            output.WriteLine(
                                "Available plugins: {0}",
                                string.Join(", ", _consoleHandler.GetEnabledNames())
                            );
                        }
                    }
                    break;

                case "cmd":
                    {
                        if (s.Length < 2)
                        {
                            output.WriteLine("Plugin name is required");
                            break;
                        }

                        if (!_consoleHandler.IsEnabled(s[1]))
                        {
                            output.WriteLine("Plugin not found or does not support console commands");
                            output.WriteLine(
                               "Available plugins: {0}",
                               string.Join(", ", _consoleHandler.GetEnabledNames())
                            );
                            break;
                        }

                        //Enter plugin command loop
                        EnterPluginLoop(input, output, s[1]);
                    }
                    break;
                case "reload":
                    {
                        try
                        {
                            //Reload all plugins
                            _plugins.ReloadPlugins(false);
                            output.WriteLine("Plugins reloaded successfully");
                        }
                        catch (Exception ex)
                        {
                            Logger.Error(ex, "Failed to reload plugins");
                        }
                    }
                    break;

                case "help":
                    output.WriteLine(
@" 
Plugin help:
    p  <plugin-name> <command> 
       Sends a command to a plugin   
    
    cmd <plugin-name>
       Enters a command loop for the specified plugin
    
    reload
       Reloads all plugins");
                    break;
            }
        }

        private bool TrySendPluginCommand(           
            TextWriter output,
            string pluginName,
            string command
        )
        {
            try
            {
                return _consoleHandler.SendConsoleCommand(pluginName, command);
            }
            catch (Exception ex)
            {
                output.WriteLine("Plugin {0} command failed.\n{1}", pluginName, ex);
                return true;
            }
        }

        /*
         * Function scopes commands as if the user is writing directly to 
         * the plugin. All commands are passed to the plugin manager for
         * processing.
         */
        private void EnterPluginLoop(
            TextReader input,
            TextWriter output,
            string pluginName
        )
        {
            output.WriteLine("Entering plugin {0}. Type 'exit' or 'quit' to leave", pluginName);

            while (true)
            {
                output.Write("{0}> ", pluginName);

                string? cmdText = input.ReadLine();

                if (string.IsNullOrWhiteSpace(cmdText))
                {
                    output.WriteLine("Please enter a command or type 'exit' to leave");
                    continue;
                }

                switch (cmdText.ToLower(null))
                {
                    case "quit": // Support quit but do not advertise it
                    case "exit":
                        output.WriteLine("Exiting plugin {0}", pluginName);
                        return;
                }

                // Exec command
                if (!TrySendPluginCommand(output, pluginName, cmdText))
                {
                    output.WriteLine("Plugin does not exist or has unloaded exiting loop");
                    break;
                }
            }
        }
    }
}
