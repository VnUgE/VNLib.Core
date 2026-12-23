/*
 * Copyright (c) 2026 Vaughn Nugent
 * 
 * Library: VNLib
 * Package: VNLib.Plugins.Essentials
 * File: VfReturnType.cs 
 *
 * VfReturnType.cs is part of VNLib.Plugins.Essentials which is part of the larger 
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

// TODO: Plan migration to VNLib.Plugins.Essentials.Endpoints namespace
namespace VNLib.Plugins.Essentials
{
    /// <summary>
    /// Represents the result of a virtual endpoint processing operation
    /// </summary>
    public enum VfReturnType
    {
        /// <summary>
        /// Signals that the virtual endpoint did not handle the request,
        /// and processing should continue as a static file request
        /// </summary>
        ProcessAsFile,

        /// <summary>
        /// Signals that the virtual endpoint generated a response, and 
        /// the connection should be completed
        /// </summary>
        VirtualSkip,

        /// <summary>
        /// Signals that the virtual endpoint determined that the connection 
        /// should be denied.
        /// </summary>
        Forbidden,

        /// <summary>
        /// Signals that the resource the virtual endpoint was processing 
        /// does not exist.
        /// </summary>
        NotFound,

        /// <summary>
        /// Signals that the virtual endpoint determined the request was invalid
        /// </summary>
        BadRequest,

        /// <summary>
        /// Signals that the virtual endpoint had an error
        /// </summary>
        Error
    }
}
