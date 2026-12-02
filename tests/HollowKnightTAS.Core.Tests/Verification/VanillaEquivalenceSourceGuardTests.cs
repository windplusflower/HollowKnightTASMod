using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Core.Tests.Verification
{
    [TestClass]
    public sealed class VanillaEquivalenceSourceGuardTests
    {
        [TestMethod]
        public void PausedWindowExitUsesSharedSafetyGateWithoutReleasingGameplay()
        {
            var source = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            var pump = ExtractMethod(source, "private void PumpPausedBoundaryCommands()",
                "private void PumpColdRestoreBoundaryCommands()");
            Assert.IsTrue(pump.IndexOf("PumpPausedPersistence()", StringComparison.Ordinal)
                < pump.IndexOf("TryExitFromPausedWindowShortcut()", StringComparison.Ordinal));
            Assert.IsTrue(pump.IndexOf("TryExitFromPausedWindowShortcut()", StringComparison.Ordinal)
                < pump.IndexOf("commands.WaitForActivity", StringComparison.Ordinal));
            StringAssert.Contains(pump, "if (controls.ControlMode != SimulationControlMode.Paused)\n                    pausedWindowExitPending = false;");
            var shortcut = ExtractMethod(source, "private bool TryExitFromPausedWindowShortcut()",
                "private string RequestPausedGameExit()");
            Assert.IsTrue(shortcut.IndexOf("RequestPausedGameExit();", StringComparison.Ordinal)
                < shortcut.IndexOf("ExitApprovedGameProcess();", StringComparison.Ordinal));
            Assert.IsFalse(shortcut.Contains("ReleaseBoundaryForApplicationQuit();"));
            Assert.IsFalse(shortcut.Contains(".Resume("));
            Assert.IsFalse(shortcut.Contains(".Step("));
            var native = ReadRuntimeSource("Ipc", "PausedWindowExitShortcut.cs");
            Assert.IsFalse(native.Contains("PeekMessage("));
            Assert.IsFalse(native.Contains("DispatchMessage("));
            Assert.IsFalse(native.Contains("UnityEngine.Input"));
        }

        [TestMethod]
        public void ColdRestoreRejectsUnapprovedSlotBeforePublishingRestartIntent()
        {
            var manager = ReadRuntimeSource("ReplaySave", "RuntimeReplaySaveManager.cs");
            var prepare = ExtractMethod(manager, "public ColdRestoreIntent PrepareColdRestoreIntent(",
                "return new ColdRestoreIntent(");
            StringAssert.Contains(prepare, "ValidateColdBaselineBeforeHandoff(rootBaseline)");
            Assert.IsTrue(prepare.IndexOf("ValidateColdBaselineBeforeHandoff", StringComparison.Ordinal)
                < prepare.IndexOf("journal.FreezeForReplaySave(", StringComparison.Ordinal));
            var coordinator = ReadRuntimeSource("ReplaySave", "RuntimeReplayRestoreCoordinator.cs");
            var preflight = ExtractMethod(coordinator, "public void ValidateColdBaselineBeforeHandoff(",
                "private BaselineInstallPlan? pendingSourceSlotPlan;");
            StringAssert.Contains(preflight, "plan.RequiresOverwriteApproval");
            Assert.IsFalse(preflight.Contains(".Install("));
            Assert.IsFalse(preflight.Contains("UserOverwriteApproval.Approved"));
        }

        [TestMethod]
        public void SourceSlotApprovalIsBoundedCancellableAndRechecksBytesBeforeWrites()
        {
            var coordinator = ReadRuntimeSource("ReplaySave", "RuntimeReplayRestoreCoordinator.cs");
            var resolve = ExtractMethod(coordinator, "public string ResolveSourceSlotApproval(",
                "public ReplayRestoreHandle Begin(");
            Assert.IsTrue(resolve.IndexOf("if (!approved)", StringComparison.Ordinal)
                < resolve.IndexOf("baselineProvider.Install", StringComparison.Ordinal));
            StringAssert.Contains(resolve, "pendingSourceSlotPlan = null");
            StringAssert.Contains(resolve, "DateTimeOffset.UtcNow > sourceSlotProposalExpiresAt");
            var provider = ReadRuntimeSource("ReplaySave", "DesktopSaveSlotBaselineProvider.cs");
            var install = ExtractMethod(provider, "public BaselineInstallResult Install(",
                "internal void RestoreOriginal(");
            Assert.IsTrue(install.IndexOf("PlanInstall(plan.Bundle", StringComparison.Ordinal)
                < install.IndexOf("CreateBackup(plan)", StringComparison.Ordinal));
            StringAssert.Contains(install, "plan.CurrentModdedSaveData, current.CurrentModdedSaveData");
            StringAssert.Contains(install, "plan.CurrentSaveData, current.CurrentSaveData");
            var dispatcher = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            StringAssert.Contains(dispatcher, "ResolveSourceSlotApproval(approved)");
            StringAssert.Contains(dispatcher, "ResolveSourceSlotApproval(false)");
        }

        [TestMethod]
        public void CombatObservationIncludesTriggerHazardsAndReadOnlyHealthComponents()
        {
            var source = ReadRuntimeSource("Inspector", "BossPracticeWatchProvider.cs");
            var hazards = ExtractMethod(source, "private string BuildHazardCatalog(",
                "private static string Facing(");
            StringAssert.Contains(hazards, "includeTriggers: true");
            StringAssert.Contains(hazards, "\"colliderAvailable\"");
            StringAssert.Contains(hazards, "\"Unavailable\"");
            StringAssert.Contains(hazards, "BuildColliderCatalog(hazard, heroCollider, heroPosition)");
            var health = ExtractMethod(source, "private static string BuildHealthCatalog(",
                "private string BuildHazardCatalog(");
            StringAssert.Contains(health, "GetComponentsInChildren<HealthManager>(true)");
            StringAssert.Contains(health, "health.IsInvincible");
            StringAssert.Contains(health, "health.InvincibleFromDirection");
            foreach (var mutation in new[] { ".Hit(", ".Die(", ".SendEvent(", ".hp =", ".IsInvincible =" })
                Assert.IsFalse(health.Contains(mutation), mutation);
            StringAssert.Contains(source, "\"hero.collidersJson\"");
            StringAssert.Contains(source, "\"primaryHeroCollider\", collider == heroCollider");
        }

        [TestMethod]
        public void InitialSlotLoadUsesNativeMenuWithoutStateOrFileWrites()
        {
            var dispatcher = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            var load = ExtractMethod(dispatcher, "private string LoadExistingGameSlot(",
                "private string QuiesceColdRestoreSource(");
            foreach (var guard in new[] { "slot < 1 || slot > 4", "SimulationControlMode.Running",
                "RuntimePauseController.IsStableTitleMenu()", "journal.CanLoadInitialGameSlot",
                "gameSlotLoadRequested", "saves.IsRestoreActive", "File.Exists(path)",
                "GameManager.instance.LoadGameFromUI(slot)" })
                StringAssert.Contains(load, guard);
            foreach (var forbidden in new[] { "File.Write", "File.Copy", "File.Delete", "PlayerData",
                "HeroController", "ChangeScene", ".Resume(", ".Step(" })
                Assert.IsFalse(load.Contains(forbidden), forbidden);
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            StringAssert.Contains(journal, "!sourceRecordingRoot.PreparationStarted");
            StringAssert.Contains(journal, "currentSaveSlot = manager.profileID");
            StringAssert.Contains(journal.Replace("\r\n", "\n"), "currentSaveSlot,\n                capture,");
        }

        [TestMethod]
        public void ExplicitQuitRequiresIdlePausedPersistenceAndDoesNotResume()
        {
            var dispatcher = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            var quit = ExtractMethod(dispatcher, "private string RequestPausedGameExit()",
                "private string BeginSourceLifecycleReload(");
            StringAssert.Contains(quit, "controls.ControlMode != SimulationControlMode.Paused");
            StringAssert.Contains(quit, "controls.PlaybackMode != PlaybackMode.Idle");
            StringAssert.Contains(quit, "saves.PendingCount != 0 || saves.IsRestoreActive");
            StringAssert.Contains(quit, "gameExitRequested = true");
            Assert.IsFalse(quit.Contains(".Resume("));
            Assert.IsFalse(quit.Contains(".Step("));
            var pump = ExtractMethod(dispatcher, "private void PumpPausedBoundaryCommands()",
                "private void PumpColdRestoreBoundaryCommands()");
            StringAssert.Contains(pump, "if (coldSourceExitRequested)");
            StringAssert.Contains(pump, "if (gameExitRequested)");
            Assert.IsTrue(pump.IndexOf("Dispatch(command, atCompletedFrameBoundary: true)", StringComparison.Ordinal)
                < pump.IndexOf("ExitApprovedGameProcess();", StringComparison.Ordinal));
            StringAssert.Contains(pump, "controls.ReleaseBoundaryForApplicationQuit()");
            var exit = ExtractMethod(dispatcher, "private void ExitApprovedGameProcess()",
                "private bool pausedWindowExitPending;");
            StringAssert.Contains(exit, "if (!startupHandoffExitRequested)");
            StringAssert.Contains(exit, "shutdownCompanionForExit?.Invoke()");
            Assert.IsTrue(exit.IndexOf("shutdownCompanionForExit?.Invoke()", StringComparison.Ordinal)
                < exit.IndexOf("ExitProcess(0);", StringComparison.Ordinal));
        }

        [TestMethod]
        public void ColdHandoffTransfersBackgroundAuthoringPolicyWithoutAdvancing()
        {
            var controls = ReadRuntimeSource("Companion", "RuntimeControlService.cs");
            var adopt = ExtractMethod(controls, "public ControlResult AdoptRestoredPauseBoundary(",
                "public ControlResult PrepareForReplayRestore()");
            StringAssert.Contains(adopt, "pauseBoundaryCommandPump, abortOnFocusLoss: false");
            Assert.IsFalse(adopt.Contains(".Resume("));
            Assert.IsFalse(adopt.Contains(".Step("));
            var pause = ReadRuntimeSource("Control", "RuntimePauseController.cs");
            var transfer = ExtractMethod(pause,
                "public void ReplacePausedBoundaryCommandPump(Action replacement, bool abortOnFocusLoss)",
                "public bool TryTakeCompletedStep(");
            StringAssert.Contains(transfer, "machine.Mode != SimulationControlMode.Paused");
            StringAssert.Contains(transfer, "this.abortOnFocusLoss = abortOnFocusLoss;");
        }

        [TestMethod]
        public void OperationalStatusRequestDoesNotCaptureHeroOrAdvance()
        {
            var dispatcher = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            var branch = ExtractMethod(dispatcher, "if (command.Fields.ContainsKey(\"statusOnly\"))",
                "PublishSnapshot(");
            StringAssert.Contains(branch, "RequireFields(command.Fields, \"requestId\", \"statusOnly\")");
            StringAssert.Contains(branch, "PublishRuntimeStatus(command.Fields[\"requestId\"])");
            Assert.IsFalse(branch.Contains(".Step("));
            Assert.IsFalse(branch.Contains(".Resume("));
        }

        [TestMethod]
        public void InputBatchCursorInheritsJournalHeldWithoutWritingHeroState()
        {
            var controls = ReadRuntimeSource("Companion", "RuntimeControlService.cs");
            StringAssert.Contains(controls, "initialHeld: inputBatchActive");
            StringAssert.Contains(controls, "journal.LastCommittedSample?.Held ?? TasAction.None");
            var playback = ReadRuntimeSource("Playback", "RuntimePlaybackController.cs");
            StringAssert.Contains(playback, "context.InitialHeld");
        }

        [TestMethod]
        public void InputBatchCleanupPrecedesPausedCommandsWithoutAnExtraFrame()
        {
            var controls = ReadRuntimeSource("Companion", "RuntimeControlService.cs");
            var complete = ExtractMethod(controls,
                "internal bool CompletePlaybackAtPausedBoundary()",
                "public ControlResult StartInputBatch(");
            StringAssert.Contains(complete, "SimulationControlMode.Paused");
            StringAssert.Contains(complete, "playback?.CompleteAtPausedBoundary()");
            Assert.IsFalse(complete.Contains(".Step("));
            Assert.IsFalse(complete.Contains(".Resume("));
            var dispatcher = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            var pump = ExtractMethod(dispatcher, "private void PumpPausedBoundaryCommands()",
                "private void PumpColdRestoreBoundaryCommands()");
            var cleanup = pump.IndexOf("controls.CompletePlaybackAtPausedBoundary()", StringComparison.Ordinal);
            Assert.IsTrue(cleanup >= 0);
            Assert.IsTrue(cleanup < pump.IndexOf("PumpPausedPersistence()", StringComparison.Ordinal));
            Assert.IsTrue(cleanup < pump.IndexOf("commands.WaitForActivity(", StringComparison.Ordinal));
        }

        [TestMethod]
        public void ManualBatchStopAlsoInterruptsItsFrameQuota()
        {
            var service = ReadRuntimeSource("Companion", "RuntimeControlService.cs");
            var stop = ExtractMethod(service, "public PlaybackStopResult StopReplay()", "public ControlResult Pause()");
            StringAssert.Contains(stop, "inputBatchActive");
            StringAssert.Contains(stop, "SimulationControlMode.Stepping");
            StringAssert.Contains(stop, "result.Success && interruptInputBatch");
            StringAssert.Contains(stop, "InterruptStepAfterCurrentFrame(\"manual-stop\")");
            Assert.IsFalse(stop.Contains(".Resume("));
        }

        [TestMethod]
        public void ColdTargetCompletesBindingCleanupWithoutAdvancingAnotherInputFrame()
        {
            var replayer = ReadRuntimeSource("Playback", "HeroActionReplayer.cs");
            var complete = ExtractMethod(replayer, "internal bool CompleteAtPausedBoundary()",
                "private void Cleanup(");
            StringAssert.Contains(complete, "machine.Mode != PlaybackMode.Stopping");
            StringAssert.Contains(complete, "machine.StopReason != PlaybackStopReason.Completed");
            StringAssert.Contains(complete, "machine.StopReason != PlaybackStopReason.Manual");
            StringAssert.Contains(complete, "Cleanup(machine.StopReason.Value, string.Empty)");
            Assert.IsFalse(complete.Contains("machine.Advance("));
            Assert.IsFalse(complete.Contains("OnInputManagerUpdated("));
            var restore = ReadRuntimeSource("ReplaySave", "RuntimeReplayRestoreCoordinator.cs");
            var pump = ExtractMethod(restore, "private void PumpColdRestoreBoundary()",
                "private void StartFullReplay(");
            StringAssert.Contains(pump, "SimulationControlMode.Paused");
            StringAssert.Contains(pump, "playbackController?.CompleteAtPausedBoundary()");
            Assert.IsTrue(pump.IndexOf("CaptureAndVerifyTarget()", StringComparison.Ordinal)
                < pump.IndexOf("CompleteAtPausedBoundary()", StringComparison.Ordinal));
            Assert.IsFalse(pump.Contains(".Resume("));
            Assert.IsFalse(pump.Contains(".Step("));
            var replay = ExtractMethod(restore, "private void AdvanceReplay()", "private void CaptureAndVerifyTarget()");
            StringAssert.Contains(replay, "if (restoreStrategy != ReplayRestoreStrategy.VanillaEquivalentColdReplay)");
        }

        [TestMethod]
        public void ColdJournalReanchorsOnlyAfterExactBoundaryAndPreservesSavedBundle()
        {
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            var reanchor = ExtractMethod(journal, "internal void ReanchorColdBaseline(",
                "private void EstablishBaseline(");
            StringAssert.Contains(reanchor, "saved.RecordingOrigin.CompareBoundary(");
            StringAssert.Contains(reanchor, "saved.BaselineSemanticSha256, capture.Sha256");
            StringAssert.Contains(reanchor, "EstablishBaseline(capture, saved)");
            Assert.IsTrue(reanchor.IndexOf("coldRecordingRootVerified = true", StringComparison.Ordinal)
                > reanchor.IndexOf("Cold journal origin could not be established.", StringComparison.Ordinal));
            StringAssert.Contains(journal, "public string RecordingOriginStatus => sourceRecordingRootError.Length == 0");
            StringAssert.Contains(journal, "? (IsAvailable ? \"Ready\" : \"Faulted\")");
            var invalidate = ExtractMethod(journal, "private void InvalidateSourceRecordingRootForLoad()",
                "private void ReleaseSourcePreparationInput()");
            StringAssert.Contains(invalidate, "var hadVerifiedColdRoot = coldRecordingRootVerified;");
            StringAssert.Contains(invalidate, "!hadVerifiedColdRoot && (sourceRecordingRoot == null");
            Assert.IsTrue(invalidate.IndexOf("var hadVerifiedColdRoot", StringComparison.Ordinal)
                < invalidate.IndexOf("coldRecordingRootVerified = false", StringComparison.Ordinal));
            Assert.IsTrue(invalidate.IndexOf("coldRecordingRootVerified = false", StringComparison.Ordinal)
                < invalidate.IndexOf("if (sourceRecordingRootError.Length", StringComparison.Ordinal));
            var status = ExtractMethod(journal, "public string RecordingOriginStatus =>",
                "public string RecordingOriginDetail =>");
            Assert.IsTrue(status.IndexOf("sourceRecordingRootError.Length", StringComparison.Ordinal)
                < status.IndexOf("sourceRecordingRoot == null", StringComparison.Ordinal));
            StringAssert.Contains(journal, "replayBaseline?.BaselineId");
            StringAssert.Contains(journal, "BaselineCaptureResult.Succeeded(replayBaseline, BaselineBundleCodec.Serialize(replayBaseline))");
            var establish = ExtractMethod(journal, "private void EstablishBaseline(",
                "private void OnInputManagerUpdated(");
            StringAssert.Contains(establish, "journal = new ReplayJournal(baselineId, capture.Sha256!)");
            StringAssert.Contains(establish, "coldRecordingRootVerified = false");
            StringAssert.Contains(establish, "persistedSegments.Clear()");
            StringAssert.Contains(establish, "ReplayJournalSegment.GenesisPreviousSha256");
            var restore = ReadRuntimeSource("ReplaySave", "RuntimeReplayRestoreCoordinator.cs");
            var align = ExtractMethod(restore, "private void AdvanceBaselineAlignment()",
                "private bool AdvanceColdRecordingRoot()");
            Assert.IsTrue(align.IndexOf("journal.ReanchorColdBaseline", StringComparison.Ordinal)
                < align.IndexOf("EnterColdBaselineBoundary()", StringComparison.Ordinal));
        }

        [TestMethod]
        public void PlaybackToRawRecordingInheritsLastCommittedHeldState()
        {
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            var end = ExtractMethod(journal, "public void EndPlaybackCapture()",
                "public bool RecordForcedSceneTransition(");
            StringAssert.Contains(end, "recorder.Reset(LastCommittedSample?.Held ?? TasAction.None)");
            Assert.IsTrue(end.IndexOf("recorder.Reset(", StringComparison.Ordinal)
                < end.IndexOf("playbackCaptureActive = false", StringComparison.Ordinal));
            var recorder = ReadRuntimeSource("Playback", "HeroActionRecorder.cs");
            StringAssert.Contains(recorder, "Reset(TasAction initialHeld = TasAction.None)");
            StringAssert.Contains(recorder, "previousHeld = initialHeld;");
            Assert.IsFalse(end.Contains(".inputActions"));
        }

        [TestMethod]
        public void ColdBoundaryAllowsReadOnlyRootAttestationBeforeRelease()
        {
            var dispatcher = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            var allowed = ExtractMethod(dispatcher, "private bool IsAllowedColdBoundaryCommand(string messageType)",
                "private void OnWatchFrame(");
            StringAssert.Contains(allowed, "messageType == IpcMessageTypes.RequestStartupProfileAttestation");
            Assert.IsTrue(allowed.IndexOf("RequestStartupProfileAttestation", StringComparison.Ordinal)
                < allowed.IndexOf("ReplayRestorePhase.BaselineReady", StringComparison.Ordinal));
            Assert.IsFalse(allowed.Contains("IpcMessageTypes.Step"));
            Assert.IsFalse(allowed.Contains("IpcMessageTypes.CommitStateMutation"));
            var handler = ExtractMethod(dispatcher, "case IpcMessageTypes.RequestStartupProfileAttestation:",
                "case IpcMessageTypes.ReportNativeEvidence:");
            StringAssert.Contains(handler, "startupAttestor.Capture().ToFields(");
            Assert.IsFalse(handler.Contains("Resume("));
            Assert.IsFalse(handler.Contains("Step("));
        }

        [TestMethod]
        public void InitialRespawnPreparationNeverInsertsFramesIntoNativeRoutine()
        {
            var source = ReadRuntimeSource("Companion", "RuntimeInitialRespawnPreparation.cs");
            Assert.IsTrue(source.IndexOf("BeginRecordingClockCalibration", StringComparison.Ordinal)
                < source.IndexOf("var routine = original(hero)", StringComparison.Ordinal));
            var arm = ExtractMethod(source, "internal void Arm()", "private IEnumerator OnRespawn(");
            StringAssert.Contains(arm, "BeginRecordingClockCalibration");
            StringAssert.Contains(arm, "if (controller == null) return;");
            StringAssert.Contains(arm, "original(manager);");
            StringAssert.Contains(source, "On.GameManager.Update -= OnGameManagerUpdate;");
            var respawn = ExtractMethod(source, "private IEnumerator OnRespawn(", "private static void Invoke(");
            Assert.IsFalse(respawn.Contains("BeginRecordingClockCalibration"));
            Assert.IsFalse(respawn.Contains("yield return null"));
            Assert.IsFalse(respawn.Contains("for ("));
            StringAssert.Contains(source, "public int InsertedWaitFrames => 0;");
            StringAssert.Contains(source, "CancelRecordingClockCalibration");
            StringAssert.Contains(source, "while (routine.MoveNext()) yield return routine.Current");
            StringAssert.Contains(source, "(routine as IDisposable)?.Dispose()");
            StringAssert.Contains(source, "armed && !consumed");
            StringAssert.Contains(source, "var preparingThisRespawn = armed && !consumed;");
            StringAssert.Contains(respawn, "the native coroutine was not delayed");
            StringAssert.Contains(respawn, "EndPreparation();");
            StringAssert.Contains(source, "if (preparingThisRespawn) NativeStartFrame = Time.frameCount;");
            StringAssert.Contains(source, "if (preparingThisRespawn) nativeCompleted = true;");
            var dispatcher = ReadRuntimeSource("Ipc", "RuntimeCommandDispatcher.cs");
            foreach (var field in new[] { "initialRespawnPreparationStatus", "initialRespawnPreparationError",
                "initialRespawnInsertedWaitFrames", "initialRespawnPreparationStartFrame", "initialRespawnNativeStartFrame" })
                StringAssert.Contains(dispatcher, "fields[\"" + field + "\"]");
            StringAssert.Contains(source, "On.HeroController.Respawn -= OnRespawn");
            Assert.IsFalse(source.Contains("hero.transform"));
            Assert.IsFalse(source.Contains("hero.rb2d"));
            Assert.IsFalse(source.Contains("SendEvent("));
        }

        [TestMethod]
        public void InitialRespawnPreparationIsSharedAndRestoreFailsClosed()
        {
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            var restore = ReadRuntimeSource("ReplaySave", "RuntimeReplayRestoreCoordinator.cs");
            StringAssert.Contains(journal, "if (sourceRecordingRoot != null) PrepareInitialRespawn();");
            var begin = ExtractMethod(restore, "private void BeginBaselineLoad(GameManager manager)", "private void AdvanceLoad()");
            StringAssert.Contains(begin, "RestoreBaseline.RecordingOrigin != null");
            Assert.IsTrue(begin.IndexOf("journal.PrepareInitialRespawn()", StringComparison.Ordinal)
                < begin.IndexOf("manager.LoadGame(", StringComparison.Ordinal));
            StringAssert.Contains(restore, "Fail(ReplaySaveStatus.Failed, journal.InitialRespawnPreparationError)");
        }

        [TestMethod]
        public void RestoreFailureIsBoundedAndDurableBeforePublishingFailure()
        {
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            var restore = ReadRuntimeSource("ReplaySave", "RuntimeReplayRestoreCoordinator.cs");
            var fail = ExtractMethod(restore, "private void Fail(ReplaySaveStatus failureStatus, string reason)",
                "private void CleanupFailedRestore()");
            Assert.IsTrue(fail.IndexOf("PersistRestoreFailure", StringComparison.Ordinal)
                < fail.IndexOf("phase = ReplayRestorePhase.Failed", StringComparison.Ordinal));
            StringAssert.Contains(journal, "last-restore-failure.txt");
            StringAssert.Contains(journal, "text.Length > 16384");
            StringAssert.Contains(journal, "stream.Flush(true)");
        }

        [TestMethod]
        public void StepQuotaDefersTimeScaleCloseUntilEndOfFrameGuard()
        {
            var source = ReadRuntimeSource(
                "Control",
                "RuntimePauseController.cs");
            var committed = ExtractMethod(
                source,
                "public void OnMovieTickCommitted(",
                "public void TriggerControlledFault(");
            var endGuard = ExtractMethod(
                source,
                "internal void OnEndOfFrameGuard()",
                "internal void OnApplicationFocus(");

            AssertDoesNotContain(committed, "strategy.Close(");
            AssertDoesNotContain(committed, "strategy?.Close(");
            StringAssert.Contains(committed, "step-close-deferred");
            StringAssert.Contains(endGuard, "EnforceClosedPauseLease(");
        }

        [TestMethod]
        public void CompletedFrameMovieTickStepPassesThroughVanillaSceneTransitions()
        {
            var pause = ReadRuntimeSource(
                "Control",
                "RuntimePauseController.cs");
            var controls = ReadRuntimeSource(
                "Companion",
                "RuntimeControlService.cs");
            var dispatcher = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandDispatcher.cs");
            var broker = ReadCompanionSource(
                "Automation",
                "AutomationBroker.cs");
            var update = ExtractMethod(
                pause,
                "internal void OnUpdate()",
                "internal void OnFixedUpdate()");
            var committed = ExtractMethod(
                pause,
                "public void OnMovieTickCommitted(",
                "public void TriggerControlledFault(");
            var sceneChanged = ExtractMethod(
                pause,
                "private void OnActiveSceneChanged(",
                "private string OnBeforeSceneLoad(");
            var beforeSceneLoad = ExtractMethod(
                pause,
                "private string OnBeforeSceneLoad(",
                "private bool CanBeginCompletedFrameSceneTransitionPassThrough()");
            var beginPassThrough = ExtractMethod(
                pause,
                "private bool CanBeginCompletedFrameSceneTransitionPassThrough()",
                "private bool IsCompletedFrameSceneTransitionPassThroughActive()");
            var activePassThrough = ExtractMethod(
                pause,
                "private bool IsCompletedFrameSceneTransitionPassThroughActive()",
                "private void EnforceClosedPauseLease(");
            var abort = ExtractMethod(
                pause,
                "private void Abort(",
                "private void EndVirtualClockPause()");

            StringAssert.Contains(
                beginPassThrough,
                "useCompletedFrameBoundaryGate");
            StringAssert.Contains(
                beginPassThrough,
                "machine.Mode == SimulationControlMode.Stepping");
            StringAssert.Contains(beginPassThrough, "machine.ActiveRequest");
            StringAssert.Contains(
                beginPassThrough,
                "request.Value.Boundary == StepBoundary.MovieTick");
            StringAssert.Contains(
                beforeSceneLoad,
                "CanBeginCompletedFrameSceneTransitionPassThrough()");
            StringAssert.Contains(
                beforeSceneLoad,
                "completedFrameSceneTransitionPassThroughActive = true;");
            StringAssert.Contains(
                beforeSceneLoad,
                "CompletedFrameSceneTransitionPassThroughCount++;");
            StringAssert.Contains(
                sceneChanged,
                "!IsCompletedFrameSceneTransitionPassThroughActive()");
            StringAssert.Contains(
                update,
                "!IsCompletedFrameSceneTransitionPassThroughActive()");
            StringAssert.Contains(
                activePassThrough,
                "completedFrameSceneTransitionPassThroughActive");
            StringAssert.Contains(
                activePassThrough,
                "machine.Mode == SimulationControlMode.Stepping");
            StringAssert.Contains(
                activePassThrough,
                "machine.Mode == SimulationControlMode.Paused");
            StringAssert.Contains(
                committed,
                "completedFrameSceneTransitionPassThroughActive = false;");
            StringAssert.Contains(
                abort,
                "completedFrameSceneTransitionPassThroughActive = false;");
            StringAssert.Contains(
                controls,
                "CompletedFrameSceneTransitionPassThroughActive");
            StringAssert.Contains(
                controls,
                "CompletedFrameSceneTransitionPassThroughCount");
            StringAssert.Contains(
                dispatcher,
                "sceneTransitionPassThroughActive");
            StringAssert.Contains(
                dispatcher,
                "sceneTransitionPassThroughCount");
            StringAssert.Contains(
                broker,
                "\"sceneTransitionPassThroughActive\"");
            StringAssert.Contains(
                broker,
                "\"sceneTransitionPassThroughCount\"");

            var transitionMethods = update
                                    + committed
                                    + sceneChanged
                                    + beforeSceneLoad
                                    + beginPassThrough
                                    + activePassThrough;
            AssertDoesNotContain(transitionMethods, "Time.timeScale =");
            AssertDoesNotContain(transitionMethods, "Physics2D.Simulate(");
            AssertDoesNotContain(transitionMethods, "transform.position =");
            AssertDoesNotContain(transitionMethods, "body.position =");
            AssertDoesNotContain(transitionMethods, "body.velocity =");
        }

        [TestMethod]
        public void PausedCompanionBlocksAtCompletedFrameBoundary()
        {
            var pause = ReadRuntimeSource(
                "Control",
                "RuntimePauseController.cs");
            var dispatcher = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandDispatcher.cs");
            var queue = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandQueue.cs");
            var endGuard = ExtractMethod(
                pause,
                "internal void OnEndOfFrameGuard()",
                "internal void OnApplicationFocus(");
            var leaseGuardStart = pause.IndexOf(
                "internal sealed class RuntimePauseLeaseGuard",
                StringComparison.Ordinal);
            Assert.IsTrue(
                leaseGuardStart >= 0,
                "Missing RuntimePauseLeaseGuard source.");
            var leaseGuard = pause.Substring(leaseGuardStart);
            var pump = ExtractMethod(
                dispatcher,
                "private void PumpPausedBoundaryCommands()",
                "private void Dispatch(");

            StringAssert.Contains(
                endGuard,
                "machine.CompletePause()");
            StringAssert.Contains(
                endGuard,
                "machine.Mode == SimulationControlMode.Paused");
            StringAssert.Contains(
                endGuard,
                "pausedBoundaryCommandPump();");
            var boundaryPublish = endGuard.IndexOf(
                "CompletedFrameBoundarySignal.Publish();",
                StringComparison.Ordinal);
            var boundaryPump = endGuard.IndexOf(
                "pausedBoundaryCommandPump();",
                StringComparison.Ordinal);
            Assert.IsTrue(boundaryPublish >= 0);
            Assert.IsTrue(boundaryPublish < boundaryPump);
            StringAssert.Contains(
                pump,
                "commands.WaitForActivity(");
            StringAssert.Contains(pump, "Dispatch(command);");
            StringAssert.Contains(queue, "activity.Set();");
            AssertDoesNotContain(endGuard, "transform.position =");
            AssertDoesNotContain(endGuard, "body.velocity =");
            StringAssert.Contains(leaseGuard, "new WaitForEndOfFrame()");
            StringAssert.Contains(
                leaseGuard,
                "yield return endOfFrame;");
            StringAssert.Contains(
                leaseGuard,
                "owner?.OnEndOfFrameGuard();");
            AssertDoesNotContain(leaseGuard, "private void LateUpdate()");
        }

        [TestMethod]
        public void ReferenceSamplingCommitsAtTheCompletedFrameBoundary()
        {
            var signal = ReadCoreSource(
                "Control",
                "CompletedFrameBoundarySignal.cs");

            StringAssert.Contains(
                signal,
                "post-render-completed-frame-sampling-v1");
            AssertDoesNotContain(signal, "UnityEngine");
        }

        [TestMethod]
        public void CompanionBoundaryGateDoesNotToggleUnityTimeScale()
        {
            var pause = ReadRuntimeSource(
                "Control",
                "RuntimePauseController.cs");
            var controls = ReadRuntimeSource(
                "Companion",
                "RuntimeControlService.cs");
            var dispatcher = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandDispatcher.cs");
            var pauseMethod = ExtractMethod(
                pause,
                "public ControlResult Pause()",
                "public ControlResult Step(");
            var stepMethod = ExtractMethod(
                pause,
                "public ControlResult Step(",
                "public ControlResult Resume()");
            var enforce = ExtractMethod(
                pause,
                "private void EnforceClosedPauseLease(",
                "private void Abort(");

            StringAssert.Contains(
                pause,
                "post-render-end-of-frame-boundary-v2");
            StringAssert.Contains(
                pauseMethod,
                "if (!useCompletedFrameBoundaryGate)");
            StringAssert.Contains(pauseMethod, "strategy.Close();");
            StringAssert.Contains(
                stepMethod,
                "if (!useCompletedFrameBoundaryGate)");
            StringAssert.Contains(stepMethod, "strategy.OpenStepWindow();");
            StringAssert.Contains(
                enforce,
                "if (useCompletedFrameBoundaryGate");
            StringAssert.Contains(
                controls,
                "UsesCompletedFrameBoundaryGate");
            StringAssert.Contains(
                dispatcher,
                "usesCompletedFrameBoundaryGate");
            StringAssert.Contains(dispatcher, "controlGateStrategyId");
            AssertDoesNotContain(pause, "Physics2D.Simulate(");
            AssertDoesNotContain(pause, "transform.position =");
            AssertDoesNotContain(pause, "body.position =");
        }

        [TestMethod]
        public void CandidateUsesStartupClockAndAtomicDeferredRecordingArm()
        {
            var pauseController = ReadRuntimeSource(
                "Control",
                "RuntimePauseController.cs");
            var controlService = ReadRuntimeSource(
                "Companion",
                "RuntimeControlService.cs");
            var recordingArmGate = ReadRuntimeSource(
                "Control",
                "T24DeferredRecordingArmGate.cs");
            StringAssert.Contains(
                recordingArmGate,
                "EventResetMode.ManualReset");
            StringAssert.Contains(
                recordingArmGate,
                "if (consumed || !active.WaitOne(0))");
            StringAssert.Contains(
                controlService,
                "return ArmDeferredPause();");
            StringAssert.Contains(
                controlService,
                "return ArmDeferredReplay();");
            StringAssert.Contains(
                controlService,
                "var pauseResult = activePause.Pause();");
            StringAssert.Contains(
                controlService,
                "var replayResult = StartReplayNow();");
            var releasePending = controlService.IndexOf(
                "if (!gate.ReleaseConsumed)",
                StringComparison.Ordinal);
            var consumeRelease = controlService.IndexOf(
                "if (!gate.TryConsumeRelease())",
                releasePending,
                StringComparison.Ordinal);
            var activationAttempt = controlService.IndexOf(
                "deferredActivationAttempted = true;",
                consumeRelease,
                StringComparison.Ordinal);
            var preRollCount = controlService.IndexOf(
                "deferredNeutralPreRollCompletedFrameCount++;",
                activationAttempt,
                StringComparison.Ordinal);
            Assert.IsTrue(releasePending >= 0);
            Assert.IsTrue(releasePending < consumeRelease);
            Assert.IsTrue(consumeRelease < activationAttempt);
            StringAssert.Contains(
                controlService.Substring(
                    consumeRelease,
                    activationAttempt - consumeRelease),
                "return;");
            Assert.IsTrue(activationAttempt < preRollCount);
            StringAssert.Contains(
                controlService,
                "deferredNeutralPreRollCompletedFrameCount != 1");
            var activation = pauseController.IndexOf(
                "completedFrameBoundaryActivation?.Invoke();",
                StringComparison.Ordinal);
            var completedFrame = pauseController.IndexOf(
                "CompletedFrameBoundarySignal.Publish();",
                activation,
                StringComparison.Ordinal);
            var completePause = pauseController.IndexOf(
                "machine.CompletePause();",
                completedFrame,
                StringComparison.Ordinal);
            Assert.IsTrue(activation >= 0);
            Assert.IsTrue(activation < completedFrame);
            Assert.IsTrue(completedFrame < completePause);
        }

        [TestMethod]
        public void CompanionControlHooksAreLazyAndDisconnectPreservesAnExistingPause()
        {
            var source = ReadRuntimeSource(
                "Companion",
                "RuntimeControlService.cs");
            var constructor = ExtractMethod(
                source,
                "public RuntimeControlService(",
                "public MovieDocument? Movie");
            var startReplay = ExtractMethod(
                source,
                "public PlaybackStartResult StartReplay()",
                "public PlaybackStopResult StopReplay()");
            var cleanup = ExtractMethod(
                source,
                "public void CleanupForDisconnect()",
                "public void Dispose()");
            var requirePause = ExtractMethod(
                source,
                "private RuntimePauseController RequirePause()",
                "private void ThrowIfDisposed()");

            AssertDoesNotContain(constructor, "CreateControllers();");
            StringAssert.Contains(startReplay, "EnsureControllers();");
            StringAssert.Contains(
                requirePause,
                "pause = CreatePauseController();");
            AssertDoesNotContain(
                requirePause,
                "CreatePlaybackController();");
            StringAssert.Contains(cleanup, "DisposeControllers();");
            AssertDoesNotContain(cleanup, "CreateControllers();");
            var pausedCleanup = ExtractMethod(cleanup.Replace("\r\n", "\n"),
                "if (pause?.Mode == SimulationControlMode.Paused)",
                "            try\n            {\n                if (playback?.Mode");
            StringAssert.Contains(pausedCleanup, "playback?.Dispose()");
            StringAssert.Contains(pausedCleanup, "EndJournalPlaybackCapture()");
            StringAssert.Contains(pausedCleanup, "companion-disconnected-pause-retained");
            foreach (var forbidden in new[] { "DisposeControllers()", "pause.Dispose", "pause?.Dispose",
                "adoptedRestoreSettingsLease", ".Resume(", ".Step(", "pause = null" })
                AssertDoesNotContain(pausedCleanup, forbidden);
        }

        [TestMethod]
        public void DisconnectInterruptsBatchOnlyAtCompletedFrameBeforeInputCleanup()
        {
            var control = ReadRuntimeSource("Companion", "RuntimeControlService.cs");
            var cleanup = ExtractMethod(control, "public void CleanupForDisconnect()", "public void Dispose()");
            var stepping = ExtractMethod(cleanup, "if (pause?.Mode == SimulationControlMode.Stepping)",
                "if (pause?.Mode == SimulationControlMode.Pausing)");
            StringAssert.Contains(stepping, "disconnectCleanupPending = true");
            StringAssert.Contains(stepping, "pause.InterruptStepAfterCurrentFrame");
            AssertDoesNotContain(stepping, "Dispose");
            var pump = ExtractMethod(control, "internal bool CompletePlaybackAtPausedBoundary()",
                "public ControlResult StartInputBatch(");
            StringAssert.Contains(pump, "ControlMode == SimulationControlMode.Paused && disconnectCleanupPending");
            StringAssert.Contains(pump, "CleanupForDisconnect()");
            var pause = ReadRuntimeSource("Control", "RuntimePauseController.cs");
            var boundary = ExtractMethod(pause, "internal void OnEndOfFrameGuard()", "private void OnApplicationFocus(");
            StringAssert.Contains(boundary, "machine.InterruptStepAtCompletedBoundary()");
            Assert.IsTrue(boundary.IndexOf("CompletedFrameBoundarySignal.Publish()", StringComparison.Ordinal)
                < boundary.IndexOf("machine.InterruptStepAtCompletedBoundary()", StringComparison.Ordinal));
            Assert.IsTrue(boundary.IndexOf("machine.InterruptStepAtCompletedBoundary()", StringComparison.Ordinal)
                < boundary.IndexOf("RuntimeVirtualClockBoundary.BeginPause()", StringComparison.Ordinal));
        }

        [TestMethod]
        public void ColdRestoreTargetHandoffAdvancesZeroGameplayTicks()
        {
            var control = ReadRuntimeSource(
                "Companion",
                "RuntimeControlService.cs");
            var restore = ReadRuntimeSource(
                "ReplaySave",
                "RuntimeReplayRestoreCoordinator.cs");
            var dispatcher = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandDispatcher.cs");
            var supervisor = ReadCompanionSource(
                "Services",
                "ColdRestoreSupervisor.cs");
            var handoff = ExtractMethod(
                restore,
                "private ReplayRestoreResult CompleteColdTargetHandoff(",
                "public ReplayRestoreResult ReleaseColdBaseline(");
            var adopt = ExtractMethod(
                control,
                "public ControlResult AdoptRestoredPauseBoundary(",
                "public ControlResult PrepareForReplayRestore()");

            AssertDoesNotContain(handoff, "pauseController.Resume(");
            AssertDoesNotContain(handoff, "controls.Resume(");
            StringAssert.Contains(handoff, "coldTargetHandoff(");
            StringAssert.Contains(handoff, "pauseController = null;");
            StringAssert.Contains(handoff, "settingsLease = null;");
            StringAssert.Contains(
                handoff,
                "phase = ReplayRestorePhase.Completed;");

            StringAssert.Contains(
                adopt,
                "restoredPause.ReplacePausedBoundaryCommandPump(");
            StringAssert.Contains(adopt, "pause = restoredPause;");
            StringAssert.Contains(
                adopt,
                "adoptedRestoreSettingsLease = restoredSettings;");
            StringAssert.Contains(adopt, "movie = restoredMovie;");
            AssertDoesNotContain(adopt, "CreatePlaybackController(");
            AssertDoesNotContain(adopt, ".Resume(");
            AssertNoHeroGameplayWriter(adopt);

            StringAssert.Contains(
                dispatcher,
                "controls.AdoptRestoredPauseBoundary");
            StringAssert.Contains(
                supervisor,
                "IpcMessageTypes.ResumeReplaySaveRestore");
            StringAssert.Contains(
                supervisor,
                "await completedTask;");
        }

        [TestMethod]
        public void InteractiveRecordingCannotReuseProcessRootAfterSaveLoad()
        {
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            foreach (var pair in new[]
            {
                new[] { "private void OnSavegameLoad(int slot)", "private void OnAfterSavegameLoad" },
                new[] { "private void OnAfterSavegameLoad(SaveGameData data)", "private void OnNewGame" },
                new[] { "private void OnNewGame()", "private void InvalidateSourceRecordingRootForLoad" }
            })
            {
                StringAssert.Contains(ExtractMethod(journal, pair[0], pair[1]),
                    "InvalidateSourceRecordingRootForLoad();");
            }
            var invalidation = ExtractMethod(journal,
                "private void InvalidateSourceRecordingRootForLoad()",
                "private void EstablishBaseline(");
            StringAssert.Contains(invalidation, "sourceRecordingRoot == null");
            StringAssert.Contains(invalidation, "!sourceRecordingRoot.PreparationStarted && !sourceRecordingRootReady");
            StringAssert.Contains(invalidation, "sourceRecordingRootReady = false;");
            StringAssert.Contains(invalidation, "sourceRecordingRootError =");
            StringAssert.Contains(ExtractMethod(journal,
                "public bool IsAvailable =>", "public bool HasGap =>"),
                "sourceRecordingRootError.Length == 0");
            AssertNoHeroGameplayWriter(invalidation);
        }

        [TestMethod]
        public void SourcePreparationDeadlineIncludesPostHandshakeStabilization()
        {
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            var prepare = ExtractMethod(journal,
                "private void TryEstablishBaselineAtCompletedFrameBoundary()",
                "private bool AdvanceSourceRecordingRoot()");
            var deadline = prepare.IndexOf("sourcePreparationElapsed?.Elapsed.TotalSeconds >= 120d",
                StringComparison.Ordinal);
            Assert.IsTrue(deadline >= 0);
            Assert.IsTrue(deadline < prepare.IndexOf("sourceRecordingRoot?.PreparationStarted", StringComparison.Ordinal));
            Assert.IsTrue(deadline < prepare.IndexOf("IsSupportedBaselineAnchor()", StringComparison.Ordinal));
            StringAssert.Contains(prepare.Substring(deadline, 510), "ReleaseSourcePreparationInput();");
            StringAssert.Contains(journal, "sourcePreparationElapsed = System.Diagnostics.Stopwatch.StartNew();");
            var cleanup = ExtractMethod(journal, "private void ReleaseSourcePreparationInput()",
                "internal void ReanchorColdBaseline(");
            StringAssert.Contains(cleanup, "sourcePreparationElapsed?.Stop();");
            StringAssert.Contains(cleanup, "sourcePreparationElapsed = null;");
        }

        [TestMethod]
        public void InputAttachmentPublishesOnlyAfterAcquisitionAndReportsRollbackFailure()
        {
            var adapter = ReadRuntimeSource("Input", "IHeroInputAdapter.cs");
            var attach = ExtractMethod(adapter, "public void Attach(HeroActions heroActions)",
                "public void Prepare(InputSample sample)");
            Assert.IsTrue(attach.IndexOf("lease = BindingLease.Acquire(", StringComparison.Ordinal)
                < attach.IndexOf("actions = heroActions;", StringComparison.Ordinal));
            var bindingLease = ReadRuntimeSource("Input", "BindingLease.cs");
            var acquire = ExtractMethod(bindingLease, "public static BindingLease Acquire(",
                "public IReadOnlyDictionary<TasAction, float> ReadOriginalValues(");
            StringAssert.Contains(acquire, "catch (Exception attachException)");
            StringAssert.Contains(acquire, "var restored = lease.Restore();");
            StringAssert.Contains(acquire, "if (!restored.Equivalent)");
            StringAssert.Contains(acquire, "attachException);");
        }

        [TestMethod]
        public void RecordingPreparationUsesNativeBindingsAndReleasesBeforeReplay()
        {
            var root = ReadRuntimeSource("Companion", "RuntimeRecordingRootCoordinator.cs");
            StringAssert.Contains(root, "preparationInput.Attach(actions)");
            StringAssert.Contains(root, "input.DetachAndRestore()");
            StringAssert.Contains(root, "if (!restored.Equivalent)");
            Assert.IsTrue(root.IndexOf("preparationInput.Attach(actions)", StringComparison.Ordinal)
                < root.IndexOf("if (!PrepareClockPhase()) return false", StringComparison.Ordinal));
            Assert.IsTrue(root.IndexOf("if (!PrepareClockPhase()) return false", StringComparison.Ordinal)
                < root.IndexOf("ConfigurePayloadRoot();", StringComparison.Ordinal));
            StringAssert.Contains(root, "CancelRecordingClockCalibration");
            var cleanup = ExtractMethod(root, "public void Dispose()", "private void RestorePreparationInput()");
            Assert.IsTrue(cleanup.IndexOf("finally", StringComparison.Ordinal)
                < cleanup.IndexOf("RestorePreparationInput();", StringComparison.Ordinal));
            var controls = ReadRuntimeSource("Companion", "RuntimeControlService.cs");
            foreach (var signature in new[] { "public PlaybackStartResult StartReplay()",
                         "public ControlResult Pause()", "public ControlResult Step(int count)",
                         "public ControlResult StartInputBatch(int count)" })
            {
                var start = controls.IndexOf(signature, StringComparison.Ordinal);
                Assert.IsTrue(start >= 0);
                StringAssert.Contains(controls.Substring(start, Math.Min(180, controls.Length - start)),
                    "RequireRecordingOriginReady();");
            }
            var restore = ReadRuntimeSource("ReplaySave", "RuntimeReplayRestoreCoordinator.cs");
            var release = ExtractMethod(restore, "public ReplayRestoreResult ReleaseColdBaseline(", "public void Dispose()");
            Assert.IsTrue(release.IndexOf("recordingRootCoordinator?.Dispose();", StringComparison.Ordinal)
                < release.IndexOf("StartFullReplay(reusePauseController: true)", StringComparison.Ordinal));
            var journal = ReadRuntimeSource("Playback", "RuntimeReplayJournal.cs");
            StringAssert.Contains(journal, "ReleaseSourcePreparationInput();");
            var menu = ReadRuntimeSource("ReplaySave", "ReplaySaveMenuController.cs");
            StringAssert.Contains(menu, "|| HasOriginNotice)");
            StringAssert.Contains(menu, "if (HasOriginNotice)");
        }

        [TestMethod]
        public void ColdRestoreRequiresSymmetricStartupAttestationBeforeBaselineRelease()
        {
            var attestor = ReadRuntimeSource(
                "Companion",
                "RuntimeStartupProfileAttestor.cs");
            var restore = ReadRuntimeSource(
                "ReplaySave",
                "RuntimeReplayRestoreCoordinator.cs");
            var dispatcher = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandDispatcher.cs");
            var supervisor = ReadCompanionSource(
                "Services",
                "ColdRestoreSupervisor.cs");

            StringAssert.Contains(
                attestor,
                "StartupProfileContract.PayloadReadyEventPrefix");
            StringAssert.Contains(
                attestor,
                "RuntimeVirtualClockRegistered");
            StringAssert.Contains(
                attestor,
                "TimeUpdateResumeBoundaryInstalled");
            StringAssert.Contains(
                attestor,
                "StartupProfileAttestationStatus.Verified");
            AssertDoesNotContain(attestor, "Time.time =");
            AssertDoesNotContain(attestor, "UnityEngine.Random.InitState(");
            AssertNoHeroGameplayWriter(attestor);

            StringAssert.Contains(
                dispatcher,
                "sourceStartup.RootStatus\n"
                + "                    != StartupRecordingRootStatus.Verified");
            StringAssert.Contains(dispatcher, "\"StartupUnverified\"");
            StringAssert.Contains(
                dispatcher,
                "targetStartup.RunId,\n"
                + "                    intent.OperationId");

            var baseline = ExtractMethod(
                restore,
                "private void AdvanceBaselineAlignment()",
                "private bool AdvanceColdRecordingRoot()");
            StringAssert.Contains(
                baseline,
                "if (!coldOriginReady && !AdvanceColdRecordingRoot())");
            StringAssert.Contains(restore, "savedOrigin.CompareBoundary(elapsed,");
            var rootGate = ExtractMethod(
                ReadRuntimeSource("Companion", "RuntimeRecordingRootCoordinator.cs"),
                "public bool Advance()",
                "private void SignalColdRootEvent(string suffix)");
            StringAssert.Contains(restore, "recordingRootCoordinator.Advance()");
            StringAssert.Contains(restore, "Application.onBeforeRender += OnBeforeRender;");
            StringAssert.Contains(restore, "Application.onBeforeRender -= OnBeforeRender;");
            var completed = ExtractMethod(restore,
                "internal void OnCompletedFrame()", "private void AdvanceBaselineAlignment()");
            StringAssert.Contains(completed, "lastColdBaselineFrame == Time.frameCount");
            StringAssert.Contains(completed, "AdvanceBaselineAlignment();");
            StringAssert.Contains(rootGate, "SignalColdRootEvent(\".request\")");
            StringAssert.Contains(
                rootGate,
                "SignalColdRootEvent(\".recording-request\")");
            StringAssert.Contains(
                rootGate,
                "(float)RootBoundarySeconds");
            StringAssert.Contains(rootGate, "ConfigurePayloadRoot();");
            StringAssert.Contains(restore, "rootBoundarySeconds: origin?.RootBoundarySeconds");
            AssertDoesNotContain(rootGate, "Time.time =");
            AssertDoesNotContain(rootGate, "Time.fixedTime =");
            AssertDoesNotContain(rootGate, "UnityEngine.Random.InitState(");
            AssertNoHeroGameplayWriter(rootGate);

            var baselineReady = supervisor.IndexOf(
                "await baselineTask;",
                StringComparison.Ordinal);
            var targetRoot = supervisor.IndexOf(
                "requireRecordingRoot: true",
                baselineReady,
                StringComparison.Ordinal);
            var release = supervisor.IndexOf(
                "IpcMessageTypes.ReleaseColdRestoreBaseline",
                targetRoot,
                StringComparison.Ordinal);
            Assert.IsTrue(baselineReady >= 0);
            Assert.IsTrue(baselineReady < targetRoot);
            Assert.IsTrue(targetRoot < release);
        }

        [TestMethod]
        public void MovieSeekAndPastInputEditsUsePersistedColdTargetOnly()
        {
            var manager = ReadRuntimeSource(
                "ReplaySave",
                "RuntimeReplaySaveManager.cs");
            var restore = ReadRuntimeSource(
                "ReplaySave",
                "RuntimeReplayRestoreCoordinator.cs");
            var dispatcher = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandDispatcher.cs");
            var broker = ReadCompanionSource(
                "Automation",
                "AutomationBroker.cs");
            var supervisor = ReadCompanionSource(
                "Services",
                "ColdRestoreSupervisor.cs");
            var intent = ReadCoreSource(
                "ReplaySave",
                "ColdRestoreIntent.cs");

            StringAssert.Contains(manager, "store.PublishMovieObject(");
            StringAssert.Contains(
                manager,
                "FindNearestCompatible(");
            StringAssert.Contains(restore, "store.LoadMovieObject(");
            StringAssert.Contains(restore, "CreateReplayPrefix(");
            StringAssert.Contains(
                restore,
                ".ReconstructedObservation");
            StringAssert.Contains(dispatcher, "\"ColdRestoreRequired\"");
            AssertDoesNotContain(
                dispatcher,
                "StartMovieSeek(command.Fields);");
            StringAssert.Contains(broker, ".BeginMovieSeekAsync(");
            AssertDoesNotContain(
                broker,
                "IpcMessageTypes.SeekMovieTick,");
            StringAssert.Contains(
                supervisor,
                "ColdRestoreOperationKind.SeekMovieTick");
            StringAssert.Contains(
                intent,
                "must not claim a pre-existing semantic hash");
            AssertNoHeroGameplayWriter(restore);
        }

        [TestMethod]
        public void ReplaySavePumpsAreLazyAndScopedToActiveWork()
        {
            var manager = ReadRuntimeSource(
                "ReplaySave",
                "RuntimeReplaySaveManager.cs");
            var restore = ReadRuntimeSource(
                "ReplaySave",
                "RuntimeReplayRestoreCoordinator.cs");
            var managerStart = ExtractMethod(
                manager,
                "public void Start()",
                "public ReplaySaveRequestResult RequestManualSave(");
            var managerRequest = ExtractMethod(
                manager,
                "public ReplaySaveRequestResult RequestManualSave(",
                "public ReplaySaveRequestResult RequestMovieCheckpointSave(");
            var restoreConstructor = ExtractMethod(
                restore,
                "public RuntimeReplayRestoreCoordinator(",
                "public bool IsActive");
            var restoreBegin = ExtractMethod(
                restore,
                "public ReplayRestoreHandle Begin(",
                "public ReplayRestoreProgress Poll(");

            AssertDoesNotContain(managerStart, "new GameObject(");
            StringAssert.Contains(managerRequest, "EnsureRuntimePump();");
            StringAssert.Contains(
                manager,
                "current?.StopRuntimePumpIfIdle();");
            AssertDoesNotContain(restoreConstructor, "new GameObject(");
            AssertDoesNotContain(
                restoreConstructor,
                "ModHooks.BeforeSceneLoadHook +=");
            StringAssert.Contains(restoreBegin, "EnsureRuntimePump();");
            StringAssert.Contains(restore, "private void StopRuntimePump()");
            StringAssert.Contains(restore, "current.Clear();");
        }

        [TestMethod]
        public void MovieTickRequiresVanillaHeroActionsUpdateInSameRawTick()
        {
            var source = ReadRuntimeSource(
                "Control",
                "RuntimePauseController.cs");
            var authorize = ExtractMethod(
                source,
                "public bool TryAuthorizeMovieTick(",
                "public void OnMovieTickSkipped(");
            var update = ExtractMethod(
                source,
                "private void OnPlayerActionSetUpdate(",
                "private bool HeroActionsMayAdvance(");

            StringAssert.Contains(
                authorize,
                "lastHeroActionUpdateTick != rawInputTick");
            StringAssert.Contains(
                authorize,
                "!lastHeroActionUpdateAdvanced");
            StringAssert.Contains(
                update,
                "ReferenceEquals(");
            StringAssert.Contains(
                update,
                "input.inputActions");
            StringAssert.Contains(
                update,
                "orig(self, updateTick, deltaTime);");
            AssertDoesNotContain(update, ".RegainControl(");
            AssertDoesNotContain(update, ".RelinquishControl(");
            AssertDoesNotContain(update, "transform.position =");
            AssertDoesNotContain(update, "body.velocity =");
        }

        [TestMethod]
        public void ReplayDoesNotSkipExtraWarmupFramesAfterSceneLoad()
        {
            var replayer = ReadRuntimeSource("Playback", "HeroActionReplayer.cs");
            AssertDoesNotContain(replayer, "sceneInputWarmupTicks");
            StringAssert.Contains(replayer, "!movieTickGate.TryAuthorizeMovieTick(inputTick)");
        }

        [TestMethod]
        public void TerminalReleaseCannotBypassPauseOrStepGate()
        {
            var replayer = ReadRuntimeSource(
                "Playback",
                "HeroActionReplayer.cs");
            var playback = ReadRuntimeSource(
                "Playback",
                "RuntimePlaybackController.cs");

            AssertDoesNotContain(
                replayer,
                "if (!IsTerminalRelease(preparedInput))");
            AssertDoesNotContain(
                replayer,
                "ITransitionReleaseMovieTickGate");
            StringAssert.Contains(replayer, "movieTickGate.OnMovieTickSkipped(inputTick)");
            StringAssert.Contains(
                playback,
                "lastRejectionWasGameplayTransition");
            StringAssert.Contains(
                playback,
                "inner?.TryAuthorizeMovieTick(rawInputTick)");
        }

        [TestMethod]
        public void FirstMovieInputIsPrimedAtVanillaHeroActionsUpdate()
        {
            var source = ReadRuntimeSource(
                "Playback",
                "HeroActionReplayer.cs");
            var start = ExtractMethod(
                source,
                "public PlaybackStartResult Start(",
                "public PlaybackStopResult RequestStop(");
            var prime = ExtractMethod(
                source,
                "private void OnPlayerActionSetUpdating(",
                "private void CompleteFirstInputPriming(");

            StringAssert.Contains(start, "TasAction.None");
            StringAssert.Contains(start, "firstInputPending = true;");
            StringAssert.Contains(
                start,
                "On.InControl.PlayerActionSet.Update +=");
            StringAssert.Contains(prime, "ReferenceEquals(self, attachedActions)");
            StringAssert.Contains(prime, "adapter.Prepare(preparedInput);");
            StringAssert.Contains(
                prime,
                "original(self, updateTick, deltaTime);");
            AssertDoesNotContain(prime, ".RegainControl(");
            AssertDoesNotContain(prime, "transform.position =");
            AssertDoesNotContain(prime, "body.velocity =");
        }

        [TestMethod]
        public void NormalPlaybackNeverWritesHeroControlState()
        {
            var source = ReadRuntimeSource(
                "Playback",
                "RuntimePlaybackController.cs");

            AssertDoesNotContain(source, ".RegainControl(");
            AssertDoesNotContain(source, ".RelinquishControl(");
        }

        [TestMethod]
        public void ProductReplayNeverReseedsUnityRandom()
        {
            var source = ReadRuntimeSource(
                "Companion",
                "RuntimeControlService.cs");

            AssertDoesNotContain(source, "Random.InitState(");
            AssertDoesNotContain(source, "Random.state =");
            StringAssert.Contains(
                source,
                "blocked-by-vanilla-equivalence");
        }

        [TestMethod]
        public void ReplaySaveCaptureAndRestoreDoNotWriteHeroPoseOrControl()
        {
            var capture = ReadRuntimeSource(
                "ReplaySave",
                "ReplaySaveSnapshotCapture.cs");
            var restore = ReadRuntimeSource(
                "ReplaySave",
                "RuntimeReplayRestoreCoordinator.cs");

            AssertNoHeroGameplayWriter(capture);
            AssertNoHeroGameplayWriter(restore);
        }

        [TestMethod]
        public void ReplaySaveSnapshotHashDoesNotQuantizeHeroCoordinates()
        {
            var capture = ReadRuntimeSource(
                "ReplaySave",
                "ReplaySaveSnapshotCapture.cs");

            StringAssert.Contains(
                capture,
                "var position = hero.gameObject.transform.position;");
            AssertDoesNotContain(capture, "CanonicalizeStableSeated");
            AssertDoesNotContain(capture, "Math.Round(");
        }

        [TestMethod]
        public void RuntimeHostDoesNotApplyLegacyDeterministicTimingProfile()
        {
            var host = ReadRuntimeSource(
                "Runtime",
                "TasRuntimeHost.cs");
            var settings = ReadRuntimeSource(
                "Settings",
                "TasGlobalSettings.cs");

            AssertDoesNotContain(
                host,
                "new ReplayDeterministicTimingLease(");
            StringAssert.Contains(
                host,
                "effective profile=none");
            StringAssert.Contains(
                settings,
                "public bool ReplaySaveDeterministicTimingEnabled;");
            StringAssert.Contains(
                settings,
                "public bool ReplayDeterministicRngEnabled;");
        }

        [TestMethod]
        public void LegacyReplayTimingTypeCannotWriteUnityClock()
        {
            var source = ReadRuntimeSource(
                "ReplaySave",
                "ReplayDeterministicTimingLease.cs");

            StringAssert.Contains(
                source,
                "public static class ReplayDeterministicTimingLease");
            AssertDoesNotContain(source, "Time.captureDeltaTime =");
            AssertDoesNotContain(source, "Time.fixedDeltaTime =");
            AssertDoesNotContain(source, "Time.timeScale =");
            AssertDoesNotContain(source, "Application.targetFrameRate =");
            AssertDoesNotContain(source, "QualitySettings.vSyncCount =");
        }

        [TestMethod]
        public void OptionalControlPumpsDoNotAllocateBeforeActualUse()
        {
            var dispatcher = ReadRuntimeSource(
                "Ipc",
                "RuntimeCommandDispatcher.cs");
            var companion = ReadRuntimeSource(
                "Companion",
                "RuntimeCompanionService.cs");
            var menu = ReadRuntimeSource(
                "ReplaySave",
                "ReplaySaveMenuController.cs");
            var journal = ReadRuntimeSource(
                "Playback",
                "RuntimeReplayJournal.cs");
            var rng = ReadRuntimeSource(
                "Rng",
                "RuntimeRngProbe.cs");
            var inspector = ReadRuntimeSource(
                "Inspector",
                "RuntimeInspector.cs");
            var dispatcherConstructor = ExtractMethod(
                dispatcher,
                "public RuntimeCommandDispatcher(",
                "public RuntimeControlService Controls");
            var companionStart = ExtractMethod(
                companion,
                "public void Start()",
                "public void Dispose()");
            var menuConstructor = ExtractMethod(
                menu,
                "public ReplaySaveMenuController(",
                "public bool Visible");
            var journalStart = ExtractMethod(
                journal,
                "public void Start()",
                "public void Flush()");
            var rngConstructor = ExtractMethod(
                rng,
                "public RuntimeRngProbe(",
                "public RuntimeRngCapabilityResolution Capability");
            var rngDiagnostics = ExtractMethod(
                rng,
                "internal void EnableDiagnostics()",
                "public void DisableHooksForDiagnosticControl()");
            var inspectorConstructor = ExtractMethod(
                inspector,
                "public RuntimeInspector(",
                "public bool Enabled");

            AssertDoesNotContain(dispatcherConstructor, "new GameObject(");
            AssertDoesNotContain(companionStart, "new GameObject(");
            AssertDoesNotContain(menuConstructor, "new GameObject(");
            AssertDoesNotContain(journalStart, "new GameObject(");
            AssertDoesNotContain(
                journalStart,
                "Application.onBeforeRender +=");
            AssertDoesNotContain(journal, "RuntimeReplayJournalRunner");
            AssertDoesNotContain(rngConstructor, "new GameObject(");
            AssertDoesNotContain(rngConstructor, "hooks.Attach();");
            AssertDoesNotContain(rng, "RuntimeRngProbeRunner");
            AssertDoesNotContain(inspectorConstructor, "new GameObject(");
            StringAssert.Contains(
                dispatcherConstructor,
                "On.GameManager.Update += OnGameManagerUpdate;");
            StringAssert.Contains(
                companionStart,
                "On.GameManager.Update += OnGameManagerUpdate;");
            StringAssert.Contains(
                menuConstructor,
                "On.GameManager.Update += OnGameManagerUpdate;");
            StringAssert.Contains(
                dispatcher,
                "controls.RuntimePumpRequired");
            StringAssert.Contains(
                dispatcher,
                "OnLateUpdate();");
            StringAssert.Contains(
                companion,
                "if (!settings.CompanionOverlayEnabled)");
            StringAssert.Contains(
                companion,
                "OverlayStableGameplayUpdateCount = 30");
            StringAssert.Contains(
                menu,
                "visible || activeRestore.HasValue");
            StringAssert.Contains(
                journalStart,
                "InputManager.OnUpdate += OnInputManagerUpdated;");
            StringAssert.Contains(
                journal,
                "TryEstablishBaselineAtCompletedFrameBoundary();");
            StringAssert.Contains(
                journal,
                "Application.onBeforeRender += OnBeforeRender;");
            StringAssert.Contains(
                journal,
                "Application.onBeforeRender -= OnBeforeRender;");
            StringAssert.Contains(
                journal,
                "TickPhase.LateUpdateEnd");
            StringAssert.Contains(rngDiagnostics, "hooks.Attach();");
            StringAssert.Contains(
                inspectorConstructor,
                "journal.BaselineEstablished += OnBaselineEstablished;");
            StringAssert.Contains(
                inspectorConstructor,
                "runtimePumpRequested && journal.IsAvailable");
            StringAssert.Contains(
                ReadRuntimeSource(
                    "Companion",
                    "RuntimeControlService.cs"),
                "public bool RuntimePumpRequired =>");
        }

        [TestMethod]
        public void ManualTasUsesSemanticStudioUiAndFailsClosedOnAudit()
        {
            var root = FindRepositoryRoot();
            var xaml = File.ReadAllText(
                Path.Combine(
                    root,
                    "src",
                    "HollowKnightTAS.Companion",
                    "MainWindow.xaml"));
            var viewModel = File.ReadAllText(
                Path.Combine(
                    root,
                    "src",
                    "HollowKnightTAS.Companion",
                    "ViewModels",
                    "MainViewModel.cs"));

            foreach (var automationId in new[]
                     {
                         "HktasStudio.MainWindow",
                         "HktasStudio.StatusText",
                         "HktasStudio.ConnectionBadge",
                         "HktasStudio.PlayPauseButton",
                         "HktasStudio.FrameAdvanceButton",
                         "HktasStudio.InputGridTab",
                         "HktasStudio.InputGrid"
                     })
            {
                StringAssert.Contains(xaml, automationId);
            }

            StringAssert.Contains(
                viewModel,
                "var expectedMovieTick = expectedModeRequired");
            StringAssert.Contains(viewModel, "\"Paused\"");
            StringAssert.Contains(
                viewModel,
                "expectedMovieTick,");
            StringAssert.Contains(
                viewModel,
                "copy.Remove(\"requestId\")");
            StringAssert.Contains(
                viewModel,
                "automationArguments,");
        }

        [TestMethod]
        public void ReplayDrivesRawControlSignalAndObservesVanillaCommittedEdges()
        {
            var adapter = ReadRuntimeSource(
                "Input",
                "IHeroInputAdapter.cs");
            var replayer = ReadRuntimeSource(
                "Playback",
                "HeroActionReplayer.cs");

            StringAssert.Contains(adapter, "MatchesControlSignal");
            StringAssert.Contains(adapter, "CommittedEdgesMatch");
            StringAssert.Contains(
                replayer,
                "actual.MatchesControlSignal(preparedInput)");
            StringAssert.Contains(
                replayer,
                "actual.CommittedEdgesMatch(preparedInput)");
            StringAssert.Contains(
                replayer,
                "edges as an observed vanilla result");
            AssertDoesNotContain(
                replayer,
                "var matches = actual.Matches(preparedInput);");
        }

        [TestMethod]
        public void ReferenceInputHandshakeUsesTheVanillaRuntimeTransitionGate()
        {
            var playback = ReadRuntimeSource(
                "Playback",
                "RuntimePlaybackController.cs");
            var replayer = ReadRuntimeSource(
                "Playback",
                "HeroActionReplayer.cs");
            var replayerInputUpdate = ExtractMethod(
                replayer,
                "private void OnInputManagerUpdated(",
                "private void Cleanup(");
            var runtimeGate = ExtractMethod(
                playback,
                "public bool TryAuthorizeMovieTick(ulong rawInputTick)",
                "public bool TryAuthorizeTransitionRelease(");
            var runtimeReacquire = ExtractMethod(
                playback,
                "private void TryReacquireHeroControlAfterScene()",
                "private void EnsureSceneTransitionFinishedSubscription()");
            var runtimeEarlyUpdate = ExtractMethod(
                playback,
                "internal void OnUpdate()",
                "internal void OnFixedUpdate()");
            var runtimeTransitionGate = ExtractMethod(
                playback,
                "private bool IsTransitionInputBlocked(ulong rawInputTick)",
                "private static bool IsVanillaGameplayTickOpenAtUpdateBegin()");
            var runtimeFrameStartGate = ExtractMethod(
                playback,
                "private static bool IsVanillaGameplayTickOpenAtUpdateBegin()",
                "private bool TryApplyReplaySceneBoundary(");

            foreach (var required in new[]
            {
                "manager.gameState != GameState.PLAYING",
                "manager.IsInSceneTransition",
                "hero.gameObject.activeInHierarchy",
                "input.inputActions == null",
                "!scene.IsValid()",
                "!scene.isLoaded",
                "hero.cState.transitioning"
            })
            {
                StringAssert.Contains(runtimeGate, required);
                StringAssert.Contains(runtimeFrameStartGate, required);
            }
            StringAssert.Contains(playback, "\"Challenge Start\"");
            StringAssert.Contains(
                runtimeFrameStartGate,
                "\"Challenge Start\"");
            StringAssert.Contains(
                runtimeEarlyUpdate,
                "frameOpenAtUpdateBegin =");
            StringAssert.Contains(
                runtimeEarlyUpdate,
                "IsVanillaGameplayTickOpenAtUpdateBegin();");
            StringAssert.Contains(
                runtimeTransitionGate,
                "if (!frameOpenAtUpdateBegin)");
            StringAssert.Contains(
                playback,
                "pendingHeroControlReacquire = true;");
            AssertDoesNotContain(runtimeReacquire, "hero.acceptingInput");
            StringAssert.Contains(
                runtimeReacquire,
                "pendingHeroControlReacquire = false;");
            AssertDoesNotContain(replayer, "sceneInputWarmupTicks");
            var runtimeAuthorization = replayerInputUpdate.IndexOf(
                "!movieTickGate.TryAuthorizeMovieTick(inputTick)",
                StringComparison.Ordinal);
            Assert.IsTrue(runtimeAuthorization >= 0);
        }

        [TestMethod]
        public void ExternalRngSynchronizationIsRootOnlyAndSceneLifecycleIsNative()
        {
            var payload = ReadClockPayloadSource("ClockController.cs");

            StringAssert.Contains(
                payload,
                "external-unity-startup-continuous-clock-v40-native-scene-lifecycle");
            StringAssert.Contains(
                payload,
                "unity-init-state-at-root-only-native-scene-lifecycle-v19");
            StringAssert.Contains(
                payload,
                "UnityEngine.Random.InitState(appliedSeed);");
            AssertDoesNotContain(payload, "GameManager.SceneTransitionBegan +=");
            AssertDoesNotContain(payload, ".IsActivationAllowed =");
            AssertDoesNotContain(payload, "SceneLoadFinishEventField");
            AssertDoesNotContain(payload, "TryBeginSceneClockExclusion");
            AssertDoesNotContain(payload, "SceneRngSeedDerivation.Derive(");
            AssertDoesNotContain(payload, "\"transition-start\"");
            AssertDoesNotContain(payload, "\"gameplay-ready\"");
            Assert.AreEqual(4, payload.Split("ApplyRandomSynchronization(",
                StringSplitOptions.None).Length - 1,
                "Only the root/full-run handshakes and the helper declaration may remain.");
            StringAssert.Contains(
                payload,
                "On.InControl.PlayerActionSet.Update +=");
            StringAssert.Contains(
                payload,
                "ReferenceEquals(InputHandler.Instance?.inputActions, self)");
            Assert.AreEqual(
                1,
                payload.Split(
                    "UnityEngine.Random.InitState(",
                    StringSplitOptions.None).Length - 1);
            StringAssert.Contains(payload, "EventResetMode.ManualReset");
            StringAssert.Contains(
                payload,
                "HollowKnightTAS.T24.RngSync.");
            StringAssert.Contains(
                payload,
                "randomSynchronizationRequest?.WaitOne(0) == true");
            StringAssert.Contains(payload, "TrySynchronizeRecordingRandom();");
            StringAssert.Contains(payload, "TryNormalizeRecordingBoundaryPhase();");
            StringAssert.Contains(payload, "\"recording-root\"");
            StringAssert.Contains(payload, "prefix + \".recording-request\"");
            StringAssert.Contains(
                payload,
                "recordingRootRequestObservedFrameCount - 1");
            StringAssert.Contains(
                payload,
                "RecordingPhaseNormalizationCaptureDeltaTime");
            StringAssert.Contains(
                payload,
                "recordingRootFramePhase != SceneFramePhaseTarget");
            StringAssert.Contains(
                payload,
                "Time.captureDeltaTime =\n"
                + "                RecordingPhaseNormalizationCaptureDeltaTime;");
            AssertDoesNotContain(payload, "private static void TryAlignSceneActivation()");
            AssertDoesNotContain(payload, "private static void TryAlignSceneFinish()");
            StringAssert.Contains(
                payload,
                "recordingPhaseNormalizationHeldTimeDoubleBits == 0L");
            StringAssert.Contains(
                payload,
                "observedTimeDoubleBits");
            StringAssert.Contains(
                payload,
                "-remainingNormalFrames,");
            AssertDoesNotContain(
                payload,
                "-(remainingNormalFrames + 1)");
            StringAssert.Contains(
                payload,
                "Time.captureDeltaTime = recordingPhaseNormalizationActive");
            var recordingRootSync = payload.IndexOf(
                "TrySynchronizeRecordingRandom();",
                StringComparison.Ordinal);
            var recordingRootPhaseAudit = payload.IndexOf(
                "TryNormalizeRecordingBoundaryPhase();",
                StringComparison.Ordinal);
            Assert.IsTrue(recordingRootSync >= 0);
            Assert.IsTrue(recordingRootSync < recordingRootPhaseAudit);
            StringAssert.Contains(
                payload,
                "RecordingRandomSynchronizationApplied =>");
            AssertDoesNotContain(payload, "inputSynchronizationStart");
            StringAssert.Contains(
                payload,
                "RandomSynchronizationSnapshotAvailable");
            StringAssert.Contains(
                payload,
                "randomSynchronizationStateS0");
            StringAssert.Contains(
                payload,
                "object boxed = UnityEngine.Random.state;");
        }

        [TestMethod]
        public void ExternalClockCalibratesDoublePhaseWithoutWritingGameState()
        {
            var payload = ReadClockPayloadSource("ClockController.cs");

            StringAssert.Contains(
                payload,
                "MaximumDoublePhaseCalibrationAttempts = 128");
            StringAssert.Contains(payload, "Time.timeAsDouble");
            StringAssert.Contains(payload, "Time.fixedTimeAsDouble");
            StringAssert.Contains(
                payload,
                "doublePhaseFinalResidualBits != 0L");
            StringAssert.Contains(
                payload,
                "Time.captureDeltaTime = correctionFloat;");
            StringAssert.Contains(payload, "DoublePhaseFinalResidualBits");
            StringAssert.Contains(
                payload,
                "DoublePhaseDownwardQuantizationCount");
            StringAssert.Contains(
                payload,
                "DoublePhaseLastCorrectionBits");
            var correction = ReadClockPayloadSource(
                "DoublePhaseCorrection.cs");
            StringAssert.Contains(
                correction,
                "candidateDouble > target");
            StringAssert.Contains(
                correction,
                "SingleBits.ToSingle(candidateBits - 1)");
            AssertDoesNotContain(payload, "Time.time =");
            AssertDoesNotContain(payload, "Time.fixedTime =");
            AssertDoesNotContain(payload, "transform.position =");
            AssertDoesNotContain(payload, "body.velocity =");
            AssertDoesNotContain(payload, "Animator.Play(");
        }

        [TestMethod]
        public void ExactDoublePhaseCorrectionConvergesForObservedLattices()
        {
            var observedResidualBits = new[]
            {
                // Ordinary source run, not the original GG_Workshop fixture.
                BitConverter.DoubleToInt64Bits(203.06939740983887d - 203.05999546125531d),
                unchecked((long)0x3f87891738db0000UL),
                unchecked((long)0x3f882b9eb77b0000UL),
                unchecked((long)0x3f87b308a3db0000UL),
                unchecked((long)0x3dded80000000000UL)
            };
            var fixedDeltaTime = (float)0.02;
            var fixedDeltaTimeDouble = (double)fixedDeltaTime;

            foreach (var bits in observedResidualBits)
            {
                var residual = BitConverter.Int64BitsToDouble(bits);
                var correctionCount = 0;
                while (BitConverter.DoubleToInt64Bits(residual) != 0L
                    && correctionCount < 3)
                {
                    Assert.IsTrue(
                        HollowKnightTAS.ClockPayload.DoublePhaseCorrection
                            .TryCalculate(
                                residual,
                                fixedDeltaTime,
                                out var correction,
                                out _,
                                out var faultCode),
                        $"Correction failed with fault {faultCode} for {bits:x16}.");
                    residual += (double)correction;
                    if (residual >= fixedDeltaTimeDouble)
                    {
                        residual -= fixedDeltaTimeDouble;
                    }
                    correctionCount++;
                }

                Assert.AreEqual(
                    0L,
                    BitConverter.DoubleToInt64Bits(residual),
                    $"Residual {bits:x16} did not converge exactly.");
            }

            var failedResidual = BitConverter.Int64BitsToDouble(
                unchecked((long)0x3dded80000000000UL));
            Assert.IsTrue(
                HollowKnightTAS.ClockPayload.DoublePhaseCorrection.TryCalculate(
                    failedResidual,
                    fixedDeltaTime,
                    out var coarseCorrection,
                    out var coarseAdjusted,
                    out _));
            Assert.IsTrue(coarseAdjusted);
            Assert.AreEqual(
                unchecked((int)0x3ca3d709U),
                BitConverter.SingleToInt32Bits(coarseCorrection));

            var fineResidual = failedResidual + (double)coarseCorrection;
            Assert.IsTrue(
                HollowKnightTAS.ClockPayload.DoublePhaseCorrection.TryCalculate(
                    fineResidual,
                    fixedDeltaTime,
                    out var fineCorrection,
                    out var fineAdjusted,
                    out _));
            Assert.IsFalse(fineAdjusted);
            Assert.AreEqual(
                unchecked((int)0x30f09400U),
                BitConverter.SingleToInt32Bits(fineCorrection));
            Assert.AreEqual(
                0L,
                BitConverter.DoubleToInt64Bits(
                    fineResidual
                    + (double)fineCorrection
                    - fixedDeltaTimeDouble));
        }

        [TestMethod]
        public void CompletedFramePauseRequiresExternalWallClockExclusion()
        {
            var controller = ReadRuntimeSource(
                "Control",
                "RuntimePauseController.cs");
            var boundary = ReadRuntimeSource(
                "Control",
                "RuntimeVirtualClockBoundary.cs");
            var payload = ReadClockPayloadSource("ClockController.cs");
            var bridge = ReadNativeSource(
                "HollowKnightTAS.ClockBridge",
                "clock_bridge.c");

            StringAssert.Contains(
                controller,
                "!RuntimeVirtualClockBoundary.IsAvailable");
            StringAssert.Contains(
                controller,
                "RuntimeVirtualClockBoundary.BeginPause();");
            StringAssert.Contains(
                controller,
                "RuntimeVirtualClockBoundary.EndPause();");
            StringAssert.Contains(
                boundary,
                "native.clock.pause-wall-time-exclusion.experimental.v5");
            StringAssert.Contains(
                payload,
                "HktasClockBridge_BeginMainThreadPause");
            StringAssert.Contains(
                payload,
                "HktasClockBridge_EndMainThreadPause");
            StringAssert.Contains(
                payload,
                "HktasClockBridge_CommitMainThreadResume");
            StringAssert.Contains(
                payload,
                "HktasClockBridge_EnableDeterministicMainThreadClock");
            StringAssert.Contains(
                payload,
                "HktasClockBridge_AdvanceDeterministicFrameClock");
            StringAssert.Contains(
                payload,
                "HktasClockBridge_GetAbi()");
            StringAssert.Contains(
                payload,
                "if (abi != 10u && !bridgeAbiWarningLogged)");
            StringAssert.Contains(
                payload,
                "if (bridgeStatus != 2 && !bridgeStatusWarningLogged)");
            StringAssert.Contains(
                payload,
                "UnityEngine.Debug.LogWarning");
            StringAssert.Contains(payload, "if (result == -1)");
            StringAssert.Contains(payload, "result != 1 && result != 2");
            StringAssert.Contains(
                payload,
                "WaitForLastPresentationAndUpdateTime");
            StringAssert.Contains(
                payload,
                "TimeUpdateResumeBoundaryMarker");
            StringAssert.Contains(
                payload,
                "OnBeforeUnityTimeUpdate");
            StringAssert.Contains(
                payload,
                "UPlayerLoop.SetPlayerLoop(loop);");
            StringAssert.Contains(
                payload,
                "assembly.GetName().Name");
            StringAssert.Contains(payload, "\"HollowKnightTAS\"");
            AssertDoesNotContain(
                payload,
                "\"HollowKnightTAS.Runtime\",");
            StringAssert.Contains(
                bridge,
                "install_query_performance_counter_hook");
            StringAssert.Contains(
                bridge,
                "current_thread = GetCurrentThreadId();");
            StringAssert.Contains(
                bridge,
                "g_virtual_clock_main_thread_id != 0u");
            StringAssert.Contains(
                bridge,
                "current_thread == g_virtual_clock_main_thread_id");
            StringAssert.Contains(
                bridge,
                "g_virtual_clock_paused_ticks +=");
            StringAssert.Contains(
                bridge,
                "g_virtual_clock_resume_pending");
            StringAssert.Contains(
                bridge,
                "HktasClockBridge_CommitMainThreadResume");
            StringAssert.Contains(
                bridge,
                "TimeUpdate.WaitForLastPresentationAndUpdateTime");
            StringAssert.Contains(
                bridge,
                "g_virtual_clock_resume_request_count");
            StringAssert.Contains(
                bridge,
                "#define HKTAS_CLOCK_BRIDGE_ABI 10u");
            StringAssert.Contains(bridge, "configure_startup_latch");
            StringAssert.Contains(
                bridge,
                "HollowKnightTAS.T24.ClockPayloadReady.");
            StringAssert.Contains(
                bridge,
                "g_startup_handoff_adopt_count");
            StringAssert.Contains(
                bridge,
                "g_deterministic_clock_anchor.QuadPart +=");
            StringAssert.Contains(
                bridge,
                "g_deterministic_clock_frame_advance_count");
            AssertDoesNotContain(
                bridge,
                "HKTAS_CLOCK_RESUME_DEBOUNCE_MILLISECONDS");
            AssertDoesNotContain(
                bridge,
                "g_virtual_clock_resume_not_before");
            AssertDoesNotContain(controller, "Time.unscaledDeltaTime =");
            AssertDoesNotContain(payload, "Time.unscaledDeltaTime =");
        }

        [TestMethod]
        public void StartupClockStaysContinuousAndRootRealtimeConvergesExactly()
        {
            var bridge = ReadNativeSource(
                "HollowKnightTAS.ClockBridge",
                "clock_bridge.c");
            var injector = ReadClockInjectorSource("Program.cs");
            var payload = ReadClockPayloadSource("ClockController.cs");
            var build = ReadScript("Build-T24ClockPrototype.ps1");

            StringAssert.Contains(
                bridge,
                "g_deterministic_clock_anchor = now;");
            StringAssert.Contains(
                bridge,
                "g_deterministic_clock_enabled = TRUE;");
            AssertDoesNotContain(bridge, "HKTAS_CLOCK_STARTUP_ANCHOR_TICKS");
            AssertDoesNotContain(injector, "startup-anchor-ticks");
            AssertDoesNotContain(build, "startupDeterministicAnchorTicks");
            StringAssert.Contains(
                payload,
                "root-game-minus-rounded-startup-offset-qpc-grid-v3");
            StringAssert.Contains(
                payload,
                "MaximumRealtimeEpochNormalizationAttempts = 32");
            StringAssert.Contains(
                payload,
                "unquantizedTarget * frequency");
            StringAssert.Contains(
                payload,
                "targetClockTicks / (double)frequency");
            StringAssert.Contains(
                payload,
                "targetClockTicks - realtimeClockTicks");
            StringAssert.Contains(
                payload,
                "private static bool randomSynchronizationRequested;");
            StringAssert.Contains(
                payload,
                "randomSynchronizationRequested = true;");
            StringAssert.Contains(
                payload,
                "public static bool RandomSynchronizationRequested =>");
            StringAssert.Contains(
                payload,
                "|| !randomSynchronizationRequested)");
            AssertDoesNotContain(payload, "var explicitlyRequested =");
            StringAssert.Contains(
                payload,
                "RealtimeEpochNormalizationAfterBits");
            StringAssert.Contains(
                payload,
                "realtimeEpochNormalizationAfterBits\n"
                + "                    == realtimeEpochNormalizationTargetBits");
            StringAssert.Contains(
                payload,
                "deltaTicks = target > realtimeBefore ? 1L : -1L;");
        }

        [TestMethod]
        public void ClockBundleContractHashesEveryLoadedRuntimeFile()
        {
            var build = ReadScript("Build-T24ClockPrototype.ps1");

            StringAssert.Contains(build, "schemaVersion = 2");
            StringAssert.Contains(build, "injectorManagedSha256");
            StringAssert.Contains(build, "injectorDepsSha256");
            StringAssert.Contains(build, "injectorRuntimeConfigSha256");
            StringAssert.Contains(build, "runtimeFileSetSha256");
            StringAssert.Contains(
                build,
                "HollowKnightTAS.ClockInjector.dll");
        }

        [TestMethod]
        public void StartupClockLauncherIsOrderedHashBoundAndFailClosed()
        {
            var injector = ReadClockInjectorSource("Program.cs");

            StringAssert.Contains(injector, "CreateSuspended | CreateUnicodeEnvironment");
            StringAssert.Contains(injector, "QueueUserAPC(");
            Assert.IsTrue(
                injector.IndexOf("new[] { unityPlayerPath, bridgePath }", StringComparison.Ordinal)
                < injector.IndexOf("ResumeThread(created.Thread)", StringComparison.Ordinal));
            StringAssert.Contains(
                injector,
                "create-suspended-early-apc-unity-then-bridge-v1");
            StringAssert.Contains(injector, "SteamAppId");
            StringAssert.Contains(injector, "TerminateProcess(created.Process");
        }

        private static void AssertNoHeroGameplayWriter(string source)
        {
            AssertDoesNotContain(source, ".RegainControl(");
            AssertDoesNotContain(source, ".RelinquishControl(");
            AssertDoesNotContain(source, "body.position =");
            AssertDoesNotContain(source, "transform.position =");
            AssertDoesNotContain(source, "body.velocity =");
            AssertDoesNotContain(source, "Random.InitState(");
        }

        private static void AssertDoesNotContain(
            string source,
            string forbidden)
        {
            Assert.IsFalse(
                source.Contains(forbidden, StringComparison.Ordinal),
                "Unexpected forbidden source fragment: " + forbidden);
        }

        private static string ReadRuntimeSource(
            string directory,
            string fileName)
        {
            var root = FindRepositoryRoot();
            var path = Path.Combine(
                root,
                "src",
                "HollowKnightTAS.Runtime",
                directory,
                fileName);
            Assert.IsTrue(File.Exists(path), "Runtime source not found: " + path);
            return File.ReadAllText(path);
        }

        private static string ReadCompanionSource(
            string directory,
            string fileName)
        {
            var root = FindRepositoryRoot();
            var path = Path.Combine(
                root,
                "src",
                "HollowKnightTAS.Companion",
                directory,
                fileName);
            Assert.IsTrue(
                File.Exists(path),
                "Companion source not found: " + path);
            return File.ReadAllText(path);
        }

        private static string ReadCoreSource(
            string directory,
            string fileName)
        {
            var root = FindRepositoryRoot();
            var path = Path.Combine(
                root,
                "src",
                "HollowKnightTAS.Core",
                directory,
                fileName);
            Assert.IsTrue(File.Exists(path), "Core source not found: " + path);
            return File.ReadAllText(path);
        }

        private static string ReadClockPayloadSource(string fileName)
        {
            var root = FindRepositoryRoot();
            var path = Path.Combine(
                root,
                "src",
                "HollowKnightTAS.ClockPayload",
                fileName);
            Assert.IsTrue(
                File.Exists(path),
                "Clock payload source not found: " + path);
            return File.ReadAllText(path);
        }

        private static string ReadClockInjectorSource(string fileName)
        {
            var root = FindRepositoryRoot();
            var path = Path.Combine(
                root,
                "src",
                "HollowKnightTAS.ClockInjector",
                fileName);
            Assert.IsTrue(
                File.Exists(path),
                "Clock injector source not found: " + path);
            return File.ReadAllText(path);
        }

        private static string ReadNativeSource(
            string directory,
            string fileName)
        {
            var root = FindRepositoryRoot();
            var path = Path.Combine(
                root,
                "native",
                directory,
                fileName);
            Assert.IsTrue(
                File.Exists(path),
                "Native source not found: " + path);
            return File.ReadAllText(path);
        }

        private static string ReadScript(string fileName)
        {
            var root = FindRepositoryRoot();
            var path = Path.Combine(root, "scripts", fileName);
            Assert.IsTrue(File.Exists(path), "Script not found: " + path);
            return File.ReadAllText(path);
        }

        private static string FindRepositoryRoot()
        {
            var current = new DirectoryInfo(AppContext.BaseDirectory);
            while (current != null)
            {
                if (File.Exists(Path.Combine(current.FullName, "HollowKnightTAS.sln")))
                {
                    return current.FullName;
                }

                current = current.Parent;
            }

            Assert.Fail(
                "Could not locate HollowKnightTAS.sln from "
                + AppContext.BaseDirectory);
            return string.Empty;
        }

        private static string ExtractMethod(
            string source,
            string startMarker,
            string endMarker)
        {
            var start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, "Missing method marker: " + startMarker);
            var end = source.IndexOf(endMarker, start, StringComparison.Ordinal);
            Assert.IsTrue(end > start, "Missing method end marker: " + endMarker);
            return source.Substring(start, end - start);
        }
    }
}
