/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: CommandListenerService.cs
*
* CommandListenerService.cs is part of VNLib.WebServer which is part of 
* the larger VNLib collection of libraries and utilities.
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
using System.Threading;

using VNLib.Utils;
using VNLib.Utils.Logging;
using VNLib.WebServer.Hosting.Middleware.Logging;

namespace VNLib.WebServer.Hosting.Middleware.Terminal
{
    internal sealed class CommandListenerService : IDynamicHostService
    {
        private readonly ManualResetEvent _exitEvent = new(false);
        private bool _enabled;

        [DynamicServiceLog]
        public ILogProvider Logger { get; set; }

        public event OnConsoleEvent? OnCommandReceived;

        /// <inheritdoc/>
        public void OnLoad()
        {
            ArgumentList args = ArgumentList.CaptureCurrentArgs();
            _enabled = !args.HasArgument("--input-off");
        }

        /// <inheritdoc/>
        public void Activate()
        {
            /*
            * Optional background thread to listen for commands on stdin which 
            * can also request a server shutdown. 
            * 
            * The loop runs in a background thread and will not block the main thread
            * The loop can request a server shutdown by setting the shutdown event
            */

            if (!_enabled)
            {
                return;
            }

            Thread consoleListener = new(OnListenerDoWork) { IsBackground = true };
            consoleListener.Start();         
        }

        /// <inheritdoc/>
        public void Deactivate() => _exitEvent.Set();

        private void OnListenerDoWork()
        {
            TextReader input = Console.In;
            TextWriter output = Console.Out;           

            try
            {
                while (_exitEvent.WaitOne(0) == false)
                {
                    output.Write("> ");
                    string[]? s = input.ReadLine()?.Split(' ');
                    if (s == null)
                    {
                        continue;
                    }

                    OnCommandReceived?.Invoke(s, input, output);
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Background console listener thread has terminated unexpectedly: {ex.Message}");
            }            
        }      
    } 
}
