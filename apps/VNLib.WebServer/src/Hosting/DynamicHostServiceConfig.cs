/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: DynamicHostServiceConfig.cs 
*
* DynamicHostServiceConfig.cs is part of VNLib.WebServer which is part of the larger 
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

using System.Runtime.Loader;

namespace VNLib.WebServer.Hosting
{
    internal sealed class DynamicHostServiceConfig
    {
        /// <summary>
        /// The absolute file path of the assembly file to load
        /// </summary>
        public required string AssemblyFile { get; init; }

        /// <summary>
        /// The <see cref="AssemblyLoadContext"/> to load the assembly into
        /// </summary>
        public required AssemblyLoadContext LoadContext { get; init; }
    }
}
