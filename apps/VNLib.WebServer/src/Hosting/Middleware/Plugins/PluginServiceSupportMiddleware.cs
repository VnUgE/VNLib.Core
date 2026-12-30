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

using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using VNLib.Plugins.Runtime.Events;

namespace VNLib.WebServer.Hosting.Middleware.Plugins
{
    internal class PluginServiceSupportMiddleware : IDynamicServiceMiddleware
    {
        private static IEnumerable<IPluginEventListener> GetListenersFromServices(DynamicHostService[] services)
        {
            return services.Select(service =>
            {
                // Find a single property that has a enumerable type of plugin event listeners
                PropertyInfo? configSetProp = service.Service
                    .GetType()
                    .GetProperties()
                    .SingleOrDefault(s => typeof(IEnumerable<IPluginEventListener>).IsAssignableFrom(s.PropertyType));

                return (IEnumerable<IPluginEventListener>?)configSetProp?.GetValue(service.Service);
            })
            .Where(s => s is not null)
            .SelectMany(s => s!);
        }

        void IDynamicServiceMiddleware.OnBeforeServiceLoad(DynamicHostService[] services)
        {
            // Recover the plugin host service so we can inject listeners
            if (DynamicHostServiceManager.FindService<PluginHostService>(services) is PluginHostService phs)
            {
                phs.ExternalListeners.AddRange(GetListenersFromServices(services));                
            }
        }    
    }
}
