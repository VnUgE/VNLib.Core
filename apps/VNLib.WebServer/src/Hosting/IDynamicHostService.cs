/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: IDynamicHostService.cs 
*
* IDynamicHostService.cs is part of VNLib.WebServer which is part of the larger 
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

namespace VNLib.WebServer.Hosting
{
    /// <summary>
    /// A dynamic host service provides some service for critical application functionality
    /// generally loaded in a "privileged" context inheriting the host environment but requiring 
    /// more strict build environments.
    /// </summary>
    public interface IDynamicHostService
    {
        /// <summary>
        /// Called by the host process after all services have been instantiated 
        /// and organized.
        /// </summary>
        void OnLoad();       

        /// <summary>
        /// Called by the host when it's time to activate (start) the service. This method may block
        /// activation of other loaded services.
        /// </summary>
        void Activate();

        /// <summary>
        /// Called by the host when it's time to deactivate (stop) the service and clean up. This
        /// method may block deactivation of other services and should avoid. 
        /// </summary>
        /// <remarks>
        /// This method is guaranteed to be called regardless if other services raise exceptions
        /// during deactivation.
        /// </remarks>
        void Deactivate();

        /// <summary>
        /// Gets the service's help text string to display when the cli starts up to read 
        /// help documentation.
        /// </summary>
        /// <returns>The formatted string to send to the program output. May be empty</returns>
        virtual string GetHelpText() => string.Empty;
    }
}
