/*
* Copyright (c) 2024 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: DynamicHostServiceConfig.cs 
*
* DynamicHostServiceConfig.cs is part of VNLib.WebServer which is part of the
* larger VNLib collection of libraries and utilities.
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
using System.Runtime.Loader;
using System.Text.Json.Serialization;

namespace VNLib.WebServer.Config.Model
{
    [ConfigurationKey("host")]
    internal sealed class DynamicHostServiceConfig : IJsonOnDeserialized
    {
        /// <summary>
        /// The array of dynamic host services to load at startup
        /// </summary>
        [JsonPropertyName("services")]
        public DHSJson[]? Services { get; init; } = [];

        /// <summary>
        /// Converts service array into host service config
        /// </summary>
        /// <param name="defaultCtx"></param>
        /// <returns>The array for host service configs</returns>
        public Hosting.DynamicHostServiceConfig[] ToServices(AssemblyLoadContext defaultCtx)
        {
            return Services!.Select(s => new Hosting.DynamicHostServiceConfig
            {
                AssemblyFile = s.AssemblyPath,
                LoadContext = s.IsolateContext ? new AssemblyLoadContext(s.AssemblyPath, isCollectible:false) : defaultCtx,
            }).ToArray();
        }

        public void OnDeserialized()
        {
            Validate.EnsureNotNull(Services, "Host service array must not be null");

            int i = 0;
            foreach (DHSJson service in Services.Where(s => s.Enabled))
            {
                Validate.EnsureNotNull(service.AssemblyPath, $"Assembly path required for 'host::services[{i}]'");
            }
        }

        internal sealed class DHSJson
        {
            [JsonPropertyName("enabled")]
            public bool Enabled { get; init; } = true;

            [JsonPropertyName("assembly")]
            public required string AssemblyPath { get; init; }

            [JsonPropertyName("isolated")]
            public required bool IsolateContext { get; init; }
        }
    }
}
