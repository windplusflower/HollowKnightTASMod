using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HollowKnightTAS.Companion.Automation;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Automation;
using HollowKnightTAS.Core.Cryptography;
using HollowKnightTAS.Core.Ipc;
using HollowKnightTAS.Core.Movie;
using HollowKnightTAS.Core.SceneCheckpoints;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Companion.Tests;

[TestClass]
public sealed class TimelineAutoPruneTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Set(object owner, string name, object? value) =>
        owner.GetType().GetField(name, Flags)!.SetValue(owner, value);

    private static T Get<T>(object owner, string name) =>
        (T)owner.GetType().GetField(name, Flags)!.GetValue(owner)!;

    private static MovieV2Document BuildMovie(int frames, int editFrame = -1)
    {
        var doc = new MovieV2Document("test",
            new MovieV2Header("game", "api", "mod", MovieProtocolV2.NativeProfileId, MovieProtocolV2.ActionSchemaId,
                false, new string('a', 64), 800, 450),
            new[] { new NativeFrameRun(frames, Array.Empty<GameInputSample>(), new MovieSourceSpan("test", 1, 1, 1), 50, true) });
        if (editFrame >= 0 && editFrame < frames)
            doc = MovieV2RangeEditor.Paint(doc, editFrame, 1, "Left", true);
        return doc;
    }

    private static string Text(MovieV2Document doc) => new MovieV2Codec().WriteCanonical(doc);

    private static Dictionary<string, string> Baseline() => new() { ["user1.dat"] = "base" };

    [TestMethod]
    public void LegacyTimelineJsonWithoutLastAccessedUtcLoadsAndValidatesCleanly()
    {
        var codec = new MovieV2Codec();
        var movieText = Text(BuildMovie(30, editFrame: 5));
        var legacyCreated = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);
        var legacyLibrary = new
        {
            Version = 1,
            LegacyImported = false,
            ActiveTreeId = "legacy-tree",
            QuickSlots = new Dictionary<int, string>(),
            Trees = new[]
            {
                new
                {
                    Id = "legacy-tree",
                    Name = "Legacy",
                    NextId = 2,
                    OriginalHashes = Baseline(),
                    InitialSavesId = "",
                    Nodes = new object[]
                    {
                        new { Id = 0, ParentId = (int?)null, Frame = 0L, Movie = movieText, IsBranchTip = false, IsUnverified = false, CreatedUtc = legacyCreated },
                        new { Id = 1, ParentId = (int?)0, Frame = 30L, Movie = movieText, IsBranchTip = true, IsUnverified = false, CreatedUtc = legacyCreated.AddMinutes(5) }
                    },
                    Checkpoints = Array.Empty<object>()
                }
            }
        };

        var root = Path.Combine(Path.GetTempPath(), "hktas-legacy-prune-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "timelines.json");
            File.WriteAllText(path, JsonSerializer.Serialize(legacyLibrary));

            var store = new StudioTimelineStore(path);
            var tree = store.Library.Trees.Single();
            Assert.AreEqual(2, tree.Nodes.Count);
            Assert.IsNull(tree.Nodes[0].LastAccessedUtc);
            Assert.IsNull(tree.Nodes[1].LastAccessedUtc);
            Assert.AreEqual(legacyCreated, tree.Nodes[0].EffectiveLastUsedUtc);
            Assert.AreEqual(legacyCreated.AddMinutes(5), tree.Nodes[1].EffectiveLastUsedUtc);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void PruneAutoBranchTipsEvictsOldestUnprotectedAndPrunesOrphanedCheckpoints()
    {
        var tree = new TimelineTree();
        var baseMovie = BuildMovie(100);
        var manual = tree.Add(20, Text(baseMovie), Baseline());
        Assert.IsFalse(manual.IsBranchTip);

        var t0 = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var tips = new List<TimelineNode>();
        for (int i = 0; i < 5; i++)
        {
            var edited = BuildMovie(100, editFrame: 30 + i);
            var tip = tree.UpdateTip(100, Text(edited), Baseline(), null);
            tip.LastAccessedUtc = t0.AddMinutes(i);
            tips.Add(tip);

            var parsed = TimelineTree.Parse(tip.Movie);
            tree.Checkpoints.Add(new TimelineCheckpoint
            {
                CheckpointId = $"cp-{i}",
                Frame = 50,
                TransitionId = i + 1,
                InputPrefixSha256 = MovieV2Prefix.ComputeInputPrefixSha256(parsed, 50)
            });
        }

        // Protect tips[0] even though it is the oldest.
        var protectedIds = new[] { tips[0].Id };
        var (removed, prunedCheckpoints) = tree.PruneAutoBranchTips(protectedIds, maxAutoBranchTips: 3, maxSerializedBytes: int.MaxValue);

        // Expect tips[1] and tips[2] removed (oldest unprotected), keeping tips[0], tips[3], tips[4], manual, and root 0.
        CollectionAssert.AreEquivalent(new[] { tips[1].Id, tips[2].Id }, removed.ToArray());
        CollectionAssert.AreEquivalent(new[] { "cp-1", "cp-2" }, prunedCheckpoints.ToArray());
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == 0));
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == manual.Id));
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == tips[0].Id));
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == tips[3].Id));
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == tips[4].Id));
        Assert.AreEqual(3, tree.Nodes.Count(n => n.IsBranchTip));
    }

    [TestMethod]
    public void PruneAutoBranchTipsRespectsByteBudgetWhileKeepingManualSaves()
    {
        var tree = new TimelineTree();
        var baseMovie = BuildMovie(200);
        var manual = tree.Add(20, Text(baseMovie), Baseline());

        var t0 = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var tips = new List<TimelineNode>();
        for (int i = 0; i < 4; i++)
        {
            var edited = BuildMovie(200, editFrame: 40 + i);
            var tip = tree.UpdateTip(200, Text(edited), Baseline(), null);
            tip.LastAccessedUtc = t0.AddMinutes(i);
            tips.Add(tip);
        }

        var fullSize = JsonSerializer.SerializeToUtf8Bytes(tree).Length;
        // Budget smaller than fullSize, large enough for root + manual + 1 tip.
        var singleNodeBudget = fullSize / 2;
        var (removed, _) = tree.PruneAutoBranchTips(
            new[] { tips[3].Id },
            maxAutoBranchTips: int.MaxValue,
            maxSerializedBytes: singleNodeBudget);

        Assert.IsTrue(removed.Count >= 2);
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == 0));
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == manual.Id));
        Assert.IsTrue(tree.Nodes.Any(n => n.Id == tips[3].Id));
        Assert.IsTrue(JsonSerializer.SerializeToUtf8Bytes(tree).Length <= singleNodeBudget);
    }

    [TestMethod]
    public async Task RepeatedPastEditsWhilePausedDoNotDuplicateExecutedTip()
    {
        var root = Path.Combine(Path.GetTempPath(), "hktas-dedup-tip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var sessions = new SessionRegistry("dedup-tip-test");
            using var boot = new StartupBootController();
            var coordinator = new FullRunMovieCoordinator(boot);
            using var broker = new AutomationBroker(sessions, fullRunMovies: coordinator,
                automationDirectory: Path.Combine(root, "automation"));
            var vm = new MainViewModel(sessions, new MovieEditorService(), new CapabilityBroker(),
                new NativeHostLauncher(AppContext.BaseDirectory), broker, startupBoot: boot, fullRunMovies: coordinator);

            var gate = boot.BeginV2();
            typeof(FullRunMovieCoordinator).GetField("gate", Flags)!.SetValue(coordinator, gate);
            typeof(FullRunMovieCoordinator).GetField("mode", Flags)!.SetValue(coordinator, "Replay");
            var saves = ProtectedSaveSession.Prepare("dedup-test", Path.Combine(root, "original"), Path.Combine(root, "shadow"));
            typeof(FullRunMovieCoordinator).GetField("saves", Flags)!.SetValue(coordinator, saves);

            using var mapping = MemoryMappedFile.OpenExisting("Local\\HKTAS.Boot." + gate.Token + ".V2State");
            using var view = mapping.CreateViewAccessor();
            using var ready = EventWaitHandle.OpenExisting("Local\\HKTAS.Boot." + gate.Token + ".Ready");
            view.Write(92, 1); view.Write(76, 0); view.Write(40, 20L); ready.Set(); boot.Refresh();

            var executedMovie = Text(BuildMovie(100));
            var edit1 = Text(BuildMovie(100, editFrame: 5));
            var edit2 = Text(BuildMovie(100, editFrame: 6));
            var edit3 = Text(BuildMovie(100, editFrame: 7));

            var runtimeSnapshotPath = Path.Combine(coordinator.ShadowRoot, "snap.hktas");
            File.WriteAllText(runtimeSnapshotPath, executedMovie);

            Set(vm, "activeExternalCommand", new AutomationCommandEnvelope(
                "req-1", "req-1", "test", "dedup", new string('a', 64),
                AutomationCommandIds.FullRunSnapshot, AutomationScope.MovieRead, "", "Paused", null,
                IpcPayloadCodec.Serialize(new Dictionary<string, string>())));
            Set(vm, "activeExternalExecute", new Func<AutomationCommandEnvelope, Task<AutomationResultEnvelope>>(cmd =>
            {
                var data = new Dictionary<string, string>
                {
                    ["path"] = runtimeSnapshotPath,
                    ["movieFrame"] = "20"
                };
                return Task.FromResult(new AutomationResultEnvelope(
                    cmd.RequestId, true, "Ok", "", cmd.SessionId, new string('a', 64), 20L, IpcPayloadCodec.Serialize(data)));
            }));

            var store = new StudioTimelineStore(Path.Combine(root, "timelines.json"));
            Set(vm, "worldlines", store);
            Set(vm, "freshTimeline", null);
            var treeId = store.Library.Trees[0].Id;
            Set(vm, "activeDraftTree", treeId);

            // Initial executed tip at frame 20.
            vm.MovieText = executedMovie;
            await vm.SaveCurrentBranchAsync();
            Assert.AreEqual(1, store.Library.Trees[0].Nodes.Count(n => n.IsBranchTip));

            // Edit past frame 5 -> preserves executed tip (frame 20) and creates one draft tip (frame 0).
            vm.MovieText = edit1;
            await vm.SaveCurrentBranchAsync();
            Assert.AreEqual(2, store.Library.Trees[0].Nodes.Count(n => n.IsBranchTip));

            // Edit past frame 6 and frame 7 while still paused at native frame 20 -> updates draft tip in place without duplicating executed tip!
            vm.MovieText = edit2;
            await vm.SaveCurrentBranchAsync();
            vm.MovieText = edit3;
            await vm.SaveCurrentBranchAsync();

            var tree = store.Library.Trees[0];
            Assert.AreEqual(2, tree.Nodes.Count(n => n.IsBranchTip));
            Assert.AreEqual(1, tree.Nodes.Count(n => n.Frame == 20 && n.Movie == executedMovie));
            Assert.AreEqual(1, tree.Nodes.Count(n => n.Movie == edit3));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    private static SceneCheckpointPacket CreateLeanS0Packet(
        SceneCheckpointScope scope,
        string checkpointId,
        long transitionId,
        long resumeMovieFrame,
        SceneCheckpointBinding binding)
    {
        var payload = SceneCheckpointPacket.EncodeSections(
            new Dictionary<string, byte[]>
            {
                ["leanS0"] = Enumerable.Range(0, 256).Select(n => (byte)(n ^ (int)transitionId)).ToArray(),
                ["executionFiles"] = new byte[] { 1, 2, 3, 4 }
            },
            SceneCheckpointHeader.LeanS0SchemaVersion);
        var header = SceneCheckpointHeader.CreateLeanS0(
            checkpointId,
            scope,
            binding,
            SceneCheckpointTrigger.AutoOnLoadBoundary,
            transitionId,
            resumeMovieFrame,
            resumeMovieFrame + 10,
            resumeMovieFrame,
            resumeMovieFrame + 12,
            payload.Length,
            Sha256Utility.ComputeHex(payload));
        return new SceneCheckpointPacket(header, payload);
    }

    [TestMethod]
    public void AutoPruneBranchTipsRetainsSharedSceneCheckpointsInStore()
    {
        var root = Path.Combine(Path.GetTempPath(), "hktas-shared-cp-prune-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var sessions = new SessionRegistry("shared-cp-prune-test");
            using var boot = new StartupBootController();
            var coordinator = new FullRunMovieCoordinator(boot);
            using var broker = new AutomationBroker(sessions, fullRunMovies: coordinator,
                automationDirectory: Path.Combine(root, "automation"));
            var vm = new MainViewModel(sessions, new MovieEditorService(), new CapabilityBroker(),
                new NativeHostLauncher(AppContext.BaseDirectory), broker, startupBoot: boot, fullRunMovies: coordinator);

            var store = new StudioTimelineStore(Path.Combine(root, "timelines.json"));
            Set(vm, "worldlines", store);
            Set(vm, "freshTimeline", null);
            var tree = store.Library.Trees[0];
            var treeId = tree.Id;
            Set(vm, "activeDraftTree", treeId);

            var baseline = new Dictionary<string, string> { ["user1.dat"] = new string('b', 64) };
            var binding = new SceneCheckpointBinding(
                new string('a', 64),
                SceneCheckpointBinding.HashInitialSaves(baseline),
                MovieProtocolV2.NativeProfileId);

            var t0 = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            // Initialize root baseline (frame 0..120 without branch-specific edits).
            var baseMovie = Text(BuildMovie(120));
            tree.Add(0, baseMovie, baseline);

            // Seed initial tip which captures both a shared early checkpoint (frame 20)
            // and a branch-specific late checkpoint (frame 80), plus a stray untracked packet.
            var firstDoc = BuildMovie(120, editFrame: 60);
            var firstMovie = Text(firstDoc);
            var firstTip = tree.UpdateTip(120, firstMovie, baseline, null);
            firstTip.LastAccessedUtc = t0;
            var firstTipId = firstTip.Id;
            var firstBranchId = firstTipId.ToString("x32");

            var scope = vm.SceneCheckpoints.ActivateBranch(treeId, firstBranchId);
            var sharedLease = vm.SceneCheckpoints.BeginCapture(scope, binding, SceneCheckpointTrigger.AutoOnLoadBoundary);
            var sharedPacket = vm.SceneCheckpoints.Publish(sharedLease,
                CreateLeanS0Packet(scope, sharedLease.CaptureId, transitionId: 1, resumeMovieFrame: 20, binding));
            tree.RecordCheckpoint(sharedPacket.Header.CheckpointId, 20, 1, firstMovie);

            var uniqueLease = vm.SceneCheckpoints.BeginCapture(scope, binding, SceneCheckpointTrigger.AutoOnLoadBoundary);
            var uniquePacket = vm.SceneCheckpoints.Publish(uniqueLease,
                CreateLeanS0Packet(scope, uniqueLease.CaptureId, transitionId: 2, resumeMovieFrame: 80, binding));
            tree.RecordCheckpoint(uniquePacket.Header.CheckpointId, 80, 2, firstMovie);

            var strayLease = vm.SceneCheckpoints.BeginCapture(scope, binding, SceneCheckpointTrigger.AutoOnLoadBoundary);
            var strayPacket = vm.SceneCheckpoints.Publish(strayLease,
                CreateLeanS0Packet(scope, strayLease.CaptureId, transitionId: 3, resumeMovieFrame: 95, binding));

            // Create 12 more auto branch tips sharing the first 50 frames so DefaultMaxAutoBranchTips (12)
            // evicts firstTip when StoreBranchTip runs for the 13th tip.
            var storeBranchTip = typeof(MainViewModel).GetMethod("StoreBranchTip", Flags)!;
            MovieV2Document latestDoc = firstDoc;
            for (int i = 1; i <= TimelineTree.DefaultMaxAutoBranchTips; i++)
            {
                latestDoc = BuildMovie(120, editFrame: 60 + i);
                Set(vm, "activeDraftTip", null);
                storeBranchTip.Invoke(vm, new object[] { 120L, Text(latestDoc) });
                var currentTree = store.Library.Trees[0];
                var created = currentTree.Nodes.Last(n => n.IsBranchTip);
                created.LastAccessedUtc = t0.AddMinutes(i);
            }

            var finalTree = store.Library.Trees[0];
            // Oldest tip must have been auto-pruned.
            Assert.IsFalse(finalTree.Nodes.Any(n => n.Id == firstTipId));

            // Branch-only and stray packets are removed from the store.
            var remainingIds = vm.SceneCheckpoints.CatalogTree(treeId).Select(h => h.CheckpointId).ToHashSet(StringComparer.Ordinal);
            Assert.IsFalse(remainingIds.Contains(uniquePacket.Header.CheckpointId));
            Assert.IsFalse(remainingIds.Contains(strayPacket.Header.CheckpointId));

            // Shared early checkpoint captured on the evicted tip MUST remain in both TimelineTree and SceneCheckpoints.
            Assert.IsTrue(remainingIds.Contains(sharedPacket.Header.CheckpointId));
            Assert.IsTrue(finalTree.Checkpoints.Any(c => c.CheckpointId == sharedPacket.Header.CheckpointId));

            var best = vm.FindBestSceneCheckpoint(treeId, 110, latestDoc);
            Assert.IsNotNull(best);
            Assert.AreEqual(sharedPacket.Header.CheckpointId, best!.CheckpointId);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void DeleteNonRootTimelineNodeRetainsSharedSceneCheckpointsInStore()
    {
        var root = Path.Combine(Path.GetTempPath(), "hktas-shared-cp-delete-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var sessions = new SessionRegistry("shared-cp-delete-test");
            using var boot = new StartupBootController();
            var coordinator = new FullRunMovieCoordinator(boot);
            using var broker = new AutomationBroker(sessions, fullRunMovies: coordinator,
                automationDirectory: Path.Combine(root, "automation"));
            var vm = new MainViewModel(sessions, new MovieEditorService(), new CapabilityBroker(),
                new NativeHostLauncher(AppContext.BaseDirectory), broker, startupBoot: boot, fullRunMovies: coordinator);

            var store = new StudioTimelineStore(Path.Combine(root, "timelines.json"));
            Set(vm, "worldlines", store);
            Set(vm, "freshTimeline", null);
            var tree = store.Library.Trees[0];
            var treeId = tree.Id;
            Set(vm, "selectedTimelineTree", tree);
            Set(vm, "activeDraftTree", treeId);

            var baseline = new Dictionary<string, string> { ["user1.dat"] = new string('b', 64) };
            var binding = new SceneCheckpointBinding(
                new string('a', 64),
                SceneCheckpointBinding.HashInitialSaves(baseline),
                MovieProtocolV2.NativeProfileId);

            var baseMovie = Text(BuildMovie(120));
            tree.Add(0, baseMovie, baseline);

            var branchADoc = BuildMovie(120, editFrame: 60);
            var branchBDoc = BuildMovie(120, editFrame: 65);
            var tipA = tree.UpdateTip(120, Text(branchADoc), baseline, null);
            var tipB = tree.UpdateTip(120, Text(branchBDoc), baseline, null);
            Assert.AreNotEqual(tipA.Id, tipB.Id);

            var scope = vm.SceneCheckpoints.ActivateBranch(treeId, tipA.Id.ToString("x32"));
            var sharedLease = vm.SceneCheckpoints.BeginCapture(scope, binding, SceneCheckpointTrigger.AutoOnLoadBoundary);
            var sharedPacket = vm.SceneCheckpoints.Publish(sharedLease,
                CreateLeanS0Packet(scope, sharedLease.CaptureId, transitionId: 1, resumeMovieFrame: 20, binding));
            tree.RecordCheckpoint(sharedPacket.Header.CheckpointId, 20, 1, Text(branchADoc));

            var uniqueLease = vm.SceneCheckpoints.BeginCapture(scope, binding, SceneCheckpointTrigger.AutoOnLoadBoundary);
            var uniquePacket = vm.SceneCheckpoints.Publish(uniqueLease,
                CreateLeanS0Packet(scope, uniqueLease.CaptureId, transitionId: 2, resumeMovieFrame: 80, binding));
            tree.RecordCheckpoint(uniquePacket.Header.CheckpointId, 80, 2, Text(branchADoc));

            var deleteCore = typeof(MainViewModel).GetMethod("DeleteTimelineNodeCore", Flags)!;
            deleteCore.Invoke(vm, new object[] { tipA.Id, false });

            var remainingIds = vm.SceneCheckpoints.CatalogTree(treeId).Select(h => h.CheckpointId).ToHashSet(StringComparer.Ordinal);
            Assert.IsFalse(remainingIds.Contains(uniquePacket.Header.CheckpointId));
            Assert.IsTrue(remainingIds.Contains(sharedPacket.Header.CheckpointId));

            var best = vm.FindBestSceneCheckpoint(treeId, 110, branchBDoc);
            Assert.IsNotNull(best);
            Assert.AreEqual(sharedPacket.Header.CheckpointId, best!.CheckpointId);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
