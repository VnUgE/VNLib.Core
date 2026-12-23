/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: SessionCompatMiddleware.cs 
*
* SessionCompatMiddleware.cs is part of VNLib.Plugins.Essentials which is part of the larger 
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

namespace VNLib.Plugins.Essentials.Sessions
{
    /*
     * Relies on the fact that HttpEntity inherits IHttpEvent. EventProcessor 
     * historically invoked before the HttpEntity was constructed part of the
     * entity was the session. 
     * 
     * This compatibility middleware relies on "high" priority in order to load 
     * the session and attach it with some internal mutations to the HttpEntity
     * class that pre-existed this middleware.
     * 
     * This middleware only attaches the session to the entity it is not responsible 
     * for freeing it. EventProcessor still reads the entity.EventSessionHandle 
     * structure during post-processing to clean up the session before closing. 
     * 
     * NOTE: Any middleware with a higher priority will not see a session, any
     * middleware with equal priority may not see it
     */
    [MiddlewareImpl(Priority = MiddlewarePriority.SessionCompat)]
    internal sealed class SessionCompatMiddleware(ISessionProvider sessions) : IHttpMiddleware
    {
        /// <inheritdoc/>
        public async ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
        {
            // Get the session
            entity.EventSessionHandle = await sessions.GetSessionAsync(entity, entity.EventCancellation)
                                            .ConfigureAwait(false);

            // If the fetch was successful, attach the session 
            if (entity.EventSessionHandle.EntityStatus == FileProcessArgs.Continue)
            {               
                entity.AttachSession();
            }

            return entity.EventSessionHandle.EntityStatus;
        }
    }
}
