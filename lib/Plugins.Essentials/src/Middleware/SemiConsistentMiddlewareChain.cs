/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: SemiConsistentMiddlewareChain.cs 
*
* SemiConistentMiddlewareChain.cs is part of VNLib.Plugins.Essentials which 
* is part of the larger VNLib collection of libraries and utilities.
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
using System.Linq;
using System.Threading;
using System.Reflection;
using System.Collections.Generic;

namespace VNLib.Plugins.Essentials.Middleware
{
    /// <summary>
    /// A default implementation of <see cref="IHttpMiddlewareChain"/> that
    /// maintains a semi-consistent chain of middleware handlers, for infrequent 
    /// chain updates
    /// </summary>
    internal sealed class SemiConsistentMiddlewareChain : IHttpMiddlewareChain
    {
        private const int DefaultPriority = 0;

        private readonly object _lock = new ();
        private LinkedList<IHttpMiddleware> _middlewares = new();

        private static int GetMiddlewarePriority(IHttpMiddleware mw)
            => mw.GetType().GetCustomAttribute<MiddlewareImplAttribute>() is { Priority: int priority }
            ? priority : DefaultPriority;    

        ///<inheritdoc/>
        public void Add(IHttpMiddleware middleware)
        {
            ArgumentNullException.ThrowIfNull(middleware);

            lock (_lock)
            {
                // Add new middleware and re-order the existing list into a new enumeration
                IEnumerable<IHttpMiddleware> ordered = _middlewares
                    .Append(middleware)
                    .OrderByDescending(GetMiddlewarePriority);

                // create new list from enum, then swap it in
                LinkedList<IHttpMiddleware> orderedTable = new(ordered);

                Volatile.Write(ref _middlewares, orderedTable);
            }
        }

        ///<inheritdoc/>
        public void Clear()
        {
            lock (_lock)
            {
                // Write new empty table
                Volatile.Write(ref _middlewares, new LinkedList<IHttpMiddleware>());
            }
        }

        ///<inheritdoc/>
        public LinkedListNode<IHttpMiddleware>? GetCurrentHead()
        {
            LinkedList<IHttpMiddleware> currentTable = Volatile.Read(ref _middlewares);
            return currentTable.First;
        }

        ///<inheritdoc/>
        public void Remove(IHttpMiddleware middleware)
        {
            lock (_lock)
            {
                // Clone current table
                LinkedList<IHttpMiddleware> newTable = new(_middlewares);

                // Remove the middleware
                newTable.Remove(middleware);

                // Replace the current table with the new one
                Volatile.Write(ref _middlewares, newTable);
            }
        }
    }
}
