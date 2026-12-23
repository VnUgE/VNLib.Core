/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: MiddlewarePriority.cs 
*
* MiddlewarePriority.cs is part of VNLib.Plugins.Essentials which is part of the larger 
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

namespace VNLib.Plugins.Essentials.Middleware
{
    /// <summary>
    /// Defines internal constants for middleware priority ranges. Defines 
    ///  - internal: priority range for internal (transparent) compatibility range
    ///  - user: priority range for normal user/implementation functionality
    ///  
    /// and fixed values for internal compatibility middleware
    /// </summary>
    internal static class MiddlewarePriority
    {
        public const int Default            = 0;
        public const int UserRangeMax       = 1000;
        public const int UserRangeMin       = -1000;
        public const int InternalMax        = short.MaxValue;
        public const int InternalMin        = short.MinValue;

        public const int SessionCompat      = InternalMax;      // Run at the top of all internal
        public const int VirtualEpCompat    = UserRangeMin - 1; // Run just after user ranger
        public const int PageRouterCompat   = InternalMin;      // Run at the end of the internal range
    }

}

