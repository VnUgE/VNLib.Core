/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials.Tests
* File: EventProcessorCompatTests.cs 
*
* EventProcessorCompatTests.cs is part of VNLib.Plugins.Essentials.Tests which is part of the larger 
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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using VNLib.Net.Http;
using VNLib.Plugins.Essentials.Content;
using VNLib.Plugins.Essentials.Endpoints;
using VNLib.Plugins.Essentials.Middleware;
using VNLib.Plugins.Essentials.Sessions;
using VNLib.Plugins.Essentials.Tests.Mocks;

namespace VNLib.Plugins.Essentials.Tests
{
    [TestClass]
    public class EventProcessorCompatTests
    {
        private static TestProcessor GetProcessor() => new (new EventProcessorConfig(
            Directory: ".",
            Hostname: "*",
            Log: new DummyLogger(),
            new DummyProcessingOptions()
        ));

        /// <summary>
        /// Sanity checks to confirm session compat middleware priority ordering
        /// </summary>
        [TestMethod]
        public void MiddlewarePriority_SessionCompatOrdering()
        {
            // Should run at the top of the internal range before all other compats
            Assert.IsGreaterThan(MiddlewarePriority.PageRouterCompat, MiddlewarePriority.SessionCompat);
            Assert.IsGreaterThan(MiddlewarePriority.UserRangeMax, MiddlewarePriority.SessionCompat);
            Assert.IsGreaterThan(MiddlewarePriority.VirtualEpCompat, MiddlewarePriority.SessionCompat);
            Assert.IsGreaterThanOrEqualTo(MiddlewarePriority.InternalRangeMax, MiddlewarePriority.SessionCompat);
        }

        /// <summary>
        /// Sanity checks to confirm page router compat middleware priority ordering
        /// </summary>
        [TestMethod]
        public void MiddlewarePriority_PageRouterCompatOrdering()
        {
            // always run after sessions are loaded
            Assert.IsLessThan(MiddlewarePriority.SessionCompat, MiddlewarePriority.PageRouterCompat);
            // After user middleware
            Assert.IsLessThan(MiddlewarePriority.UserRangeMin, MiddlewarePriority.PageRouterCompat);
            // After internal endpoint router
            Assert.IsLessThan(MiddlewarePriority.VirtualEpCompat, MiddlewarePriority.PageRouterCompat);
            // At the end or after all internal middleware
            Assert.IsLessThanOrEqualTo(MiddlewarePriority.InternalRangeMin, MiddlewarePriority.PageRouterCompat);
        }

        /// <summary>
        /// Confirms that the new "service pool" correctly detects and injects matching 
        /// compat middleware for an <see cref="IPageRouter"/> runtime injection
        /// </summary>
        [TestMethod]
        public void EventProcessor_AddsDynamic_PageRouterCompatMwToChain()
        {
            TestProcessor tp = GetProcessor();

            // No page router was supplied, should not contain a page router
            Assert.DoesNotContain(
                mw => mw is PageRouterCompatMiddleware, 
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );

            // Inject new dummy router
            tp.AddDynamicService(typeof(IPageRouter), instance: new DummyPageRouter(FileProcessArgs.Continue));

            // Should now contain a single page router compat middleware instance
            Assert.ContainsSingle(
                mw => mw is PageRouterCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }

        /// <summary>
        /// Confirms that removing a pager router middleware removes the page router compat middleware
        /// after it's been added
        /// </summary>
        [TestMethod]
        public void EventProcessor_RemovesDynamic_PageRouterCompatMwToChain()
        {
            TestProcessor tp = GetProcessor();

            // Inject new dummy provider
            tp.AddDynamicService(typeof(IPageRouter), instance: new DummyPageRouter(FileProcessArgs.Continue));

            // Should have a single page router middleware loaded now
            Assert.ContainsSingle(
                mw => mw is PageRouterCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
       
            tp.RemoveDynamicService(typeof(IPageRouter));

            // Middleware should have been removed from the chain
            Assert.DoesNotContain(
                mw => mw is PageRouterCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }

        /// <summary>
        /// Confirms that the new "service pool" correctly detects and injects matching 
        /// compat middleware for <see cref="ISessionProvider"/> runtime injection
        /// </summary>
        [TestMethod]
        public void EventProcessor_AddsDynamic_SessionCompatMwToChain()
        {
            TestProcessor tp = GetProcessor();

            // No session provider was supplied, make sure there was no middleware injected
            Assert.DoesNotContain(
                mw => mw is SessionCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );

            // Inject new dummy provider
            tp.AddDynamicService(typeof(ISessionProvider), instance: new DummySessionProvider());

            // Should have a single session middleware loaded now
            Assert.ContainsSingle(
                mw => mw is SessionCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }

        /// <summary>
        /// Confirms that removing a session middleware removes the session compat middleware
        /// after it's been added
        /// </summary>
        [TestMethod]
        public void EventProcessor_RemovesDynamic_SessionCompatMwToChain()
        {
            TestProcessor tp = GetProcessor();

            // Inject new dummy provider
            tp.AddDynamicService(typeof(ISessionProvider), instance: new DummySessionProvider());

            // Should have a single session middleware loaded now
            Assert.ContainsSingle(
                mw => mw is SessionCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
            
            tp.RemoveDynamicService(typeof(ISessionProvider));

            // Middleware should have been removed from the chain
            Assert.DoesNotContain(
                mw => mw is SessionCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }
       
        /// <summary>
        /// Checks that the <see cref="EventProcessor"/> always injects a file processor compatibility
        /// middleware shim into the chain.
        /// </summary>
        [TestMethod]
        public void EventProcessor_AlwaysIncludes_FileCompatMwInChain()
        {
            TestProcessor tp = GetProcessor();
           
            Assert.ContainsSingle(
                mw => mw is FileProcessorCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }

        /// <summary>
        /// Checks that the <see cref="EventProcessor"/> always injects a virtual endpoint compatibility
        /// middleware shim into the chain.
        /// </summary>
        [TestMethod]
        public void EventProcessor_AlwaysIncludes_VirtualEpCompatMwInChain()
        {
            TestProcessor tp = GetProcessor();

            Assert.ContainsSingle(
                mw => mw is VirtualEpCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }


        /// <summary>
        /// Checks that the <see cref="EventProcessor"/> always injects pre-process compatibility
        /// middleware shim into the chain
        /// </summary>
        [TestMethod]
        public void EventProcessor_AlwaysIncludes_PreProcCompatMwInChain()
        {
            TestProcessor tp = GetProcessor();

            Assert.ContainsSingle(
                mw => mw is EventProcessor.PreProcessCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }

        /// <summary>
        /// Checks that the <see cref="EventProcessor"/> always injects post-process compatibility
        /// middleware shim into the chain
        /// </summary>
        [TestMethod]
        public void EventProcessor_AlwaysIncludes_PostProcCompatMwInChain()
        {
            TestProcessor tp = GetProcessor();

            Assert.ContainsSingle(
                mw => mw is EventProcessor.PostProcessCompatMiddleware,
                EnumerateMwChain(tp.Options.MiddlewareChain)
            );
        }

        /// <summary>
        /// Checks that the <see cref="EventProcessor"/> always orders the PreProcess
        /// before all other built-in middleware
        /// </summary>
        [TestMethod]
        public void EventProcessor_MiddlewareOrder_PreProcessFirst()
        {
            TestProcessor tp = GetProcessor();

            Assert.IsExactInstanceOfType<EventProcessor.PreProcessCompatMiddleware>(
                EnumerateMwChain(tp.Options.MiddlewareChain).First()
            );
        }

        /// <summary>
        /// Checks that the <see cref="EventProcessor"/> always orders the PostProcess 
        /// after all other built-in middleware
        /// </summary>
        [TestMethod]
        public void EventProcessor_MiddlewareOrder_PostProcessLast()
        {
            TestProcessor tp = GetProcessor();

            Assert.IsExactInstanceOfType<EventProcessor.PostProcessCompatMiddleware>(
                EnumerateMwChain(tp.Options.MiddlewareChain).Last()
            );
        }

        /// <summary>
        /// Gets an enumerator for a <see cref="SemiConsistentMiddlewareChain"/>
        /// for easy linq or array based work
        /// </summary>
        private static IEnumerable<IHttpMiddleware> EnumerateMwChain(IHttpMiddlewareChain mwc)
        {
            LinkedListNode<IHttpMiddleware>? mw = mwc.GetCurrentHead();
            while (mw != null)
            {
                yield return mw.ValueRef;
                mw = mw.Next;
            }
        }

        private sealed class TestProcessor(EventProcessorConfig evp) : EventProcessor(evp)
        {
            public int PostProcessCallCount { get; private set; }

            public int PreProcessCallCount { get; private set; }

            public int TranslatePathCallCount { get; private set; }

            internal void AddDynamicService(Type type, object instance) 
                => ServicePool.SetService(type, instance);

            internal void RemoveDynamicService(Type type)
                => ServicePool.SetService(type, null);

            public override bool ErrorHandler(HttpStatusCode errorCode, IHttpEvent entity) 
                => throw new NotImplementedException();

            public override void PostProcessEntity(HttpEntity entity, ref FileProcessArgs chosenRoutine) 
                => PostProcessCallCount++;

            public override void PreProcessEntity(HttpEntity entity, out FileProcessArgs result)
            {
                result = FileProcessArgs.Continue;
                PreProcessCallCount++;
            }

            public override string TranslateResourcePath(string requestPath)
            {
                TranslatePathCallCount++;
                return requestPath;
            }
        }
    }
}
