/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: EventProcessor.cs 
*
* EventProcessor.cs is part of VNLib.Plugins.Essentials which is part of the larger 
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
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

using VNLib.Net.Http;
using VNLib.Plugins.Essentials.Content;
using VNLib.Plugins.Essentials.Endpoints;
using VNLib.Plugins.Essentials.Extensions;
using VNLib.Plugins.Essentials.Middleware;
using VNLib.Plugins.Essentials.Sessions;
using VNLib.Utils.IO;
using VNLib.Utils.Logging;
using VNLib.Utils.Resources;

namespace VNLib.Plugins.Essentials
{

    /// <summary>
    /// Provides an abstract base implementation of <see cref="IWebRoot"/>
    /// that breaks down simple processing procedures, routing, and session 
    /// loading.
    /// </summary>
    public abstract class EventProcessor : IWebRoot, IWebProcessor
    {
        private static readonly AsyncLocal<EventProcessor?> _currentProcessor = new();

        /// <summary>
        /// Gets the current (ambient) async local event processor
        /// </summary>
        public static EventProcessor? Current => _currentProcessor.Value;

        private readonly EventProcessorConfig config;
        private readonly FilePathCache _pathCache;

        /// <summary>
        /// The internal service pool for the processor
        /// </summary>
        protected readonly HttpProcessorServicePool ServicePool;

        ///<inheritdoc/>
        public virtual EventProcessorConfig Options => config;

        ///<inheritdoc/>
        public string Hostname => config.Hostname;

        protected EventProcessor(EventProcessorConfig config)
        {
            this.config = config;
            ServicePool = new(config.MiddlewareChain);

            // Inject compat pre-processor
            config.MiddlewareChain.Add(new PreProcessCompatMiddleware(PreProcessEntity));

            // Inject compat post-processor
            config.MiddlewareChain.Add(new PostProcessCompatMiddleware(PostProcessEntity));

            // Forcibly inject file processor middleware shim for compatibility
            {
                FileProcessorConfig fpConf = new()
                {
                    AllowedAttributes       = config.AllowedAttributes,
                    DisallowedAttributes    = config.DisallowedAttributes,
                    Logger                  = config.Log,

                    // Functional compat, use internal helper methods
                    GetFilePath             = _fpGetFilePathCompat,

                    /*
                     * The following functionality were default behavior we're attempting to re-create
                     * in the computability file processor middleware
                     */
                    CheckAccepts            = true,
                    Support304              = true,
                    SupportPartialContent   = true
                };

                config.MiddlewareChain.Add(new FileProcessorCompatMiddleware(fpConf));
            }

            // Forcibly inject event processor middleware shim for compatibility
            {
                VirtualEpMiddlewareConfig vpeConf = new()
                {
                    Logger          = config.Log,
                    EndpointTable   = config.EndpointTable  //Endpoint table is dynamic
                };

                config.MiddlewareChain.Add(new VirtualEpCompatMiddleware(vpeConf));
            }

            _pathCache = FilePathCache.GetCacheStore(config.FilePathCacheMaxAge);
        }

        private string? _fpGetFilePathCompat(HttpEntity entity, string probePath)
        {
            // Check path cache
            if (_pathCache.TryGetMappedPath(probePath, out string? path))
            {
                return path;
            }

            //Check after fully qualified path name because above is a special case
            path = TranslateResourcePath(probePath);
            string extension = Path.GetExtension(path);

            // Make sure extension isn't blocked
            if (Options.ExcludedExtensions.Contains(extension))
            {
                return null;
            }
            // Trailing / means dir, so look for a default file (index.html etc) first
            else if (Path.EndsInDirectorySeparator(path))
            {
                string comp = path;
                // Probe for default files in the current directory
                foreach (string d in Options.DefaultFiles)
                {
                    path = Path.Combine(comp, d);
                    if (FileOperations.FileExists(path))
                    {
                        goto Found;
                    }
                }
            }
            // try the file as is
            else if (FileOperations.FileExists(path))
            {
                goto Found;
            }

            return null;

        Found:
            _pathCache.StorePathMapping(probePath, path);
            return path;
        }

        private void CloseWithError(HttpStatusCode code, IHttpEvent entity)
        {
            //Invoke the inherited error handler
            if (!ErrorHandler(code, entity))
            {
                //Disable cache
                entity.Server.SetNoCache();
                //Error handler does not have a response for the error code, so return a generic error code
                entity.CloseResponse(code);
            }
        }
             
        private async ValueTask ProcessMiddlewareAsync(HttpEntity entity)
        {
            // Cache current head
            LinkedListNode<IHttpMiddleware>? mwHead = config.MiddlewareChain.GetCurrentHead();

            // Main middleware loop 
            try
            {
                LinkedListNode<IHttpMiddleware>? currentMw = mwHead;

                //Loop through nodes
                while (currentMw != null)
                {
                    entity.EventArgs = await currentMw.ValueRef.ProcessAsync(entity)
                                                            .ConfigureAwait(false);

                    // Short circuit if not continue
                    if (entity.EventArgs.Routine != FpRoutine.Continue)
                    {
                        break;
                    }

                    currentMw = currentMw.Next;
                }

                PostProcess(entity, mwHead);
            }
            catch
            {
                // Try to run post-process handlers inside a double fault handler and re-raise primary fault
                try
                {
                    PostProcess(entity, mwHead);
                }
                catch (Exception ex)
                {
                    config.Log.Error(ex, "Double fault caught in middleware post processor");
                }

                throw;
            }

            /*
             * Middleware nodes may be allowed to inspect, or modify the return 
             * event arguments as the server may not have responded to the client
             * yet. 
             */
            static void PostProcess(HttpEntity entity, LinkedListNode<IHttpMiddleware>? current)
            {
                while (current != null)
                {
                    //Invoke mw handler on our event
                    current.ValueRef.VolatilePostProcess(entity, ref entity.EventArgs);

                    current = current.Next;
                }
            }
        }

        ///<inheritdoc/>
        public virtual async ValueTask ClientConnectedAsync(IHttpEvent httpEvent)
        {
            // Set ambient processor context
            _currentProcessor.Value = this;

            HttpEntity entity = new(httpEvent, this);

            try
            {
                try
                {
                    await ProcessMiddlewareAsync(entity)
                           .ConfigureAwait(false);
                }
                finally
                {
                    /*
                     * LEGACY: If the internal session middleware attaches a session, 
                     * we still need to clean it up. SessionHandle.ReleaseAsync() has 
                     * and will continue to be safe to call regardless of session
                     * provider state.
                     */

                    // Capture all session release exceptions 
                    try
                    {
                        //Release the session
                        await entity.EventSessionHandle.ReleaseAsync(httpEvent)
                            .ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        config.Log.Error(ex, "Exception raised while releasing the associated session");
                    }
                }
                
                ProcessRoutine(httpEvent, in entity.EventArgs);
            }
            catch (ContentTypeUnacceptableException)
            {
                /*
                 *  The user application attempted to set a content that the client does not accept
                 *  Assuming this exception was uncaught by application code, there should not be 
                 *  any response body, either way we should respond with the unacceptable status code
                 */
                CloseWithError(HttpStatusCode.NotAcceptable, httpEvent);
            }
            catch (TerminateConnectionException)
            {
                throw;
            }
            catch (ResourceUpdateFailedException ruf)
            {
                config.Log.Warn(ruf);
                CloseWithError(HttpStatusCode.ServiceUnavailable, httpEvent);
            }
            catch (SessionException se)
            {
                config.Log.Warn(se, "An exception was raised while attempting to get or save a session");
                CloseWithError(HttpStatusCode.ServiceUnavailable, httpEvent);
            }
            catch (OperationCanceledException oce)
            {
                config.Log.Warn(oce, "Request execution time exceeded, connection terminated");
                CloseWithError(HttpStatusCode.ServiceUnavailable, httpEvent);
            }
            catch (IOException ioe) when (ioe.InnerException is SocketException)
            {
                throw;
            }
            catch (Exception ex)
            {
                config.Log.Warn(ex, "Unhandled exception during application code execution.");
                //Invoke the root error handler
                CloseWithError(HttpStatusCode.InternalServerError, httpEvent);
            }
            finally
            {
                entity.Dispose();
                _currentProcessor.Value = null;
            }
        }

        /// <summary>
        /// Functions as the server's default response processor. It is called as long as all middleware 
        /// has completed without exception. 
        /// </summary>
        /// <param name="entity">The entity to process the file for</param>
        /// <param name="args">The selected <see cref="FileProcessArgs"/> to determine what file to process</param>
        /// <remarks>
        /// This handler must always run to respond to connections when no response is set. Historically this 
        /// function also served files when needed, now it only handles all fallback routines. 
        /// </remarks>
        protected virtual void ProcessRoutine(IHttpEvent entity, ref readonly FileProcessArgs args)
        {
            //Switch on routine
            switch (args.Routine)
            {
                case FpRoutine.VirtualSkip:
                case FpRoutine.Continue:
                    break;

                // Close the connection with internal server error
                case FpRoutine.Error:
                    CloseWithError(HttpStatusCode.InternalServerError, entity);
                    break;

                // Redirect the client with a 302 status code
                case FpRoutine.Redirect:
                    entity.Redirect(RedirectType.Found, args.Alternate);
                    break;
               
                case FpRoutine.Deny:
                    CloseWithError(HttpStatusCode.Forbidden, entity);
                    break;

                case FpRoutine.NotFound:
                    CloseWithError(HttpStatusCode.NotFound, entity);
                    break;

                // Abnormal routines, middleware might be misconfigured
                case FpRoutine.ServeOtherFQ:
                case FpRoutine.ServeOther:
                default:
                    config.Log.Warn("Middleware completed with a {routine} routine which was has no handler registered. Sending 404", args.Routine);
                    CloseWithError(HttpStatusCode.NotFound, entity);
                    break;                       
            }     
        }                  

        /// <summary>
        /// <para>
        /// Called when the server intends to process a file and requires translation from a 
        /// uri path to a usable filesystem path 
        /// </para>
        /// <para>
        /// NOTE: This function must be thread-safe!
        /// </para>
        /// </summary>
        /// <param name="requestPath">The path requested by the request </param>
        /// <returns>The translated and filtered filesystem path used to identify the file resource</returns>
        public abstract string TranslateResourcePath(string requestPath);

        /// <summary>
        /// <para>
        /// When an error occurs and is handled by the library, this event is invoked 
        /// </para>
        /// <para>
        /// NOTE: This function must be thread-safe!
        /// </para>
        /// </summary>
        /// <param name="errorCode">The error code that was created during processing</param>
        /// <param name="entity">The active IHttpEvent representing the faulted request</param>
        /// <returns>A value indicating if the entity was processed by this call</returns>
        public abstract bool ErrorHandler(HttpStatusCode errorCode, IHttpEvent entity);

        /// <summary>
        /// For pre-processing a request entity before all processing happens, but after 
        /// a session is attached to the entity.
        /// </summary>
        /// <param name="entity">The http entity to process</param>
        /// <param name="result">The results to return to the file processor, or <see cref="FileProcessArgs.Continue"/> to continue further processing</param>
        public abstract void PreProcessEntity(HttpEntity entity, out FileProcessArgs result);

        /// <summary>
        /// Allows for post processing of a selected <see cref="FileProcessArgs"/> for the given entity
        /// <para>
        /// Post processing may mutate the <paramref name="chosenRoutine"/> to change the 
        /// result of the operation. Consider events with the <see cref="FileProcessArgs.VirtualSkip"/>
        /// have already been responded to.
        /// </para>
        /// </summary>
        /// <param name="entity">The http entity to process</param>
        /// <param name="chosenRoutine">The selected file processing routine for the given request</param>
        public abstract void PostProcessEntity(HttpEntity entity, ref FileProcessArgs chosenRoutine);

        // TODO: Plan deprecation timeline for path lookups
        #region Legacy FindResource Lookups

        private bool FindFileResourceInternal(string resourcePath, out string path)
        {
            //Check after fully qualified path name because above is a special case
            path = TranslateResourcePath(resourcePath);
            string extension = Path.GetExtension(path);
            //Make sure extension isn't blocked
            if (Options.ExcludedExtensions.Contains(extension))
            {
                return false;
            }
            //Trailing / means dir, so look for a default file (index.html etc) first
            if (Path.EndsInDirectorySeparator(path))
            {
                string comp = path;
                //Find default file if blank
                foreach (string d in Options.DefaultFiles)
                {
                    path = Path.Combine(comp, d);
                    if (FileOperations.FileExists(path))
                    {
                        //Get attributes
                        FileAttributes att = FileOperations.GetAttributes(path);
                        //Make sure the file is accessible and isn't an unsafe file
                        return ((att & Options.AllowedAttributes) > 0) && ((att & Options.DisallowedAttributes) == 0);
                    }
                }
            }
            //try the file as is
            else if (FileOperations.FileExists(path))
            {
                //Get attributes
                FileAttributes att = FileOperations.GetAttributes(path);
                //Make sure the file is accessible and isn't an unsafe file
                return ((att & Options.AllowedAttributes) > 0) && ((att & Options.DisallowedAttributes) == 0);
            }
            return false;
        }     

        /// <summary>
        /// Determines if a requested resource exists within the <see cref="EventProcessor"/> and is allowed to be accessed.
        /// </summary>
        /// <param name="resourcePath">The path to the resource</param>
        /// <param name="path">An out parameter that is set to the absolute path to the existing and accessable resource</param>
        /// <returns>True if the resource exists and is allowed to be accessed</returns>
        public bool FindResourceInRoot(string resourcePath, out string path)
        {
            //Try to get the translated file path from cache
            if (_pathCache.TryGetMappedPath(resourcePath, out path))
            {
                return true;
            }

            //Cache miss, force a lookup
            if (FindFileResourceInternal(resourcePath, out path))
            {
                //Store the path in the cache for next lookup
                _pathCache.StorePathMapping(resourcePath, path);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Finds the file specified by the request and the server root the user has requested.
        /// Determines if it exists, has permissions to access it, and allowed file attributes.
        /// Also finds default files and files without extensions
        /// </summary>
        public bool FindResourceInRoot(string resourcePath, bool fullyQualified, out string path)
        {
            //Special case where user's can specify a fully qualified path (meant to reach a remote file, eg UNC/network share or other disk)
            if (fullyQualified
                && Path.IsPathRooted(resourcePath)
                && Path.IsPathFullyQualified(resourcePath)
                && FileOperations.FileExists(resourcePath)
            )
            {
                path = resourcePath;
                return true;
            }
            //Otherwise invoke non fully qualified path
            return FindResourceInRoot(resourcePath, out path);
        }

        #endregion

        /*
         * 4-9-26
         * Backward compatible refactor removes the complex service pool system and just 
         * wraps the required services into the existing "service pool" to avoid breaking 
         * changes. 
         * 
         * External code relies on the Types array and the SetService method to set and update
         * services at runtime, so those are maintained as internal fields 
         * 
         * 12-2016 
         * Backward compat refactor again that simply wraps and exports the service in
         * it's internal middleware wrapper and injects it into the middleware chain.
         */

        /// <summary>
        /// A pool of services that an <see cref="EventProcessor"/> will use can be exchanged at runtime
        /// </summary>
        protected sealed class HttpProcessorServicePool(IHttpMiddlewareChain middleware)
        {
            private readonly object _lock = new();

            private SessionCompatMiddleware? _sessionMw;
            private PageRouterCompatMiddleware? _routerMw;

            /// <summary>
            /// Gets all of the desired types for the service pool
            /// </summary>
            public ImmutableArray<Type> Types => [
                typeof(ISessionProvider),
                typeof(IPageRouter)
            ];

            /// <summary>
            /// Sets a desired service instance in the pool, or clears it
            /// from the pool.
            /// </summary>
            /// <param name="service">The service type to publish</param>
            /// <param name="instance">The service instance to store</param>
            public void SetService(Type service, object? instance)
            {
                ArgumentNullException.ThrowIfNull(service);

                // Validate the instance matches the requested service type
                if (instance is not null && !service.IsInstanceOfType(instance))
                {
                    throw new ArgumentException("The instance does not match the service type", nameof(instance));
                }

                bool remove = instance == null;

                // Capture session providers and/or page routers from supplied type
                // and wrap them in middleware then publish
                // Results must be stored to remove properly later
                if (service.IsAssignableTo(typeof(ISessionProvider)))
                {
                    if (remove)
                    {
                        lock(_lock)
                        {
                            if (_sessionMw is not null)
                            {
                                middleware.Remove(_sessionMw);
                                _sessionMw = null;
                            }
                        }
                    }
                    else
                    {
                        SessionCompatMiddleware sessionMw = new((ISessionProvider)instance!);
                        lock(_lock)
                        {
                            // An existing processor is getting overridden, remove before adding new one
                            if (_sessionMw is not null)
                            {
                                middleware.Remove(_sessionMw);
                            }

                            middleware.Add(sessionMw);
                            _sessionMw = sessionMw;
                        }
                    }
                }

                if (service.IsAssignableTo(typeof(IPageRouter)))
                {
                    if (remove)
                    {
                        lock (_lock)
                        {
                            if (_routerMw is not null)
                            {
                                middleware.Remove(_routerMw);
                                _routerMw = null;
                            }
                        }
                    }
                    else
                    {
                        PageRouterCompatMiddleware routerMw = new((IPageRouter)instance!);
                        lock (_lock)
                        {
                            // Existing router, remove before replacing it
                            if (_routerMw is not null)
                            {
                                middleware.Remove(_routerMw);
                            }

                            middleware.Add(routerMw);
                            _routerMw = routerMw;
                        }
                    }
                }
            }
        }

        // Run just after sessions are loaded for backward compat
        [MiddlewareImpl(Priority = MiddlewarePriority.SessionCompat - 1)]
        internal sealed class PreProcessCompatMiddleware(PreProcessCompatMiddleware.PreProcessFunc func) 
            : IHttpMiddleware
        {
            public delegate void PreProcessFunc(HttpEntity entity, out FileProcessArgs args);

            /// <inheritdoc/>
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
            {
                func.Invoke(entity, out FileProcessArgs args);
                return ValueTask.FromResult(args);
            }
        }
       
        // Just after all internal priority range
        [MiddlewareImpl(Priority = MiddlewarePriority.InternalRangeMin - 1)]
        internal sealed class PostProcessCompatMiddleware(PostProcessCompatMiddleware.PostProcessFunc func)
            : IHttpMiddleware
        {
            public delegate void PostProcessFunc(HttpEntity entity, ref FileProcessArgs args);

            /// <inheritdoc/>
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity) 
                => ValueTask.FromResult(FileProcessArgs.Continue);

            /// <inheritdoc/>
            void IHttpMiddleware.VolatilePostProcess(HttpEntity entity, ref FileProcessArgs currentArgs)
                => func.Invoke(entity, ref currentArgs);
        }
    }
}
