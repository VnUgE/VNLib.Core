/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: WebserverBase.cs
*
* WebserverBase.cs is part of VNLib.WebServer which is part of the larger 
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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;

using VNLib.Net.Http;
using VNLib.Plugins.Essentials.ServiceStack;
using VNLib.Plugins.Essentials.ServiceStack.Construction;
using VNLib.Utils.Extensions;
using VNLib.Utils.Logging;
using VNLib.Utils.Memory;

using VNLib.WebServer.Config;
using VNLib.WebServer.Hosting;
using VNLib.WebServer.Hosting.Middleware.Config;
using VNLib.WebServer.Hosting.Middleware.Logging;
using VNLib.WebServer.Hosting.Middleware.Terminal;
using VNLib.WebServer.RuntimeLoading;
using VNLib.WebServer.Utils;

using VNLib.WebServer.Application.Compression;
using VNLib.WebServer.Application.Config.Model;
using VNLib.WebServer.Application.Middlewares;
using VNLib.WebServer.Application.Transport;
using VNLib.WebServer.Application.VirtualHosts;

namespace VNLib.WebServer.Application
{
    public sealed class Webserver: IDynamicHostService
    {
        [DynamicServiceConfig]
        public IHostConfig Config { get; set; } = null!;

        [DynamicServiceLog]
        public ILogProvider Logger { get; set; } = null!;

        private ProcessArguments procArgs;
        private TcpServerLoader TcpConfig; 
        private HttpServiceStack? _serviceStack;

        private HttpServiceStack ConfigureServiceStack()
        {
            HttpConfig http = GetHttpConfig();

            VirtualHostConfig[] virtualHosts = GetAllVirtualHosts();

            Logger.Verbose("Discovered {count} virtual hosts. Configuring service stack...", virtualHosts.Length);

            HttpServiceStackBuilder builder = new HttpServiceStackBuilder()
                .WithBuiltInHttp(TcpConfig.ReduceBindingsForGroups, http)
                .WithDomain(domain =>
                {
                    domain.WithServiceGroups(vh =>
                    {
                        /*
                         * Must pass the virtual host configuration as the state object
                         * so transport providers can be loaded from a given virtual host
                         */
                        virtualHosts.ForEach(vhConfig => vh.WithVirtualHost(vhConfig, vhConfig));
                    });
                });

            PrintLogicalRouting(virtualHosts);

            return builder.Build();
        }

        private VirtualHostConfig[] GetAllVirtualHosts()
        {
            ILogProvider log = Logger;

            LinkedList<VirtualHostConfig> configs = new();

            try
            {
                int index = 0;

                //Enumerate all virtual host configurations
                foreach (VirtualHostServerConfig vhConfig in GetVirtualHosts())
                {

                    VirtualHostConfig conf = JsonWebConfigBuilder.GetBaseConfig(vhConfig, log);

                    //Configure event hooks
                    conf.EventHooks = new VirtualHostHooks(conf);

                    //Init middleware stack
                    conf.CustomMiddleware.Add(new MainServerMiddleware(log, conf, vhConfig.ForcePortCheck));

                    /*
                     * In benchmark mode, skip other middleware that might slow connections down
                     */
                    if (vhConfig.Benchmark?.Enabled == true)
                    {
                        conf.CustomMiddleware.Add(new BenchmarkMiddleware(vhConfig.Benchmark));
                        log.Information("BENCHMARK: Enabled for virtual host {vh}", conf.Hostnames);
                    }
                    else
                    {
                        /*
                         * We only enable cors if the configuration has a value for the allow cors property.
                         * The user may disable cors totally, deny cors requests, or enable cors with a whitelist
                         * 
                         * Only add the middleware if the confg has a value for the allow cors property
                         */
                        if (vhConfig.Cors?.Enabled == true)
                        {
                            conf.CustomMiddleware.Add(new CORSMiddleware(log, vhConfig.Cors));
                        }

                        //Add whitelist middleware if the configuration has a whitelist
                        if (conf.WhiteList != null)
                        {
                            conf.CustomMiddleware.Add(new IpWhitelistMiddleware(log, conf.WhiteList));
                        }

                        //Add blacklist middleware if the configuration has a blacklist
                        if (conf.BlackList != null)
                        {
                            conf.CustomMiddleware.Add(new IpBlacklistMiddleware(log, conf.BlackList));
                        }

                        //Add tracing middleware if enabled
                        if (vhConfig.RequestTrace)
                        {
                            conf.CustomMiddleware.Add(new ConnectionLogMiddleware(log));
                        }
                    }

                    if (!conf.RootDir.Exists)
                    {
                        conf.RootDir.Create();
                    }

                    configs.AddLast(conf);

                    index++;
                }
            }
            catch (KeyNotFoundException kne)
            {
                throw new ServerConfigurationException("Missing required configuration variables", kne);
            }
            catch (FormatException fe)
            {
                throw new ServerConfigurationException("Failed to parse IP address", fe);
            }

            return configs.ToArray();
        }

        private VirtualHostServerConfig[] GetVirtualHosts()
        {
            VirtualHostServerConfig[]? hosts = Config.GetConfigProperty<VirtualHostServerConfig[]>("virtual_hosts");
            if (hosts is null)
            {
                Logger.Warn("No virtual hosts array was defined. Continuing without hosts");
                return [];
            }

            //Only get enabled hosts
            return hosts
                .Where(static conf => conf != null)
                .Where(static conf => conf.Enabled)
                .ToArray();
        }

        private HttpConfig GetHttpConfig()
        {
            try
            {
                HttpGlobalConfig? gConf = Config.GetConfigProperty<HttpGlobalConfig>();
                Validate.EnsureNotNull(gConf, "Missing required HTTP configuration variables");

                //Attempt to load the compressor manager, if null, compression is disabled
                IHttpCompressorManager? compressorManager = HttpCompressor.LoadOrDefaultCompressor(procArgs, gConf.Compression, Config, Logger);

                IHttpMemoryPool memPool = MemoryPoolManager.GetHttpPool(procArgs.ZeroAllocations, MemoryUtil.Shared);

                HttpConfig conf = new(Encoding.ASCII)
                {
                    ActiveConnectionRecvTimeout     = gConf.RecvTimeoutMs,
                    CompressorManager               = compressorManager,
                    ConnectionKeepAlive             = TimeSpan.FromMilliseconds(gConf.KeepAliveMs),
                    CompressionLimit                = gConf.Compression.CompressionMax,
                    CompressionMinimum              = gConf.Compression.CompressionMin,
                    DebugPerformanceCounters        = procArgs.HasArgument("--http-counters"),
                    DefaultHttpVersion              = HttpHelpers.ParseHttpVersion(gConf.DefaultHttpVersion),
                    MaxFormDataUploadSize           = gConf.MultipartMaxSize,
                    MaxUploadSize                   = gConf.MaxEntitySize,
                    MaxRequestHeaderCount           = gConf.MaxRequestHeaderCount,
                    MaxOpenConnections              = gConf.MaxConnections,
                    MaxUploadsPerRequest            = gConf.MaxUploadsPerRequest,
                    SendTimeout                     = gConf.SendTimeoutMs,
                    ServerLog                       = Logger,
                    MemoryPool                      = memPool,

                    RequestDebugLog                 = procArgs.LogHttp ? Logger : null,

                    //Buffer config update
                    BufferConfig = new()
                    {
                        RequestHeaderBufferSize     = gConf.RequestHeaderBufSize,
                        ResponseHeaderBufferSize    = gConf.ResponseHeaderBufSize,
                        FormDataBufferSize          = gConf.MultipartMaxBufSize,

                        //Align response buffer size with transport buffer to avoid excessive copy
                        ResponseBufferSize          = TcpConfig.TcpTxBufferSize, 

                        /*
                         * Chunk buffers are written to the transport when they are fully accumulated. These buffers
                         * should be aligned with the transport sizes. It should also be large enough not to put too much
                         * back pressure on compressors. This buffer will be segmented into smaller buffers if it has to
                         * at the transport level, but we should avoid that if possible due to multiple allocations and 
                         * copies.
                         * 
                         * Aligning chunk buffer to the transport buffer size is the easiest solution to avoid excessive
                         * copies
                         */
                        ChunkedResponseAccumulatorSize = compressorManager != null ? TcpConfig.TcpTxBufferSize : 0
                    },

                };

                Validate.Assert(
                    condition: conf.DefaultHttpVersion != HttpVersion.None,
                    message: "Your default HTTP version is invalid, specify an RFC formatted http version 'HTTP/x.x'"
                );

                return conf;
            }
            catch (KeyNotFoundException kne)
            {
                Logger.Error("Missing required HTTP configuration variables {var}", kne.Message);
                throw new ServerConfigurationException("Missing required http variables. Cannot continue");
            }
        }
     
        private void PrintLogicalRouting(VirtualHostConfig[] hosts)
        {
            const string header =@" 
===================================================
          --- HTTP Service Domain ---

    {enabledRoutes} routes enabled  
";

            VariableLogFormatter sb = new(Logger, LogLevel.Information);
            sb.AppendFormat(header, hosts.Length);

            foreach (VirtualHostConfig host in hosts)
            {
                sb.AppendLine();

                sb.AppendFormat("Virtual Host: {hostnames}\n", (object)host.Hostnames);
                sb.AppendFormat(" Root directory {rdir}\n", host.RootDir);
                sb.AppendLine();

                //Print interfaces
               
                string[] interfaces = host.Transports
                    .Select(i =>$" - {i.Address}:{i.Port} TLS={i.Ssl}, Client cert={i.ClientCertRequired}, OS Ciphers={i.UseOsCiphers}")
                    .ToArray();

                sb.AppendLine(" Interfaces:");
                sb.AppendFormat("{interfaces}", string.Join("\n", interfaces));
                sb.AppendLine();

                sb.AppendLine(" Options:");
                sb.AppendFormat(" - Whitelist: {wl}\n", host.WhiteList);
                sb.AppendFormat(" - Blacklist: {bl}\n", host.BlackList);
                sb.AppendFormat(" - Path filter: {filter}\n", host.PathFilter);
                sb.AppendFormat(" - Cache default time: {cache}\n", host.CacheDefault);
                sb.AppendFormat(" - Cached error files: {files}\n", host.FailureFiles?.Select(static p => (int)p.Key));
                sb.AppendFormat(" - Downstream servers: {dsServers}\n", host.DownStreamServers);
                sb.AppendFormat(" - Middlewares loaded: {mw}\n", host.CustomMiddleware.Count);
                sb.AppendFormat(" - Http cache: {httpcache}", host.FileCacheHeaders?.Select(static kv => kv.Key));
                sb.AppendLine();

                sb.Flush();
            }
        }
      
        /// <inheritdoc/>
        public void OnLoad()
        {
            Logger.Information("Configuring HTTP service stack.");

            procArgs = new(Environment.GetCommandLineArgs());

            TcpConfig = new(Config, procArgs, Logger);

            _serviceStack = ConfigureServiceStack();
        }

        /// <inheritdoc/>
        public void Activate()
        {
            Logger.Information("Activating HTTP service stack.");

            /* Since this API is used internally, knowing the order of operations is a bug, not a runtime accident */
            Debug.Assert(_serviceStack != null, "Server was not configured");

            try
            {
                _serviceStack.StartServers();
            }
            catch (SocketException se) when (se.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                Logger.Fatal("Failed to start servers, address already in use");
                throw;
            }
            catch (SocketException se)
            {
                Logger.Fatal(se, "Failed to start servers due to a socket exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public void Deactivate()
        {
            try
            {               
                Debug.Assert(_serviceStack != null, "Server was not configured");               

                //Stop the server and wait synchronously
                _serviceStack.StopAndWaitAsync()
                    .GetAwaiter()
                    .GetResult();
            }
            finally
            {
                _serviceStack?.Dispose();
            }
        }

        // Handle console events
        [DynamicServiceConsoleHandler]
        public void OnConsoleCommand(string[] s, TextReader input, TextWriter output)
        {
            if (_serviceStack is null)
            {
                return;
            }

            switch (s[0].ToLowerInvariant())
            {
                case "collect":
                    CollectCache(_serviceStack);
                    GC.Collect(2, GCCollectionMode.Forced, blocking: false, compacting: true);
                    GC.WaitForFullGCComplete();

                    Logger.Information("Manual garbage collection completed");
                    break;

                case "help":
                    output.WriteLine(
@"
Http Server Help:
    collect 
      performs a manual server cache purge then a .NET garbage collection
");
                    break;

            }
        }

        private static void CollectCache(HttpServiceStack controller)
          => controller.Servers.ForEach(static server => (server as HttpServer)!.CacheClear());     
       
    }
}
