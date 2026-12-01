using System;
using System.Linq;
using HollowKnightTAS.Companion.Automation;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Movie;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Companion.Tests
{
    [TestClass]
    public sealed class WarpEditingTests
    {
        private static MovieV2Document Movie() => new("warp", new MovieV2Header("game", "api", "mod",
            MovieProtocolV2.NativeProfileId, MovieProtocolV2.ActionSchemaId, false, new string('a', 64), 800, 450),
            new[] { new NativeFrameRun(20, Array.Empty<GameInputSample>(), new MovieSourceSpan("warp", 1, 1, 1)) });

        private static string Text(MovieV2Document movie) => new MovieV2Codec().WriteCanonical(movie);

        [TestMethod]
        public void WarpEditsDisplayUndoRedoCopyPasteStatusAndRejectInvalidTargets()
        {
            using var sessions = new SessionRegistry("warp-edit-test");
            using var broker = new AutomationBroker(sessions);
            var vm = new MainViewModel(sessions, new MovieEditorService(), new CapabilityBroker(),
                new NativeHostLauncher(AppContext.BaseDirectory), broker);
            vm.MovieText = Text(Movie());
            vm.RefreshGridCommand.Execute(null);
            var original = vm.MovieText;
            Assert.IsFalse(vm.SequenceBindingStatus.Contains("帧传送", StringComparison.Ordinal));

            Assert.IsTrue(vm.TrySetGridWarp(4, "Crossroads_01", "left1"));
            Assert.AreEqual("Crossroads_01", vm.InputRows[4].Warp?.SceneName);
            Assert.AreEqual("left1", vm.InputRows[4].Warp?.EntryGateName);
            Assert.AreEqual("Crossroads_01 (left1)", vm.InputRows[4].WarpDisplay);
            Assert.IsNull(vm.InputRows[3].Warp);
            Assert.IsNull(vm.InputRows[5].Warp);
            Assert.IsTrue(vm.SequenceBindingStatus.Contains("含 1 处帧传送", StringComparison.Ordinal));

            var warped = vm.MovieText;
            Assert.IsFalse(vm.TrySetGridWarp(4, "Menu_Title", "left1"));
            Assert.AreEqual(warped, vm.MovieText);

            vm.UndoGridCommand.Execute(null);
            Assert.AreEqual(original, vm.MovieText);
            Assert.IsFalse(vm.SequenceBindingStatus.Contains("帧传送", StringComparison.Ordinal));

            vm.RedoGridCommand.Execute(null);
            Assert.AreEqual(warped, vm.MovieText);

            vm.PaintGrid(4, 4, "Jump", true);
            Assert.AreEqual("Crossroads_01", vm.InputRows[4].Warp?.SceneName);
            Assert.IsTrue(vm.InputRows[4].Jump);
            vm.SelectedFrameRate = "120";
            vm.SetFrameRateCommand.Execute(null);
            Assert.AreEqual("Crossroads_01", vm.InputRows[4].Warp?.SceneName);
            Assert.AreEqual(120, vm.InputRows[4].FramesPerSecond);

            var slice = (MovieV2Document)typeof(MainViewModel).GetMethod("SliceV2",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(null, new object[] { TimelineTree.Parse(vm.MovieText), 4L, 1L })!;
            var pasted = new MovieV2TimelineEditor().InsertFrames(TimelineTree.Parse(vm.MovieText), 8, slice.Runs);
            Assert.IsTrue(pasted.Success);
            Assert.AreEqual("Crossroads_01 (left1)", new VirtualInputRows(pasted.Movie, 0)[8].WarpDisplay);

            Assert.IsTrue(vm.TrySetGridWarp(4, "", null));
            Assert.IsNull(vm.InputRows[4].Warp);
            Assert.AreEqual("", vm.InputRows[4].WarpDisplay);
            Assert.IsTrue(vm.InputRows[4].Jump);
        }

        [TestMethod]
        public void RoomCatalogLoadsAllGameplayRoomsAndRealGates()
        {
            Assert.IsTrue(HollowKnightRoomCatalog.Entries.Count >= 450);
            Assert.IsTrue(HollowKnightRoomCatalog.Entries.All(e => e.Gates.Count > 0));
            Assert.IsTrue(HollowKnightRoomCatalog.Areas.Count >= 30);

            var town = HollowKnightRoomCatalog.FindByScene("town");
            Assert.IsNotNull(town);
            var sly = town.Gates.SingleOrDefault(g => g.Name == "door_sly");
            Assert.IsNotNull(sly);
            Assert.IsTrue(sly.DisplayText.Contains("Room_shop", StringComparison.Ordinal));

            var crossroads21 = HollowKnightRoomCatalog.FindByScene("Crossroads_21");
            Assert.IsNotNull(crossroads21);
            Assert.IsFalse(crossroads21.Gates.Any(g => g.Name == "top2"));

            Assert.IsNotNull(HollowKnightRoomCatalog.FindByScene("Fungus2_15"));
            Assert.IsNotNull(HollowKnightRoomCatalog.FindByScene("Ruins2_03"));
            Assert.IsNotNull(HollowKnightRoomCatalog.FindByScene("Fungus3_23"));

            var radiance = HollowKnightRoomCatalog.FindByScene("GG_Radiance");
            Assert.IsNotNull(radiance);
            Assert.IsTrue(radiance.Gates.Any(g => g.Name == "door_dreamEnter"));

            Assert.IsTrue(HollowKnightRoomCatalog.Search(null).Count == HollowKnightRoomCatalog.Entries.Count);
            Assert.IsTrue(HollowKnightRoomCatalog.Search("GG_Radiance").Any(e => e.SceneName == "GG_Radiance"));
            Assert.IsTrue(HollowKnightRoomCatalog.Search("德特茅斯").Any(e => e.SceneName == "Town"));
            Assert.IsTrue(HollowKnightRoomCatalog.Search("door_sly").Any(e => e.SceneName == "Town"));
            Assert.IsTrue(HollowKnightRoomCatalog.Search("Room_Colosseum_Gold", "愚人斗兽场").Any(e => e.SceneName == "Room_Colosseum_Gold"));
        }
    }
}
