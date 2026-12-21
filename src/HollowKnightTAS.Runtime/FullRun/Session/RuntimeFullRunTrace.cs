using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using HollowKnightTAS.Runtime.Observation;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace HollowKnightTAS.Runtime.FullRun
{
    /// <summary>
    /// In-process batch combat trajectory recorder that runs during FullRun replay/recording
    /// and automatically requests a pause when a stop condition or target frame is reached.
    /// </summary>
    internal sealed class RuntimeFullRunTrace
    {
        private const int MaxInlineTraceCharacters = 700000;
        private readonly object sync = new object();
        private readonly List<Dictionary<string, object?>> samples = new List<Dictionary<string, object?>>();

        private bool active;
        private long startFrame;
        private long endFrame;
        private long lastNativeFrame;
        private long targetFrame;
        private int sampleInterval = 2;
        private bool stopOnDamage = true;
        private bool stopOnSceneChange = true;
        private bool stopOnBossDeath;
        private bool includeEnemies = true;
        private bool includeHazards = true;
        private int? baselineHealth;
        private string baselineScene = string.Empty;
        private bool hadAliveEnemy;
        private string stopReason = string.Empty;
        private bool hasTrace;

        internal bool Active
        {
            get { lock (sync) return active; }
        }

        internal void Start(
            long startMovieFrame,
            long currentNativeFrame,
            int frames,
            int interval,
            bool stopDamage,
            bool stopSceneChange,
            bool stopBossDeath,
            bool captureEnemies = true,
            bool captureHazards = true)
        {
            lock (sync)
            {
                samples.Clear();
                active = true;
                hasTrace = true;
                startFrame = startMovieFrame;
                endFrame = startMovieFrame;
                lastNativeFrame = currentNativeFrame;
                targetFrame = startMovieFrame + frames;
                sampleInterval = interval;
                stopOnDamage = stopDamage;
                stopOnSceneChange = stopSceneChange;
                stopOnBossDeath = stopBossDeath;
                includeEnemies = captureEnemies;
                includeHazards = captureHazards;
                baselineHealth = RuntimeCombatObserver.ReadTotalHealth();
                baselineScene = USceneManager.GetActiveScene().name;
                hadAliveEnemy = stopBossDeath && RuntimeCombatObserver.HasAliveEnemy();
                stopReason = string.Empty;
                samples.Add(RuntimeCombatObserver.CaptureData(currentNativeFrame, startMovieFrame, includeEnemies, includeHazards));
            }
        }

        internal bool OnMovieFrameCompleted(long completedNativeFrame, long currentMovieFrame)
        {
            lock (sync)
            {
                if (!active)
                    return false;

                endFrame = currentMovieFrame;
                lastNativeFrame = completedNativeFrame;

                string? reason = null;
                if (stopOnDamage)
                {
                    var currentHealth = RuntimeCombatObserver.ReadTotalHealth();
                    if (baselineHealth.HasValue && currentHealth.HasValue && currentHealth.Value < baselineHealth.Value)
                        reason = "damage";
                }

                if (reason == null && stopOnSceneChange)
                {
                    var currentScene = USceneManager.GetActiveScene().name;
                    if (!string.Equals(currentScene, baselineScene, StringComparison.Ordinal))
                        reason = "sceneChange";
                }

                if (reason == null && stopOnBossDeath && hadAliveEnemy && !RuntimeCombatObserver.HasAliveEnemy())
                    reason = "bossDeath";

                if (reason == null && currentMovieFrame >= targetFrame)
                    reason = "targetReached";

                bool shouldSample = reason != null || (currentMovieFrame - startFrame) % sampleInterval == 0;
                if (shouldSample)
                    samples.Add(RuntimeCombatObserver.CaptureData(completedNativeFrame, currentMovieFrame, includeEnemies, includeHazards));

                if (reason != null)
                {
                    stopReason = reason;
                    active = false;
                    return true;
                }

                return false;
            }
        }

        internal void Finish(long completedNativeFrame, long currentMovieFrame, string reason)
        {
            lock (sync)
            {
                if (!active)
                    return;

                endFrame = currentMovieFrame;
                lastNativeFrame = completedNativeFrame;
                if (samples.Count == 0 || !Equals(samples[samples.Count - 1]["movieFrame"], currentMovieFrame))
                    samples.Add(RuntimeCombatObserver.CaptureData(completedNativeFrame, currentMovieFrame, includeEnemies, includeHazards));
                stopReason = reason;
                active = false;
            }
        }

        internal void Cancel()
        {
            lock (sync)
            {
                if (!active)
                    return;
                stopReason = "cancelled";
                active = false;
            }
        }

        internal Dictionary<string, string> BuildResponse(string? sessionDirectory)
        {
            lock (sync)
            {
                if (!hasTrace)
                    throw new InvalidOperationException("No trace has been recorded.");
                if (active)
                    throw new InvalidOperationException("Trace is still running.");

                var json = ObservationData.Json(samples);
                string traceJson = json;
                string tracePath = string.Empty;
                if (json.Length > MaxInlineTraceCharacters)
                {
                    if (string.IsNullOrWhiteSpace(sessionDirectory))
                        throw new InvalidOperationException("Trace payload exceeds inline IPC limit and no session directory is available.");
                    var folder = Path.Combine(sessionDirectory!, "full-run");
                    Directory.CreateDirectory(folder);
                    tracePath = Path.Combine(folder, "trace-" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + ".json");
                    File.WriteAllText(tracePath, json, new UTF8Encoding(false));
                    traceJson = string.Empty;
                }

                return new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["startFrame"] = startFrame.ToString(CultureInfo.InvariantCulture),
                    ["endFrame"] = endFrame.ToString(CultureInfo.InvariantCulture),
                    ["nativeFrame"] = lastNativeFrame.ToString(CultureInfo.InvariantCulture),
                    ["stopReason"] = stopReason,
                    ["sampleCount"] = samples.Count.ToString(CultureInfo.InvariantCulture),
                    ["traceJson"] = traceJson,
                    ["tracePath"] = tracePath
                };
            }
        }
    }
}
