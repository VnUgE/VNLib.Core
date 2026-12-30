/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: DynamicHostServiceDebugMiddleware.cs 
*
* DynamicHostServiceDebugMiddleware.cs is part of VNLib.WebServer which is part of the larger 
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

using System.Text;

using VNLib.Utils.Logging;

namespace VNLib.WebServer.Hosting.Middleware
{
    /// <summary>
    /// Provides detailed logging information and debug event information to the 
    /// supplied logger
    /// </summary>
    /// <param name="logger">The <see cref="ILogProvider"/> to write detailed service events to</param>
    internal sealed class DynamicHostServiceDebugMiddleware(ILogProvider logger) : IDynamicServiceMiddleware
    {
        /// <inheritdoc/>
        void IDynamicServiceMiddleware.OnBeforeServiceLoad(DynamicHostService[] services)
        {
            if (logger.IsEnabled(LogLevel.Debug))
            {
                StringBuilder sb = new();

                foreach (DynamicHostService service in services)
                {
                    sb.Append(
@$" - Type {service.Service.GetType()}
   Assembly file: {service.Config.AssemblyFile}
   Load context: {service.Config.LoadContext.Name}
");
                }

                logger.Debug("\n Service Summary: {cnt} types loaded\n{summary}", services.Length, sb);
            }
            else
            {
                logger.Information("Loaded {cnt} dynamic services.\n", services.Length);
            }
        }

        /// <inheritdoc/>
        void IDynamicServiceMiddleware.OnBeforeActivating(DynamicHostService[] services) 
            => logger.Debug("Activating {cnt} services", services.Length);

        /// <inheritdoc/>
        void IDynamicServiceMiddleware.OnAfterActivating(DynamicHostService[] services)
            => logger.Debug("Successfully activated {cnt} services", services.Length);

        /// <inheritdoc/>
        void IDynamicServiceMiddleware.OnBeforeDeactivating(DynamicHostService[] services)
            => logger.Debug("Deactivating {cnt} services", services.Length);

        /// <inheritdoc/>
        void IDynamicServiceMiddleware.OnAfterDeactivating(DynamicHostService[] services)
            => logger.Debug("Deactivation complete");
    }
}
