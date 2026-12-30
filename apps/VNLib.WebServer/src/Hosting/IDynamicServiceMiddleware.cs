/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.WebServer
* File: IDynamicServiceMiddleware.cs 
*
* IDynamicServiceMiddleware.cs is part of VNLib.WebServer which is part of the larger 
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
    internal interface IDynamicServiceMiddleware
    {
        virtual void OnBeforeServiceLoad(DynamicHostService[] services) { }

        virtual void OnAfterServiceLoad(DynamicHostService[] services) { }

        virtual void OnBeforeActivating(DynamicHostService[] services) { }

        virtual void OnAfterActivating(DynamicHostService[] services) { }

        virtual void OnBeforeDeactivating(DynamicHostService[] services) { }

        virtual void OnAfterDeactivating(DynamicHostService[] services) { }

        virtual void OnDisposing() { }
    }
}
