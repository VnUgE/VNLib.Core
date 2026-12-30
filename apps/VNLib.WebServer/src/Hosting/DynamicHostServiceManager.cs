/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: DynamicHostServiceManager.cs 
*
* DynamicHostServiceManager.cs is part of VNLib.WebServer which is part of the larger 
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
using System.Linq;
using System.Runtime.Loader;

using VNLib.Utils;
using VNLib.Utils.Extensions;
using VNLib.Utils.Resources;
using VNLib.WebServer.Config;

namespace VNLib.WebServer.Hosting
{
    /// <summary>
    /// Manages a collection of dynamic host services
    /// </summary>
    /// <param name="config">The dynamic service configuration data</param>
    internal sealed class DynamicHostServiceManager : VnDisposeable
    {
        /// <summary>
        /// The list of assembly files to load services from
        /// </summary>
        public required DynamicHostServiceConfig[] Services { get; init; }

        /// <summary>
        /// Event handler middleware to invoke on events
        /// </summary>
        public required IDynamicServiceMiddleware[] Middleware { get; init; }

        /// <summary>
        /// Custom internal services configured during startup
        /// </summary>
        public IDynamicHostService[] InternalServices { get; init; } = [];

        private DynamicHostService[] _services = [];

        /// <summary>
        /// Loads all services from disk into memory and prepares the manager.
        /// </summary>
        public void Initialize()
        {
            Check();

            List<DynamicHostService> dynServices = [];

            // Fake internal services and order before dynamically loaded services
            foreach (IDynamicHostService internalService in InternalServices)
            {
                dynServices.Add(new DynamicHostService(new()
                { AssemblyFile = internalService.GetType().Assembly.Location, LoadContext = AssemblyLoadContext.Default },
                    internalService
                ));
            }

            foreach (DynamicHostServiceConfig service in Services)
            {
                try
                {
                    ManagedLibrary lib = ManagedLibrary.LoadManagedAssembly(service.AssemblyFile, service.LoadContext);

                    // Discover all exported service host types from the assembly
                    Type[] matchingTypes = [.. lib.TryGetAllMatchingTypes<IDynamicHostService>()];

                    // Activate only concrete types
                    DynamicHostService[] services = matchingTypes
                        .Where(t => !t.IsAbstract)
                        .Select(Activator.CreateInstance)
                        .Cast<IDynamicHostService>()
                        .Select(s => new DynamicHostService(service, s))
                        .ToArray();

                    dynServices.AddRange(services);
                }
                catch (Exception e)
                {
                    throw new ServerConfigurationException($"Failed to load dynamic service {service.AssemblyFile}", e);
                }
            }           

            _services = [.. dynServices];
        }

        /// <summary>
        /// Gets all of the help text strings from every loaded service into an array 
        /// for further formatting.
        /// </summary>
        /// <returns>The array containing help texts from each service</returns>
        public string[] GetHelpText() => [.. _services.Select(s => s.Service.GetHelpText())];

        /// <summary>
        /// Prepares all services and middleware hooks. Exceptions will immediately
        /// surface and stop all actions. 
        /// </summary>
        public void LoadServices()
        {
            Check();

            // Inform middleware
            Array.ForEach(Middleware, m => m.OnBeforeServiceLoad(_services));

            // Load services sequentially 
            Array.ForEach(_services, s => s.Service.OnLoad());

            // Again inform middleware
            Array.ForEach(Middleware, m => m.OnAfterServiceLoad(_services));
        }

        /// <summary>
        /// Activates all services sequentially and informs middleware. Exceptions will immediately
        /// surface and stop all actions. 
        /// </summary>
        public void ActivateServices()
        {
            Check();

            // Inform middleware
            Array.ForEach(Middleware, m => m.OnBeforeActivating(_services));

            // Activate services sequentially 
            Array.ForEach(_services, s => s.Service.Activate());

            // Again inform middleware
            Array.ForEach(Middleware, m => m.OnAfterActivating(_services));
        }

        /// <summary>
        /// Deactivates all services sequentially and informs middleware with a best effort exception
        /// handling approach, always informing middleware of deactivation
        /// </summary>
        public void DeactivateServices()
        {
            Check();

            // Inform middleware
            Array.ForEach(Middleware, m => m.OnBeforeDeactivating(_services));

            try
            {
                // Attempt to deactivate
                _services.TryForeach(s => s.Service.Deactivate());               
            }
            finally
            {
                // Always run cleanup hook
                Middleware.TryForeach(m => m.OnAfterDeactivating(_services));
            }

            // Wipe service array
            _services = [];
        }

        /// <inheritdoc/>
        protected override void Free() => Middleware.TryForeach(m => m.OnDisposing());

        /// <summary>
        /// Attempts to recover the desired service instance from service list if currently loaded.
        /// </summary>
        /// <param name="services">The array of dynamic services containing an instance of this service</param>
        /// <returns>The loaded service instance or null if not found</returns>
        public static T? FindService<T>(DynamicHostService[] services) where T: IDynamicHostService
        {
            return services.Where(s => s.Service is T)
                 .Select(s => s.Service)
                 .Cast<T>()
                 .SingleOrDefault();
        }
    }
}
