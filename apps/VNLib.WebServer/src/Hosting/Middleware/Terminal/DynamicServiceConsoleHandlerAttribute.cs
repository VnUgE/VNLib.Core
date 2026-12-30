/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: DynamicServiceConsoleHandlerAttribute.cs 
*
* DynamicServiceConsoleHandlerAttribute.cs is part of VNLib.WebServer which is part of the larger 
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

namespace VNLib.WebServer.Hosting.Middleware.Terminal
{
    /// <summary>
    /// Signature for console event listeners
    /// </summary>
    /// <param name="args">Arguments array parsed by the command reader</param>
    /// <param name="input">The input stream receiving input data</param>
    /// <param name="output">The output stream to write output to</param>
    public delegate void OnConsoleEvent(string[] args, TextReader input, TextWriter output);

    /// <summary>
    /// Apply to a <see cref="IDynamicHostService"/> handler method with the 
    /// function signature <see cref="OnConsoleEvent"/>
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class DynamicServiceConsoleHandlerAttribute() : Attribute
    { }
}
