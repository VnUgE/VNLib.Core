using System;
using System.Reflection;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using VNLib.Plugins.Essentials.Middleware;

namespace VNLib.Plugins.Essentials.Tests
{
    /// <summary>
    /// Verifies invariants for <see cref="MiddlewarePriority"/> constants
    /// and the compatibility middleware priorities used by <see cref="EventProcessor"/>.
    /// </summary>
    [TestClass]
    public sealed class MiddlewarePriorityTests
    {
        /// <summary>
        /// Verifies that SessionCompat priority is greater than UserRangeMax.
        /// </summary>
        [TestMethod]
        public void SessionCompat_GreaterThan_UserRangeMax()
        {
            Assert.IsGreaterThan(
                MiddlewarePriority.UserRangeMax, 
                MiddlewarePriority.SessionCompat
            );
        }

        /// <summary>
        /// Verifies that VirtualEpCompat priority is less than UserRangeMin.
        /// </summary>
        [TestMethod]
        public void VirtualEpCompat_LessThan_UserRangeMin() 
            => Assert.IsLessThan(MiddlewarePriority.UserRangeMin, MiddlewarePriority.VirtualEpCompat);

        /// <summary>
        /// Verifies that PageRouterCompat priority equals InternalRangeMin.
        /// </summary>
        [TestMethod]
        public void PageRouterCompat_Equals_InternalRangeMin() 
            => Assert.AreEqual(MiddlewarePriority.InternalRangeMin, MiddlewarePriority.PageRouterCompat);

        /// <summary>
        /// Verifies that InternalRangeMax equals <see cref="short.MaxValue"/>.
        /// </summary>
        [TestMethod]
        public void InternalRangeMax_Equals_ShortMaxValue() 
            => Assert.AreEqual(short.MaxValue, MiddlewarePriority.InternalRangeMax);

        /// <summary>
        /// Verifies that InternalRangeMin equals <see cref="short.MinValue"/>.
        /// </summary>
        [TestMethod]
        public void InternalRangeMin_Equals_ShortMinValue() 
            => Assert.AreEqual(short.MinValue, MiddlewarePriority.InternalRangeMin);

        /// <summary>
        /// Verifies that PreProcessCompatMiddleware priority is SessionCompat minus one.
        /// </summary>
        [TestMethod]
        public void PreProcessCompatMiddleware_Priority_Is_SessionCompatMinusOne()
        { 
            MiddlewareImplAttribute attr = typeof(EventProcessor.PreProcessCompatMiddleware)
                .GetCustomAttribute<MiddlewareImplAttribute>();

            Assert.AreEqual(MiddlewarePriority.SessionCompat - 1, attr.Priority);
        }

        /// <summary>
        /// Verifies that PostProcessCompatMiddleware priority is InternalRangeMin minus one.
        /// </summary>
        [TestMethod]
        public void PostProcessCompatMiddleware_Priority_Is_InternalRangeMinMinusOne()
        {
            MiddlewareImplAttribute attr = typeof(EventProcessor.PostProcessCompatMiddleware)
                .GetCustomAttribute<MiddlewareImplAttribute>();

            Assert.AreEqual(MiddlewarePriority.InternalRangeMin - 1, attr.Priority);
        }
    }
}
