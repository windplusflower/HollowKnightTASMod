using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HollowKnightTAS.Companion.Automation;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Movie;
using HollowKnightTAS.Core.SceneCheckpoints;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Companion.Tests;

[TestClass]
public sealed class TimelineRootDeletionTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Set(object owner, string name, object? value) =>
        owner.GetType().GetField(name, Flags)!.SetValue(owner, value);

    private static T Get<T>(object owner, string name) =>
        (T)owner.GetType().GetField(name, Flags)!.GetValue(owner)!;

    private static MovieV2Document BuildMovie(int frames, bool pressLeft = false)
    {
        var inputs = pressLeft
            ? new[] { new GameInputSample(GameInputChannel.Hero, new short[26], null, pressedMask: 1UL << 1) }
            : Array.Empty<GameInputSample>();
        return new MovieV2Document("test",
            new MovieV2Header("game", "api", "mod", MovieProtocolV2.NativeProfileId, MovieProtocolV2.ActionSchemaId,
                false, new string('a', 64), 800, 450),
            new[] { new NativeFrameRun(frames, inputs, new MovieSourceSpan("test", 1, 1, 1), 50, true) });
    }

    [TestMethod]
    public void DeletingRootNodeClearsRootMovieAndPreservesCurrentSequence()
    {
        var root = Path.Combine(Path.GetTempPath(), "hktas-root-del-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var codec = new MovieV2Codec();
            var earlyMovie = codec.WriteCanonical(BuildMovie(10));
            var currentMovie = codec.WriteCanonical(BuildMovie(120, pressLeft: true));
            var snapshot = new InitialSaveSnapshot(new Dictionary<string, byte[]> { ["user1.dat"] = new byte[] { 1 } });

            var store = new StudioTimelineStore(Path.Combine(root, "timelines.json"));
            int tipId = 0;
            store.Update(lib =>
            {
                var tree = lib.Trees[0];
                tree.InitialSavesId = snapshot.Id;
                tree.Add(10, earlyMovie, snapshot.Hashes);
                tipId = tree.UpdateTip(120, currentMovie, snapshot.Hashes, null).Id;
            });

            using var sessions = new SessionRegistry("root-delete-test");
            using var broker = new AutomationBroker(sessions, automationDirectory: Path.Combine(root, "automation"));
            var vm = new MainViewModel(sessions, new MovieEditorService(), new CapabilityBroker(),
                new NativeHostLauncher(AppContext.BaseDirectory), broker);
            Set(vm, "worldlines", store);
            Set(vm, "freshTimeline", null);
            Set(vm, "sequenceInitialSaves", snapshot);
            vm.MovieText = currentMovie;
            var activeTree = store.Library.Trees[0];
            Set(vm, "activeDraftTree", activeTree.Id);
            Set(vm, "activeDraftTip", tipId);
            Set(vm, "lastSavedBranchMovie", currentMovie);
            Set(vm, "lastSavedBranchNative", 120L);
            Set(vm, "selectedTimelineTree", activeTree);
            Set(vm, "selectedWorldline", activeTree.Nodes.Single(n => n.Id == tipId));
            Set(vm, "selectedTimelineNode", activeTree.Nodes[0]);

            var deleteCore = typeof(MainViewModel).GetMethod("DeleteTimelineSelectionCore", Flags)!;
            deleteCore.Invoke(vm, new object[] { false });

            Assert.AreEqual(currentMovie, vm.MovieText);
            Assert.AreEqual("", store.Library.Trees[0].Nodes[0].Movie);
            Assert.AreEqual("", vm.SelectedTimelineTree!.Nodes[0].Movie);
            Assert.IsNull(Get<int?>(vm, "activeDraftTip"));
            Assert.IsNull(Get<string?>(vm, "lastSavedBranchMovie"));
            Assert.AreEqual(-1L, Get<long>(vm, "lastSavedBranchNative"));

            typeof(MainViewModel).GetMethod("UseSelectedWorldline", Flags)!.Invoke(vm, null);
            Assert.AreEqual(currentMovie, vm.MovieText);

            var getPersisted = typeof(MainViewModel).GetMethod("GetPersistedTimelineAndCheckpoints", Flags)!;
            var result = ((TimelineTree? Timeline, IReadOnlyList<SceneCheckpointPacket>? Checkpoints))
                getPersisted.Invoke(vm, new object[] { currentMovie })!;
            Assert.IsNotNull(result.Timeline);
            Assert.AreEqual(currentMovie, result.Timeline.Nodes[0].Movie);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void DeletingOtherBranchNodePreservesSelectedWorldlineAndDraft()
    {
        var root = Path.Combine(Path.GetTempPath(), "hktas-branch-del-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var (vm, store, sessions, broker, _, branchAMovie, branchALeafId, branchBLeafId) = CreateMultiBranchSetup(root);
            using var _s = sessions;
            using var _b = broker;

            var deleteNodeCore = typeof(MainViewModel).GetMethod("DeleteTimelineNodeCore", Flags)!;
            deleteNodeCore.Invoke(vm, new object[] { branchBLeafId, false });

            Assert.IsFalse(store.Library.Trees[0].Nodes.Any(n => n.Id == branchBLeafId));
            Assert.AreEqual(branchAMovie, vm.MovieText);
            Assert.AreEqual(branchALeafId, vm.SelectedWorldline?.Id);
            Assert.AreEqual(branchALeafId, vm.SelectedTimelineNode?.Id);
            Assert.AreEqual(branchALeafId, Get<int?>(vm, "activeDraftTip"));
            Assert.AreEqual(branchAMovie, Get<string?>(vm, "lastSavedBranchMovie"));
            Assert.AreEqual(60L, Get<long>(vm, "lastSavedBranchNative"));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void DeletingNodeClearsOnlyRemovedVideoEndpoints()
    {
        var root = Path.Combine(Path.GetTempPath(), "hktas-video-del-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var (vm, _, sessions, broker, _, _, branchALeafId, branchBLeafId) = CreateMultiBranchSetup(root);
            using var _s = sessions;
            using var _b = broker;

            vm.MarkVideoPointForNode(branchBLeafId, true);
            vm.MarkVideoPointForNode(branchALeafId, false);
            Assert.AreEqual(branchBLeafId, vm.VideoStartNodeId);
            Assert.AreEqual(branchALeafId, vm.VideoEndNodeId);

            var deleteNodeCore = typeof(MainViewModel).GetMethod("DeleteTimelineNodeCore", Flags)!;
            deleteNodeCore.Invoke(vm, new object[] { branchBLeafId, false });

            Assert.IsNull(vm.VideoStartNodeId);
            Assert.AreEqual(branchALeafId, vm.VideoEndNodeId);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void ContextActionsOnOtherBranchDoNotSwitchActiveWorldline()
    {
        var root = Path.Combine(Path.GetTempPath(), "hktas-ctx-actions-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var (vm, store, sessions, broker, _, branchAMovie, branchALeafId, branchBLeafId) = CreateMultiBranchSetup(root);
            using var _s = sessions;
            using var _b = broker;

            vm.SelectedQuickSlot = 2;
            Assert.IsTrue(vm.CanMarkVideoPointForNode(branchBLeafId));
            Assert.IsTrue(vm.CanBindTimelineQuickSlotForNode(branchBLeafId));

            vm.MarkVideoPointForNode(branchBLeafId, true);
            vm.BindTimelineQuickSlotForNode(branchBLeafId);

            Assert.AreEqual(branchBLeafId, vm.VideoStartNodeId);
            Assert.AreEqual($"{store.Library.Trees[0].Id}:{branchBLeafId}:{branchBLeafId}", store.Library.QuickSlots[2]);
            Assert.AreEqual(branchAMovie, vm.MovieText);
            Assert.AreEqual(branchALeafId, vm.SelectedWorldline?.Id);
            Assert.AreEqual(branchALeafId, vm.SelectedTimelineNode?.Id);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    private static (MainViewModel Vm, StudioTimelineStore Store, SessionRegistry Sessions, AutomationBroker Broker, int SharedNodeId, string BranchAMovie, int BranchALeafId, int BranchBLeafId)
        CreateMultiBranchSetup(string root)
    {
        var codec = new MovieV2Codec();
        var sharedMovie = codec.WriteCanonical(BuildMovie(10));
        var branchAMovie = codec.WriteCanonical(BuildMovie(60, pressLeft: false));
        var branchBMovie = codec.WriteCanonical(new MovieV2Document("test",
            new MovieV2Header("game", "api", "mod", MovieProtocolV2.NativeProfileId, MovieProtocolV2.ActionSchemaId,
                false, new string('a', 64), 800, 450),
            new[]
            {
                new NativeFrameRun(10, Array.Empty<GameInputSample>(), new MovieSourceSpan("test", 1, 1, 1), 50, true),
                new NativeFrameRun(50, new[] { new GameInputSample(GameInputChannel.Hero, new short[26], null, pressedMask: 1UL << 1) },
                    new MovieSourceSpan("test", 2, 2, 2), 50, true)
            }));
        var snapshot = new InitialSaveSnapshot(new Dictionary<string, byte[]> { ["user1.dat"] = new byte[] { 1 } });

        var store = new StudioTimelineStore(Path.Combine(root, "timelines.json"));
        int sharedId = 0, branchAId = 0, branchBId = 0;
        store.Update(lib =>
        {
            var tree = lib.Trees[0];
            tree.InitialSavesId = snapshot.Id;
            sharedId = tree.Add(10, sharedMovie, snapshot.Hashes).Id;
            branchAId = tree.UpdateTip(60, branchAMovie, snapshot.Hashes, null).Id;
            branchBId = tree.UpdateTip(60, branchBMovie, snapshot.Hashes, null).Id;
        });

        var sessions = new SessionRegistry("context-action-test-" + Guid.NewGuid().ToString("N"));
        var broker = new AutomationBroker(sessions, automationDirectory: Path.Combine(root, "automation"));
        var vm = new MainViewModel(sessions, new MovieEditorService(), new CapabilityBroker(),
            new NativeHostLauncher(AppContext.BaseDirectory), broker);
        Set(vm, "worldlines", store);
        Set(vm, "freshTimeline", null);
        Set(vm, "sequenceInitialSaves", snapshot);
        vm.MovieText = branchAMovie;
        var activeTree = store.Library.Trees[0];
        Set(vm, "activeDraftTree", activeTree.Id);
        Set(vm, "activeDraftTip", branchAId);
        Set(vm, "lastSavedBranchMovie", branchAMovie);
        Set(vm, "lastSavedBranchNative", 60L);
        Set(vm, "selectedTimelineTree", activeTree);
        Set(vm, "selectedWorldline", activeTree.Nodes.Single(n => n.Id == branchAId));
        Set(vm, "selectedTimelineNode", activeTree.Nodes.Single(n => n.Id == branchAId));
        return (vm, store, sessions, broker, sharedId, branchAMovie, branchAId, branchBId);
    }
}
