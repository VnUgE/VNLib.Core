/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials.Tests
* File: SemiConsistentMiddlewareChainTests.cs 
*
* SemiConsistentMiddlewareChainTests.cs is part of VNLib.Plugins.Essentials.Tests which is part of the larger 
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
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using VNLib.Plugins.Essentials.Middleware;

namespace VNLib.Plugins.Essentials.Tests
{

    [TestClass]
    public sealed class SemiConsistentMiddlewareChainTests
    {

        #region Add

        /// <summary>
        /// Verifies that adding middleware items to an empty chain 
        /// increases the chain count and makes the item reachable 
        /// via <see cref="SemiConsistentMiddlewareChain.GetCurrentHead"/>.
        /// </summary>
        [TestMethod]
        public void Add_AddsItem_IncreasesCount()
        {
            SemiConsistentMiddlewareChain mwc = new();

            // Empty on initial construction
            Assert.IsNull(mwc.GetCurrentHead());

            mwc.Add(new DefaultPriorityMw());

            // Should have a single item
            Assert.HasCount(1, EnumerateMwChain(mwc));

            // Two
            mwc.Add(new DefaultPriorityMw());
            Assert.HasCount(2, EnumerateMwChain(mwc));
        }

        /// <summary>
        /// Verifies that adding a null middleware throws <see cref="ArgumentNullException"/>.
        /// </summary>
        [TestMethod]
        public void Add_NullArgument_ThrowsArgumentNullException()
        {
            SemiConsistentMiddlewareChain mwc = new();

            Assert.ThrowsExactly<ArgumentNullException>(() => mwc.Add(null!));
        }

        /// <summary>
        /// Verifies that adding middleware with different <see cref="MiddlewareImplAttribute"/> 
        /// priorities results in the chain being ordered descending by priority and the 
        /// highest priority instance becomes the head.
        /// </summary>
        [TestMethod]
        public void Add_MixedPriorities_OrdersDescending()
        {
            SemiConsistentMiddlewareChain mwc = new();

            // Add many mixed priority unordered
            mwc.Add(new DefaultPriorityMw());
            mwc.Add(new LowestPriorityMw());
            mwc.Add(new HighPriorityMw());
            mwc.Add(new DefaultPriorityMw());
            mwc.Add(new HighestPriorityMw());

            IHttpMiddleware[] asArr = [.. EnumerateMwChain(mwc)];

            // Assert ordering
            Assert.IsExactInstanceOfType<HighestPriorityMw>(    asArr[0]);
            Assert.IsExactInstanceOfType<HighPriorityMw>(       asArr[1]);
            Assert.IsExactInstanceOfType<DefaultPriorityMw>(    asArr[2]);
            Assert.IsExactInstanceOfType<DefaultPriorityMw>(    asArr[3]);
            Assert.IsExactInstanceOfType<LowestPriorityMw>(     asArr[4]);
        }

        /// <summary>
        /// Verifies that middleware without a <see cref="MiddlewareImplAttribute"/> is assigned 
        /// the default priority of 0 and is ordered alongside explicitly default-priority 
        /// middleware.
        /// </summary>
        [TestMethod]
        public void Add_UnattributedMiddleware_OrdersAsDefaultPriority()
        {
            SemiConsistentMiddlewareChain mwc = new();

            IHttpMiddleware unattributed = new NoAttributeMw();
            IHttpMiddleware defaultPrio = new DefaultPriorityMw();

            mwc.Add(unattributed);
            mwc.Add(defaultPrio);
            mwc.Add(new HighPriorityMw());
            mwc.Add(new LowPriorityMw());

            IHttpMiddleware[] arr = [.. EnumerateMwChain(mwc)];

            Assert.HasCount(4, arr);
            
            // Slot 0 always highest priority
            Assert.IsExactInstanceOfType<HighPriorityMw>(arr[0]);
            
            // Next slots may of any order
            Assert.IsTrue(arr[1] is NoAttributeMw or DefaultPriorityMw);
            Assert.IsTrue(arr[2] is NoAttributeMw or DefaultPriorityMw);
            Assert.IsTrue(ReferenceEquals(arr[1], unattributed) || ReferenceEquals(arr[2], unattributed));
            Assert.IsTrue(ReferenceEquals(arr[1], defaultPrio) || ReferenceEquals(arr[2], defaultPrio));

            // Final slot must be lowest priority
            Assert.IsExactInstanceOfType<LowPriorityMw>(arr[3]);
        }

        /// <summary>
        /// Verifies backward compatibility where <see cref="MiddlewareImplOptions.SecurityCritical"/>
        /// maps to <c>Priority = ushort.MaxValue</c> and places the middleware at the head 
        /// of the chain.
        /// </summary>
        [TestMethod]
        public void Add_SecurityCriticalMiddleware_OrdersFirst()
        {
            SemiConsistentMiddlewareChain mwc = new();       

            mwc.Add(new HighPriorityMw());
            mwc.Add(new DefaultPriorityMw());
            mwc.Add(new SecurityCriticalRegressionMw());

            IHttpMiddleware[] arr = [.. EnumerateMwChain(mwc)];

            Assert.HasCount(3, arr);

            // Security is higher priority than high, so must be first 
            Assert.IsExactInstanceOfType<SecurityCriticalRegressionMw>(arr[0]);
            Assert.IsExactInstanceOfType<HighPriorityMw>(arr[1]);
            Assert.IsExactInstanceOfType<DefaultPriorityMw>(arr[2]);
        }

        /// <summary>
        /// Verifies that a middleware type without its own <see cref="MiddlewareImplAttribute"/>
        /// inherits the priority from a base type when inherit:true is used.
        /// </summary>
        [TestMethod]
        public void Add_MiddlewareWithBaseClassAttribute_InheritsPriority()
        {
            SemiConsistentMiddlewareChain chain = new();

            IHttpMiddleware derived = new DerivedUnattributedMw();
            IHttpMiddleware low = new LowPriorityMw();

            chain.Add(low);
            chain.Add(derived);

            IHttpMiddleware[] arr = [.. EnumerateMwChain(chain)];

            Assert.HasCount(2, arr);
            Assert.IsExactInstanceOfType<DerivedUnattributedMw>(arr[0]);
            Assert.IsExactInstanceOfType<LowPriorityMw>(arr[1]);
        }

        /// <summary>
        /// Verifies that an explicit <see cref="MiddlewareImplAttribute"/> on 
        /// a derived type overrides an inherited attribute from a base type.
        /// </summary>
        [TestMethod]
        public void Add_MiddlewareWithDerivedAttribute_OverridesBasePriority()
        {
            SemiConsistentMiddlewareChain chain = new();

            IHttpMiddleware derived = new DerivedAttributedMw();
            IHttpMiddleware baseInst = new BaseAttributedForOverrideMw();

            chain.Add(baseInst);
            chain.Add(derived);

            IHttpMiddleware[] arr = [.. EnumerateMwChain(chain)];

            Assert.HasCount(2, arr);
            Assert.IsExactInstanceOfType<DerivedAttributedMw>(arr[0]);
            Assert.IsExactInstanceOfType<BaseAttributedForOverrideMw>(arr[1]);
        }

        /// <summary>
        /// Verifies that adding items to the chain does not mutate a previously 
        /// captured snapshot of the chain.
        /// </summary>
        [TestMethod]
        public void Add_AddDoesNotMutatePreviousSnapshot()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Add(new DefaultPriorityMw());

            LinkedListNode<IHttpMiddleware>? currentHead = chain.GetCurrentHead();
            Assert.IsNotNull(currentHead);
            Assert.IsNotNull(currentHead.Next);
            Assert.IsNull(currentHead.Next.Next);   // 3rd element is null

            // Add another item then re-assert snapshot is unchanged
            chain.Add(new DefaultPriorityMw());           

            // Chain state is unmodified
            Assert.IsNotNull(currentHead);
            Assert.IsNotNull(currentHead.Next);
            Assert.IsNull(currentHead.Next.Next);

            // New chain should have 3 items
            Assert.HasCount(3, EnumerateMwChain(chain));
        }

        /// <summary>
        /// Verifies that adding middleware after the chain has been cleared
        /// restores the chain with correct ordering and count.
        /// </summary>
        [TestMethod]
        public void Add_AddAfterClear_RestoresChain()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Add(new HighPriorityMw());

            Assert.HasCount(2, EnumerateMwChain(chain));

            chain.Clear();

            Assert.IsNull(chain.GetCurrentHead());

            chain.Add(new LowPriorityMw());
            chain.Add(new HighestPriorityMw());

            IHttpMiddleware[] arr = [.. EnumerateMwChain(chain)];

            Assert.HasCount(2, arr);
            Assert.IsExactInstanceOfType<HighestPriorityMw>(arr[0]);
            Assert.IsExactInstanceOfType<LowPriorityMw>(arr[1]);
        }

        #endregion

        #region Clear

        /// <summary>
        /// Verifies that clearing an empty chain leaves the chain empty and does not throw.
        /// </summary>
        [TestMethod]
        public void Clear_EmptyChain_RemainsEmpty()
        {
            SemiConsistentMiddlewareChain chain = new();

            Assert.IsNull(chain.GetCurrentHead());

            chain.Clear();

            Assert.IsNull(chain.GetCurrentHead());
        }

        /// <summary>
        /// Verifies that clearing a non-empty chain empties the chain and subsequent adds work.
        /// </summary>
        [TestMethod]
        public void Clear_NonEmptyChain_EmptiesChain()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Add(new HighPriorityMw());

            Assert.HasCount(2, EnumerateMwChain(chain));

            chain.Clear();

            Assert.IsNull(chain.GetCurrentHead());
            Assert.IsEmpty(EnumerateMwChain(chain));

            chain.Add(new LowestPriorityMw());
            Assert.HasCount(1, EnumerateMwChain(chain));
        }

        /// <summary>
        /// Verifies that clearing the chain is idempotent.
        /// </summary>
        [TestMethod]
        public void Clear_IsIdempotent()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Clear();
            chain.Clear();

            Assert.IsNull(chain.GetCurrentHead());
            Assert.IsEmpty(EnumerateMwChain(chain));
        }

        /// <summary>
        /// Verifies that clearing the chain does not mutate a previously captured snapshot of the chain.
        /// </summary>
        [TestMethod]
        public void Clear_DoesNotMutatePreviousSnapshot()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Add(new HighPriorityMw());

            LinkedListNode<IHttpMiddleware>? snapshotHead = chain.GetCurrentHead();
            Assert.IsNotNull(snapshotHead);
            Assert.IsNotNull(snapshotHead.Next);
            Assert.IsNull(snapshotHead.Next.Next);

            chain.Clear();

            // Snapshot remains intact
            Assert.IsNotNull(snapshotHead);
            Assert.IsNotNull(snapshotHead.Next);
            Assert.IsNull(snapshotHead.Next.Next);

            // New view is empty
            Assert.IsNull(chain.GetCurrentHead());
            Assert.IsEmpty(EnumerateMwChain(chain));
        }

        /// <summary>
        /// Verifies that clearing a chain with mixed priorities removes all items.
        /// </summary>
        [TestMethod]
        public void Clear_MixedPriorities_RemovesAll()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new LowestPriorityMw());
            chain.Add(new DefaultPriorityMw());
            chain.Add(new HighestPriorityMw());
            chain.Add(new HighPriorityMw());

            Assert.HasCount(4, EnumerateMwChain(chain));

            chain.Clear();

            Assert.IsNull(chain.GetCurrentHead());
            Assert.IsEmpty(EnumerateMwChain(chain));
        }

        #endregion

        #region Remove

        /// <summary>
        /// Verifies that removing items from the chain does not mutate a previously
        /// captured snapshot of the chain.
        /// </summary>
        [TestMethod]
        public void Remove_RemoveDoesNotMutatePreviousSnapshot()
        {
            IHttpMiddleware mw1 = new DefaultPriorityMw();
            IHttpMiddleware mw2 = new DefaultPriorityMw();

            SemiConsistentMiddlewareChain chain = new();

            chain.Add(mw1);
            chain.Add(mw2);

            LinkedListNode<IHttpMiddleware>? currentHead = chain.GetCurrentHead();
            Assert.IsNotNull(currentHead);
            Assert.IsNotNull(currentHead.Next);
            Assert.IsNull(currentHead.Next.Next);   // 3rd element is null

            // Clear the table then-reassert from previous call
            chain.Remove(mw1);
            chain.Remove(mw2);

            // Chain state is unmodified
            Assert.IsNotNull(currentHead);
            Assert.IsNotNull(currentHead.Next);
            Assert.IsNull(currentHead.Next.Next);

            // New chain should be empty
            Assert.IsNull(chain.GetCurrentHead());
        }

        /// <summary>
        /// Verifies that removing a middleware instance that was never added does not throw
        /// and leaves the chain unchanged.
        /// </summary>
        [TestMethod]
        public void Remove_NonexistentMiddleware_ChainUnchanged()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Add(new DefaultPriorityMw());

            IHttpMiddleware[] before = [.. EnumerateMwChain(chain)];
            Assert.HasCount(2, before);

            chain.Remove(new DefaultPriorityMw());

            IHttpMiddleware[] after = [.. EnumerateMwChain(chain)];
            Assert.HasCount(2, after);

            Assert.AreSequenceEqual(before, after);
        }

        /// <summary>
        /// Verifies that removing the head middleware updates the head and the previous 
        /// snapshot remains intact.
        /// </summary>
        [TestMethod]
        public void Remove_HeadUpdatesHeadAndSnapshotStays()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Add(new DefaultPriorityMw());
            chain.Add(new DefaultPriorityMw());

            Assert.HasCount(3, EnumerateMwChain(chain));

            // Get list snapshot before removing the head
            LinkedListNode<IHttpMiddleware> head = chain.GetCurrentHead();
            IHttpMiddleware[] before = [..EnumerateMwChain(chain)];

            // remove head
            chain.Remove(before[0]);

            // New list is missing old head
            IHttpMiddleware[] after = [..EnumerateMwChain(chain)];
            Assert.HasCount(2, after);
            Assert.DoesNotContain(head.Value, after);

            // Re-enumerate the cached chain and assert equal
            IHttpMiddleware[] reEnum = [..EnumerateMwChain(head)];
            Assert.AreSequenceEqual(before, reEnum);
        }

        /// <summary>
        /// Verifies that removing a middle item removes it from the new view while
        /// a previously captured snapshot remains intact.
        /// </summary>
        [TestMethod]
        public void Remove_MiddleRemovesCorrectItemAndSnapshotStays()
        {
            SemiConsistentMiddlewareChain chain = new();

            chain.Add(new DefaultPriorityMw());
            chain.Add(new DefaultPriorityMw());
            chain.Add(new DefaultPriorityMw());

            Assert.HasCount(3, EnumerateMwChain(chain));

            // Get list snapshot before removing the middle node
            LinkedListNode<IHttpMiddleware> head = chain.GetCurrentHead();
            IHttpMiddleware[] before = [..EnumerateMwChain(chain)];

            // remove middle node
            chain.Remove(before[1]);

            // New list is missing middle node
            IHttpMiddleware[] after = [..EnumerateMwChain(chain)];
            Assert.HasCount(2, after);
            Assert.DoesNotContain(before[1], after);

            // Re-enumerate the cached chain and assert equal
            IHttpMiddleware[] reEnum = [..EnumerateMwChain(head)];
            Assert.AreSequenceEqual(before, reEnum);
        }

        #endregion

        /// <summary>
        /// Gets an enumerator for a <see cref="SemiConsistentMiddlewareChain"/>
        /// for easy linq or array based work
        /// </summary>
        private static IEnumerable<IHttpMiddleware> EnumerateMwChain(SemiConsistentMiddlewareChain mwc) 
            => EnumerateMwChain(mwc.GetCurrentHead());

        private static IEnumerable<IHttpMiddleware> EnumerateMwChain(LinkedListNode<IHttpMiddleware>? node)
        {         
            while (node != null)
            {
                yield return node.ValueRef;
                node = node.Next;
            }
        }

        // Intentionally no attribute
        private sealed class NoAttributeMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        // Suppress for regression testing
#pragma warning disable CS0618 // Type or member is obsolete
        [MiddlewareImpl(MiddlewareImplOptions.SecurityCritical)]
#pragma warning restore CS0618 // Type or member is obsolete
        private sealed class SecurityCriticalRegressionMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        [MiddlewareImpl(Priority = 0)]
        private sealed class DefaultPriorityMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        [MiddlewareImpl(Priority = -1)]
        private sealed class LowPriorityMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        [MiddlewareImpl(Priority = 1)]
        private sealed class HighPriorityMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        [MiddlewareImpl(Priority = int.MaxValue)]
        private sealed class HighestPriorityMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        [MiddlewareImpl(Priority = int.MinValue)]
        private sealed class LowestPriorityMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        [MiddlewareImpl(Priority = 42)]
        private abstract class BaseAttributedMw : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        private sealed class DerivedUnattributedMw : BaseAttributedMw
        {
        }

        [MiddlewareImpl(Priority = 10)]
        private abstract class BaseAttributedForOverrideBase : IHttpMiddleware
        {
            public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
                => ValueTask.FromResult(FileProcessArgs.Continue);
        }

        private sealed class BaseAttributedForOverrideMw : BaseAttributedForOverrideBase
        {
        }

        [MiddlewareImpl(Priority = 100)]
        private sealed class DerivedAttributedMw : BaseAttributedForOverrideBase
        {
        }
    }
}
