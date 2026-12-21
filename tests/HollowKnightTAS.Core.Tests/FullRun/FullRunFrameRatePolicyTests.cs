using System;
using HollowKnightTAS.Core.FullRun;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Core.Tests.FullRun
{
    [TestClass]
    public sealed class FullRunFrameRatePolicyTests
    {
        [TestMethod]
        public void InitialStartupLoadingBeforeFirstReadyFrameUsesDefault50Fps()
        {
            var active = FullRunFrameRatePolicy.DefaultFrameRate;

            active = FullRunFrameRatePolicy.ResolveFrameRate(ready: false, active, readyFrameRate: 99.999m);
            Assert.AreEqual(50m, active);

            active = FullRunFrameRatePolicy.ResolveFrameRate(ready: false, active, readyFrameRate: 120m);
            Assert.AreEqual(50m, active);
        }

        [TestMethod]
        public void SceneTransitionReusesPreTransitionFrameRateAndDoesNotPeekNextFrame()
        {
            var active = FullRunFrameRatePolicy.DefaultFrameRate;

            // Execute pre-transition frame at 99.999 FPS.
            active = FullRunFrameRatePolicy.ResolveFrameRate(ready: true, active, readyFrameRate: 99.999m);
            Assert.AreEqual(99.999m, active);

            // Transition / ENTERING_LEVEL frames must keep 99.999 FPS even if the next
            // unconsumed movie frame (or updated recording rate) is 120 FPS.
            for (var loadingFrame = 0; loadingFrame < 60; loadingFrame++)
            {
                active = FullRunFrameRatePolicy.ResolveFrameRate(ready: false, active, readyFrameRate: 120m);
                Assert.AreEqual(99.999m, active);
            }

            // First input-ready frame in the new scene applies the new frame's rate.
            active = FullRunFrameRatePolicy.ResolveFrameRate(ready: true, active, readyFrameRate: 120m);
            Assert.AreEqual(120m, active);
        }

        [TestMethod]
        public void WarpTriggeredBeforeConsumingFrameReusesPreviousExecutedFrameRate()
        {
            // Frame 99 executed at 240 FPS.
            var active = FullRunFrameRatePolicy.ResolveFrameRate(ready: true, FullRunFrameRatePolicy.DefaultFrameRate, 240m);

            // Frame 100 triggers Warp -> ready becomes false before Frame 100 is consumed,
            // so loading frames must reuse Frame 99's 240 FPS rather than Frame 100's 60 FPS.
            active = FullRunFrameRatePolicy.ResolveFrameRate(ready: false, active, readyFrameRate: 60m);
            Assert.AreEqual(240m, active);

            // After arriving in the warped room, Frame 100 executes and switches to 60 FPS.
            active = FullRunFrameRatePolicy.ResolveFrameRate(ready: true, active, readyFrameRate: 60m);
            Assert.AreEqual(60m, active);
        }

        [TestMethod]
        public void LeanS0RestoreNormalizesAndPreservesPreTransitionFrameRateAcrossPostBoundaryLoading()
        {
            // Restoring a checkpoint captured mid-transition at 99.999 FPS keeps 99.999 FPS through C->K.
            var restored = FullRunFrameRatePolicy.NormalizeRestoredFrameRate(99.999m);
            Assert.AreEqual(99.999m, restored);

            var cToK = FullRunFrameRatePolicy.ResolveFrameRate(ready: false, restored, readyFrameRate: 50m);
            Assert.AreEqual(99.999m, cToK);

            // Invalid or legacy zero values safely fall back to 50 FPS.
            Assert.AreEqual(50m, FullRunFrameRatePolicy.NormalizeRestoredFrameRate(0m));
            Assert.AreEqual(50m, FullRunFrameRatePolicy.NormalizeRestoredFrameRate(-1m));
            Assert.AreEqual(50m, FullRunFrameRatePolicy.ResolveFrameRate(ready: false, previousFrameRate: 0m, readyFrameRate: 99.999m));
        }

        [TestMethod]
        public void ReadyFrameWithInvalidRateThrows()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                FullRunFrameRatePolicy.ResolveFrameRate(ready: true, previousFrameRate: 50m, readyFrameRate: 0m));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                FullRunFrameRatePolicy.ResolveFrameRate(ready: true, previousFrameRate: 50m, readyFrameRate: 100001m));
        }
    }
}
