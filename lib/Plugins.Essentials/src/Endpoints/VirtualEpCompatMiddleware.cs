/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: VirtualEpCompatMiddleware.cs 
*
* VirtualEpCompatMiddleware.cs is part of VNLib.Plugins.Essentials which is part of the larger 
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
using System.Net;
using System.Threading.Tasks;

using VNLib.Plugins.Essentials.Middleware;

namespace VNLib.Plugins.Essentials.Endpoints
{
    /* 
     * Compatibility wrapper. This middleware wraps the old virtual endpoint
     * table and handles requests like the EventProcessor used to. 
     * 
     * Priority is important as endpoints were previously guaranteed to run
     * AFTER all middleware, assuming it successfully continued, virtual endpoints 
     * were tested and executed. 0 is the default priority and assuming any 
     * old middleware was written, it will continue to be executed BEFORE this
     * handler. If they complete successfully, this handler runs.
     * 
     * If an endpoint is found and executed, it's results are converted to 
     * an FileProcessArgs and returned. 
     */
    [MiddlewareImpl(Priority = MiddlewarePriority.VirtualEpCompat)]
    internal sealed class VirtualEpCompatMiddleware(VirtualEpMiddlewareConfig config) : IHttpMiddleware
    {       
        private static async ValueTask<FileProcessArgs> ProcessEndpointAsync(HttpEntity entity, IVirtualEndpoint<HttpEntity> vf)
        {
            // Invoke the page handler process method
            VfReturnType returnType = await vf.Process(entity)
                                              .ConfigureAwait(false);            

            // Expected normal result - most endpoints when invoked handled requests            
            switch (returnType)
            {
                // Expected normal result - most endpoints when invoked handled requests
                case VfReturnType.VirtualSkip:
                    return FileProcessArgs.VirtualSkip;

                // Continue to file processor; essentially masks the virtual endpoint
                case VfReturnType.ProcessAsFile:
                    return FileProcessArgs.Continue;

                // No upstream handler for bad request, so set plain status code and set as responded
                case VfReturnType.BadRequest:
                    entity.CloseResponse(HttpStatusCode.BadRequest);
                    return FileProcessArgs.VirtualSkip;

                // forward built-in error conditions
                case VfReturnType.Forbidden:
                    return FileProcessArgs.Deny;
                case VfReturnType.NotFound:
                    return FileProcessArgs.NotFound;
                case VfReturnType.Error:
                    return FileProcessArgs.Error;

                default:
                    throw new InvalidOperationException($"Virtual endpoint '{vf.GetType().FullName}' set an invalid return type '{returnType}'");
            }
        }

        /// <inheritdoc/>
        public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
        {
            // Fast check if table is empty (usually single field lookup)
            if (config.EndpointTable.IsEmpty)
            {
                return ValueTask.FromResult(FileProcessArgs.Continue);
            }
            // See if the virtual file is serviceable
            else if (config.EndpointTable.TryGetEndpoint(entity.Server.Path, out IVirtualEndpoint<HttpEntity>? vf))
            {               
                return ProcessEndpointAsync(entity, vf);
            }
            else
            {
                return ValueTask.FromResult(FileProcessArgs.Continue);
            }
        }
    }
}
