/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: FileProcessorConfig.cs 
*
* FileProcessorConfig.cs is part of VNLib.Plugins.Essentials which is part of the larger 
* VNLib collection of libraries and utilities.
*
* VNLib.Plugins.Essentials is free software: you can redistribute it and/or modify 
* it under the terms of the GNU Affero General Public License as 
* published by the Free Software Foundation, either version 3 of the
* License, or (at your option) any later version.
*
* VNLib.Plugins.Essentials is distributed in the hope that it will be useful,
* but WITHOUT ANY WARRANTY; without even the implied warranty of
* MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
* GNU Affero General Public License for more details.
*
* You should have received a copy of the GNU Affero General Public License
* along with this program.  If not, see https://www.gnu.org/licenses/.
*/

using System;
using System.IO;

using VNLib.Utils.Logging;

namespace VNLib.Plugins.Essentials.Content
{
    internal sealed class FileProcessorConfig
    {
        public delegate string? FilePathTranslator(HttpEntity entity, string probePath);

        /// <summary>
        /// A log sink to write informational events to.
        /// </summary>
        public required ILogProvider Logger { get; init; }

        /// <summary>
        /// A value that indicates if the handler will respect 304 not modified 
        /// requests and checks
        /// </summary>
        public required bool Support304 { get; init; }

        /// <summary>
        /// A value that indicates if the server will handle and respond to partial data 
        /// requests. If false, full files will be returned on every request.
        /// </summary>
        public required bool SupportPartialContent { get; init; }

        /// <summary>
        /// A value that when true, will enforce client acceptance of the parsed 
        /// content type, otherwise fail with a 406 error.
        /// </summary>
        public required bool CheckAccepts { get; init; }

        /// <summary>
        /// A function that returns a file path for the http request
        /// </summary>
        public required FilePathTranslator GetFilePath { get; init; }

        /// <summary>
        /// File attributes that must be matched for the file to be accessed
        /// </summary>
        public required FileAttributes AllowedAttributes { get; init; }

        /// <summary>
        /// Files that match any attribute flag set will be denied
        /// </summary>
        public required FileAttributes DisallowedAttributes { get; init; }
    }
}
