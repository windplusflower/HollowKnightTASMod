using System;
using HollowKnightTAS.Companion.Automation;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Movie;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Companion.Tests
{
    [TestClass]
    public sealed class HeroStatsEditingTests
    {
        private static MovieV2Document Movie() => new("herostats", new MovieV2Header("game", "api", "mod",
            MovieProtocolV2.NativeProfileId, MovieProtocolV2.ActionSchemaId, false, new string('a', 64), 800, 450),
            new[] { new NativeFrameRun(20, Array.Empty<GameInputSample>(), new MovieSourceSpan("herostats", 1, 1, 1)) });

        private static string Text(MovieV2Document movie) => new MovieV2Codec().WriteCanonical(movie);

        [TestMethod]
        public void HeroStatsEditsDisplayUndoRedoCopyPasteStatusAndRejectInvalidJson()
        {
            using var sessions = new SessionRegistry("herostats-edit-test");
            using var broker = new AutomationBroker(sessions);
            var vm = new MainViewModel(sessions, new MovieEditorService(), new CapabilityBroker(),
                new NativeHostLauncher(AppContext.BaseDirectory), broker);
            vm.MovieText = Text(Movie());
            vm.RefreshGridCommand.Execute(null);
            var original = vm.MovieText;
            Assert.IsFalse(vm.SequenceBindingStatus.Contains("属性修改", StringComparison.Ordinal));

            var stats = new FrameHeroStats(health: 1, maxHealth: 9, mpCharge: 99, geo: 500);
            Assert.IsTrue(vm.TrySetGridHeroStats(4, stats));
            Assert.AreEqual(stats, vm.InputRows[4].HeroStats);
            Assert.AreEqual("HP:1 MaxHP:9 MP:99 Geo:500", vm.InputRows[4].HeroStatsDisplay);
            Assert.IsNull(vm.InputRows[3].HeroStats);
            Assert.IsNull(vm.InputRows[5].HeroStats);
            Assert.IsTrue(vm.SequenceBindingStatus.Contains("含 1 处属性修改", StringComparison.Ordinal));

            var edited = vm.MovieText;

            Assert.IsFalse(MainViewModel.TryParseHeroStatsJson("{\"health\":10,\"maxHealth\":5}", out _, out _));
            Assert.IsFalse(MainViewModel.TryParseHeroStatsJson("{\"unknown\":1}", out _, out _));
            Assert.IsFalse(MainViewModel.TryParseHeroStatsJson("{}", out _, out _));
            Assert.AreEqual(edited, vm.MovieText);

            vm.UndoGridCommand.Execute(null);
            Assert.AreEqual(original, vm.MovieText);
            Assert.IsFalse(vm.SequenceBindingStatus.Contains("属性修改", StringComparison.Ordinal));

            vm.RedoGridCommand.Execute(null);
            Assert.AreEqual(edited, vm.MovieText);

            vm.PaintGrid(4, 4, "Jump", true);
            Assert.AreEqual(stats, vm.InputRows[4].HeroStats);
            Assert.IsTrue(vm.InputRows[4].Jump);
            vm.SelectedFrameRate = "120";
            vm.SetFrameRateCommand.Execute(null);
            Assert.AreEqual(stats, vm.InputRows[4].HeroStats);
            Assert.AreEqual(120, vm.InputRows[4].FramesPerSecond);

            var slice = (MovieV2Document)typeof(MainViewModel).GetMethod("SliceV2",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(null, new object[] { TimelineTree.Parse(vm.MovieText), 4L, 1L })!;
            var pasted = new MovieV2TimelineEditor().InsertFrames(TimelineTree.Parse(vm.MovieText), 8, slice.Runs);
            Assert.IsTrue(pasted.Success);
            Assert.AreEqual("HP:1 MaxHP:9 MP:99 Geo:500", new VirtualInputRows(pasted.Movie, 0)[8].HeroStatsDisplay);

            Assert.IsTrue(vm.TrySetGridHeroStats(4, null));
            Assert.IsNull(vm.InputRows[4].HeroStats);
            Assert.AreEqual("", vm.InputRows[4].HeroStatsDisplay);
            Assert.IsTrue(vm.InputRows[4].Jump);
        }
    }
}
