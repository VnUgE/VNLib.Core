/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: DynamicHostServiceLoggerMiddleware.cs 
*
* DynamicHostServiceLoggerMiddleware.cs is part of VNLib.WebServer which is part of the larger 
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

using System.Linq;
using System.Reflection;

using VNLib.Utils.Logging;

namespace VNLib.WebServer.Hosting.Middleware.Logging
{
    /// <summary>
    /// When configured, supplies the desired logger to every service that has 
    /// an attributed property member.
    /// </summary>
    /// <param name="logger">The <see cref="ILogProvider"/> to supply to services</param>
    internal sealed class DynamicHostServiceLoggerMiddleware(ILogProvider logger) : IDynamicServiceMiddleware
    {
        /// <inheritdoc/>
        void IDynamicServiceMiddleware.OnBeforeServiceLoad(DynamicHostService[] services)
        {
            foreach (DynamicHostService service in services)
            {
                // Find a single property attributed with the required attribute
                PropertyInfo? configSetProp = service.Service
                    .GetType()
                    .GetProperties()
                    .Select(s => (prop: s, attr: s.GetCustomAttribute<DynamicServiceLogAttribute>()!))
                    .Where(s => s.attr is not null)
                    .Select(s => s.prop)
                    .SingleOrDefault();

                // Assign logger to property!
                configSetProp?.SetValue(service.Service, logger);
            }
        }
    }
}
