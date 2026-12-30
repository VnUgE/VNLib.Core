/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: HostService.cs 
*
* HostService.cs is part of VNLib.WebServer which is part of the larger 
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
using System.Runtime.ExceptionServices;
using System.Threading;

using VNLib.Utils;
using VNLib.Utils.Logging;
using VNLib.Utils.Memory;
using VNLib.Utils.Memory.Diagnostics;
using VNLib.WebServer.Hosting.Middleware.Logging;
using VNLib.WebServer.Hosting.Middleware.Terminal;

namespace VNLib.WebServer.Hosting
{
    internal sealed class HostService(ManualResetEvent mainThreadMre) : IDynamicHostService
    {
        [DynamicServiceLog]
        public ILogProvider Logger { get; set; }

        /// <inheritdoc/>
        public void OnLoad() => InitAppDomainListener();

        /// <inheritdoc/>
        public void Activate()
        {
            // Register console cancel to cause cleanup
            Console.CancelKeyPress += (object? sender, ConsoleCancelEventArgs e) =>
            {
                Logger.Information("Interrupt signal received, shutting down...");

                e.Cancel = true;
                mainThreadMre.Set();
            };

            // Set to non-signaled to arm reset event
            mainThreadMre.Reset();
        }

        /// <inheritdoc/>
        public void Deactivate() { }

        private void InitAppDomainListener()
        {
            AppDomain currentDomain = AppDomain.CurrentDomain;
            currentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e)
            {
                Logger.Fatal("UNHANDLED APPDOMAIN EXCEPTION \n {e}", e);
            };

            ArgumentList args = ArgumentList.CaptureCurrentArgs();

            //If double verbose is specified, log app-domain messages
            if (args.HasArgument("-vv"))
            {
                Logger.Verbose("Double verbose mode enabled, registering app-domain listeners");

                currentDomain.FirstChanceException += delegate (object? sender, FirstChanceExceptionEventArgs e)
                {
                    Logger.Verbose(e.Exception, "Exception occurred in app-domain ");
                };

                currentDomain.AssemblyLoad += delegate (object? sender, AssemblyLoadEventArgs args)
                {
                    Logger.Verbose(
                        "Assembly loaded {asm} to appdomain {domain} from\n{location}",
                        args.LoadedAssembly.FullName,
                        currentDomain.FriendlyName,
                        args.LoadedAssembly.Location
                    );
                };

                currentDomain.DomainUnload += delegate (object? sender, EventArgs e)
                {
                    Logger.Verbose("Domain {domain} unloaded", currentDomain.FriendlyName);
                };
            }
        }

        [DynamicServiceConsoleHandler]
        public void OnConsoleEvent(string[] args, TextReader input, TextWriter output)
        {
            switch (args[0].ToLowerInvariant())
            {
                case "memstats" when Logger.IsEnabled(LogLevel.Debug):
                    {
                        //Collect gc info for managed heap stats
                        GCMemoryInfo mi = GC.GetGCMemoryInfo();

                        Logger.Debug(ManagedHeapStatsTemplate,
                            GC.CollectionCount(0),
                            GC.CollectionCount(1),
                            GC.CollectionCount(2),
                            mi.HighMemoryLoadThresholdBytes / 1024,
                            mi.HeapSizeBytes / 1024,
                            mi.MemoryLoadBytes / 1024,
                            mi.FragmentedBytes / 1024,
                            mi.Concurrent,
                            mi.Compacted,
                            mi.PauseTimePercentage,
                            mi.FinalizationPendingCount,
                            mi.PinnedObjectsCount
                        );

                        //Get heap stats
                        HeapStatistics hs = MemoryUtil.GetSharedHeapStats();

                        //Print unmanaged heap stats
                        Logger.Debug(UnmanagedHeapStatsTemplate,
                            MemoryUtil.IsUserDefinedHeap,
                            hs.AllocatedBytes,
                            hs.AllocatedBlocks,
                            hs.MaxBlockSize,
                            hs.MinBlockSize,
                            hs.MaxHeapSize
                        );
                    }
                    break;

                case "stop":
                    mainThreadMre.Set();
                    return;

                case "": // Print newline on empty input
                    break;

                case "help":
                    output.WriteLine(HostHelpTemplate);
                    break;
            }
        }        

        const string ManagedHeapStatsTemplate = @"
         Managed Heap Stats
--------------------------------------
 Collections: 
   Gen0: {g0} Gen1: {g1} Gen2: {g2}

 Heap:
  High Watermark:    {hw} KB
  Last GC Heap Size: {hz} KB
  Current Load:      {ld} KB
  Fragmented:        {fb} KB

 Heap Info:
  Last GC concurrent? {con}
  Last GC compacted?  {comp}
  Pause time:         {pt} %
  Pending finalizers: {pf}
  Pinned objects:     {po}
";

        const string UnmanagedHeapStatsTemplate = @"
    Unmanaged Heap Stats
---------------------------
 userHeap? {rp}
 Allocated bytes:   {ab}
 Allocated handles: {h}
 Max block size:    {mb}
 Min block size:    {mmb}
 Max heap size:     {hs}
";

        const string HostHelpTemplate = @"
VNLib host help:

    memstats
       Prints runtime memory stats, managed and unmanaged if tracking is enabled

    stop 
       Gracefully stops the server

    help 
       Prints this help menu";

    }
}
