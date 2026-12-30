/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: IHostConfig.cs 
*
* IHostConfig.cs is part of VNLib.WebServer which is part of the larger 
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

using System.Text.Json;


namespace VNLib.WebServer.Config
{
    /// <summary>
    /// A interface that provides access to the host's configuration document
    /// </summary>
    public interface IHostConfig
    {
        /// <summary>
        /// Gets the host configuration as an immutable <see cref="JsonElement"/>
        /// </summary>
        /// <returns>The host configuration json element</returns>
        JsonElement GetDocumentRoot();

        /// <summary>
        /// Gets a configuration property from the store with support for custom attributes and "namespaces"
        /// and deserialize into the desired json config type
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="key">The name of the element to search in the document for</param>
        /// <returns>The deserialized configuration element</returns>
        T? GetConfigProperty<T>(string key);
    }
}
