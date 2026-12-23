/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: PageRouterCompatMiddleware.cs 
*
* PageRouterCompatMiddleware.cs is part of VNLib.Plugins.Essentials which is part of the larger 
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

using System.Threading.Tasks;

using VNLib.Plugins.Essentials.Middleware;

namespace VNLib.Plugins.Essentials.Content
{
    /*
     * Intended to sit at (or near) the end of the chain (lowest priority) and when called,
     * attempts to route a file and return it's routing results in FileProcessArgs which 
     * the file processor should handle in it's PostProcess function and actually respond 
     * with file data.
     * 
     * This is added compatibility removing the page router from the EventProcessor 
     * internally.
     */
    [MiddlewareImpl(Priority = MiddlewarePriority.PageRouterCompat)]
    internal sealed class PageRouterCompatMiddleware(IPageRouter router) : IHttpMiddleware
    {
        /// <inheritdoc/>
        public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity) 
            => router.RouteAsync(entity);
    }
}
