/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials.Tests
* File: DummyPageRouter.cs 
*
* DummyPageRouter.cs is part of VNLib.Plugins.Essentials.Tests which is part of the larger 
* VNLib collection of libraries and utilities.
*
* VNLib.Plugins.Essentials.Tests is free software: you can redistribute it and/or modify 
* it under the terms of the GNU General Public License as published
* by the Free Software Foundation, either version 2 of the License,
* or (at your option) any later version.
*
* VNLib.Plugins.Essentials.Tests is distributed in the hope that it will be useful,
* but WITHOUT ANY WARRANTY; without even the implied warranty of
* MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU 
* General Public License for more details.
*
* You should have received a copy of the GNU General Public License 
* along with VNLib.Plugins.Essentials.Tests. If not, see http://www.gnu.org/licenses/.
*/

using System.Threading.Tasks;

using VNLib.Plugins.Essentials.Content;

namespace VNLib.Plugins.Essentials.Tests.Mocks
{
    /// <summary>
    /// Creates a mock/dummy page router that always responds with the desired process args
    /// when <see cref="IPageRouter.RouteAsync(HttpEntity)"/> is invoked. Also increments 
    /// the call count.
    /// </summary>
    /// <param name="args">The static args to respond to all routing calls with</param>
    internal sealed class DummyPageRouter(FileProcessArgs args) : IPageRouter
    {
        /// <summary>
        /// Incremented whenever <see cref="RouteAsync(HttpEntity)"/> is called.
        /// </summary>
        public int RouteAsyncCallCount { get; private set; }

        /// <inheritdoc/>
        public ValueTask<FileProcessArgs> RouteAsync(HttpEntity entity)
        {
            RouteAsyncCallCount++;
            return ValueTask.FromResult(args);
        }
    }
}
