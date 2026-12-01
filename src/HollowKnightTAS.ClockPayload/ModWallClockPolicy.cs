using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using HollowKnightTAS.Core.Movie;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace HollowKnightTAS.ClockPayload
{
    /// <summary>
    /// Universal third-party Mod wall-clock substitution policy.
    /// Scans assemblies loaded from the game's Mods\ directory (excluding HollowKnightTAS and
    /// BCL/engine/framework assemblies) with Mono.Cecil and IL-hooks methods that directly read
    /// DateTime.Now, DateTime.UtcNow, DateTimeOffset.Now, or DateTimeOffset.UtcNow so that
    /// Mod reads on the engine thread follow deterministic 1970-01-01 + engine realtime while
    /// leaving global BCL clocks and non-engine threads untouched.
    /// </summary>
    internal sealed class ModWallClockPolicy : IDisposable
    {
        private readonly object sync = new object();
        private readonly List<ILHook> hooks = new List<ILHook>();
        private readonly HashSet<string> processedAssemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> hookedSummaries = new List<string>();
        private readonly uint engineThread;
        private readonly string? modsRootDirectory;
        private volatile bool supported;
        private int hookedMethodCount;
        private int hookedCallSiteCount;
        private int wallClockReads;
        private int nonEngineThreadWarned;
        private bool disposed;

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        internal ModWallClockPolicy()
        {
            engineThread = GetCurrentThreadId();
            if (engineThread == 0 || engineThread != ClockController.StartupHookThreadId)
            {
                UnityEngine.Debug.LogWarning("[HKTAS] ModWallClockPolicy skipped: constructed off the registered engine thread.");
                return;
            }

            modsRootDirectory = ResolveModsRootDirectory();
            if (string.IsNullOrWhiteSpace(modsRootDirectory))
            {
                UnityEngine.Debug.LogWarning("[HKTAS] ModWallClockPolicy skipped: could not resolve game Mods directory.");
                return;
            }

            supported = true;
            UnityEngine.Debug.Log("[HKTAS] ModWallClockPolicy enabled for third-party Mods under: " + modsRootDirectory);
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                TryScanAssembly(assembly);
        }

        private static string? ResolveModsRootDirectory()
        {
            try
            {
                var dataPath = Application.dataPath;
                if (!string.IsNullOrWhiteSpace(dataPath))
                {
                    var candidate = Path.GetFullPath(Path.Combine(dataPath, "Managed", "Mods"));
                    if (Directory.Exists(candidate))
                        return candidate;
                }
            }
            catch
            {
                // Fall back to assembly location probing if Unity Application.dataPath is unavailable.
            }

            try
            {
                var payloadLocation = typeof(ModWallClockPolicy).Assembly.Location;
                var dir = string.IsNullOrWhiteSpace(payloadLocation) ? null : Path.GetDirectoryName(payloadLocation);
                while (!string.IsNullOrWhiteSpace(dir))
                {
                    if (string.Equals(Path.GetFileName(dir), "Mods", StringComparison.OrdinalIgnoreCase))
                        return Path.GetFullPath(dir);
                    dir = Path.GetDirectoryName(dir);
                }
            }
            catch
            {
                // Ignore path resolution failures.
            }

            return null;
        }

        private void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            TryScanAssembly(args.LoadedAssembly);
        }

        private void TryScanAssembly(Assembly? assembly)
        {
            if (!supported || assembly == null) return;
            try
            {
                ScanAssembly(assembly);
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogWarning("[HKTAS] ModWallClockPolicy skipped assembly due to error: "
                    + error.GetType().Name + ": " + error.Message);
            }
        }

        private void ScanAssembly(Assembly assembly)
        {
            if (assembly.IsDynamic) return;

            string? name;
            string? location;
            string fullName;
            try
            {
                name = assembly.GetName().Name;
                location = assembly.Location;
                fullName = assembly.FullName ?? name ?? string.Empty;
            }
            catch
            {
                return;
            }

            if (!ModWallClockFilter.IsThirdPartyModAssembly(name, location, modsRootDirectory))
                return;

            var key = fullName + "|" + location;
            lock (sync)
            {
                if (disposed || !processedAssemblies.Add(key))
                    return;
            }

            if (string.IsNullOrWhiteSpace(location) || !File.Exists(location))
            {
                UnityEngine.Debug.LogWarning("[HKTAS] ModWallClockPolicy skipped '" + name + "': file path unavailable.");
                return;
            }

            var candidateTokens = FindWallClockMethods(location!);
            if (candidateTokens.Count == 0) return;

            var hookedMethods = new List<string>();
            var callSitesInAssembly = 0;

            foreach (var candidate in candidateTokens)
            {
                try
                {
                    var targetMethod = ResolveRuntimeMethod(assembly, candidate.ModuleName, candidate.MetadataToken, candidate.DisplayName);
                    if (targetMethod == null)
                    {
                        UnityEngine.Debug.LogWarning("[HKTAS] ModWallClockPolicy could not resolve method '" + candidate.DisplayName + "' in '" + name + "'.");
                        continue;
                    }

                    var matchedCalls = 0;
                    var hook = new ILHook(targetMethod, il => matchedCalls = ReplaceWallClockCalls(il));
                    if (matchedCalls == 0)
                    {
                        hook.Dispose();
                        continue;
                    }

                    lock (sync)
                    {
                        if (disposed)
                        {
                            hook.Dispose();
                            return;
                        }
                        hooks.Add(hook);
                        hookedMethodCount++;
                        hookedCallSiteCount += matchedCalls;
                    }

                    callSitesInAssembly += matchedCalls;
                    hookedMethods.Add(candidate.DisplayName + " x" + matchedCalls);
                }
                catch (Exception error)
                {
                    UnityEngine.Debug.LogWarning("[HKTAS] ModWallClockPolicy failed to hook '"
                        + candidate.DisplayName + "' in '" + name + "': "
                        + error.GetType().Name + ": " + error.Message);
                }
            }

            if (hookedMethods.Count > 0)
            {
                var summary = name + " (" + hookedMethods.Count + " method(s), "
                    + callSitesInAssembly + " site(s): " + string.Join(", ", hookedMethods) + ")";
                lock (sync)
                {
                    hookedSummaries.Add(summary);
                }
                UnityEngine.Debug.Log("[HKTAS] ModWallClockPolicy hooked " + summary);
            }
        }

        private readonly struct WallClockMethodCandidate
        {
            internal WallClockMethodCandidate(string moduleName, int metadataToken, string displayName)
            {
                ModuleName = moduleName;
                MetadataToken = metadataToken;
                DisplayName = displayName;
            }

            internal string ModuleName { get; }
            internal int MetadataToken { get; }
            internal string DisplayName { get; }
        }

        private static List<WallClockMethodCandidate> FindWallClockMethods(string assemblyLocation)
        {
            var results = new List<WallClockMethodCandidate>();
            using var cecilAssembly = AssemblyDefinition.ReadAssembly(
                assemblyLocation,
                new ReaderParameters { ReadSymbols = false });

            foreach (var module in cecilAssembly.Modules)
            {
                foreach (var type in EnumerateTypes(module.Types))
                {
                    foreach (var method in type.Methods)
                    {
                        if (!method.HasBody || method.IsAbstract) continue;
                        if (!ReferencesWallClock(method)) continue;
                        results.Add(new WallClockMethodCandidate(
                            module.Name,
                            method.MetadataToken.ToInt32(),
                            type.FullName + "::" + method.Name));
                    }
                }
            }
            return results;
        }

        private static IEnumerable<TypeDefinition> EnumerateTypes(IEnumerable<TypeDefinition> types)
        {
            foreach (var type in types)
            {
                yield return type;
                if (!type.HasNestedTypes) continue;
                foreach (var nested in EnumerateTypes(type.NestedTypes))
                    yield return nested;
            }
        }

        private static bool ReferencesWallClock(MethodDefinition method)
        {
            foreach (var instruction in method.Body.Instructions)
            {
                if (TryGetWallClockKind(instruction) != WallClockMemberKind.None)
                    return true;
            }
            return false;
        }

        private static WallClockMemberKind TryGetWallClockKind(Instruction? instruction)
        {
            if (instruction == null) return WallClockMemberKind.None;
            if (instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt)
                return WallClockMemberKind.None;
            if (instruction.Operand is not MethodReference methodRef)
                return WallClockMemberKind.None;
            return ModWallClockFilter.MatchWallClockMember(methodRef.DeclaringType?.FullName, methodRef.Name);
        }

        private static MethodBase? ResolveRuntimeMethod(
            Assembly assembly,
            string moduleName,
            int metadataToken,
            string displayName)
        {
            var runtimeModule = assembly.GetModules(getResourceModules: false)
                .FirstOrDefault(m => string.Equals(m.Name, moduleName, StringComparison.OrdinalIgnoreCase))
                ?? assembly.ManifestModule;

            try
            {
                return runtimeModule.ResolveMethod(metadataToken);
            }
            catch
            {
                // Retry with declared member token lookup / generic type context if the token belongs to a generic type/method.
                var sep = displayName.IndexOf("::", StringComparison.Ordinal);
                if (sep <= 0) return null;
                var typeName = displayName.Substring(0, sep).Replace('/', '+');
                var runtimeType = assembly.GetType(typeName, throwOnError: false);
                if (runtimeType == null)
                {
                    try
                    {
                        runtimeType = runtimeModule.GetTypes()
                            .FirstOrDefault(t => string.Equals(t.FullName, typeName, StringComparison.Ordinal));
                    }
                    catch (ReflectionTypeLoadException ex)
                    {
                        runtimeType = ex.Types
                            .FirstOrDefault(t => t != null && string.Equals(t.FullName, typeName, StringComparison.Ordinal));
                    }
                    catch
                    {
                        runtimeType = null;
                    }
                }

                if (runtimeType != null)
                {
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                    foreach (var method in runtimeType.GetMethods(flags))
                    {
                        if (method.MetadataToken == metadataToken)
                            return method;
                    }
                    foreach (var ctor in runtimeType.GetConstructors(flags))
                    {
                        if (ctor.MetadataToken == metadataToken)
                            return ctor;
                    }
                }

                var typeArgs = runtimeType != null && runtimeType.IsGenericTypeDefinition
                    ? runtimeType.GetGenericArguments()
                    : Type.EmptyTypes;
                try
                {
                    return runtimeModule.ResolveMethod(metadataToken, typeArgs, Type.EmptyTypes);
                }
                catch
                {
                    return null;
                }
            }
        }

        private int ReplaceWallClockCalls(ILContext il)
        {
            var cursor = new ILCursor(il);
            var calls = 0;
            while (cursor.TryGotoNext(MoveType.Before, instruction => TryGetWallClockKind(instruction) != WallClockMemberKind.None))
            {
                var kind = TryGetWallClockKind(cursor.Next);
                // Preserve the original instruction slot as Nop so branch/exception targets remain valid.
                cursor.Next.OpCode = OpCodes.Nop;
                cursor.Next.Operand = null;
                cursor.Index++;

                switch (kind)
                {
                    case WallClockMemberKind.DateTimeNow:
                        cursor.EmitDelegate<Func<DateTime>>(ReadLocalNow);
                        break;
                    case WallClockMemberKind.DateTimeUtcNow:
                        cursor.EmitDelegate<Func<DateTime>>(ReadUtcNow);
                        break;
                    case WallClockMemberKind.DateTimeOffsetNow:
                        cursor.EmitDelegate<Func<DateTimeOffset>>(ReadLocalOffsetNow);
                        break;
                    case WallClockMemberKind.DateTimeOffsetUtcNow:
                        cursor.EmitDelegate<Func<DateTimeOffset>>(ReadUtcOffsetNow);
                        break;
                    case WallClockMemberKind.DateTimeToday:
                        cursor.EmitDelegate<Func<DateTime>>(ReadLocalToday);
                        break;
                }
                calls++;
            }
            return calls;
        }

        private bool OnEngineThread()
        {
            if (GetCurrentThreadId() == engineThread) return true;
            if (Interlocked.Exchange(ref nonEngineThreadWarned, 1) == 0)
                UnityEngine.Debug.LogWarning("[HKTAS] Mod wall-clock read occurred off the engine thread; falling back to real wall clock.");
            return false;
        }

        private DateTime ReadLocalNow()
        {
            if (!OnEngineThread()) return DateTime.Now;
            Interlocked.Increment(ref wallClockReads);
            return ModWallClock.LocalNow(Time.realtimeSinceStartupAsDouble);
        }

        private DateTime ReadUtcNow()
        {
            if (!OnEngineThread()) return DateTime.UtcNow;
            Interlocked.Increment(ref wallClockReads);
            return ModWallClock.UtcNow(Time.realtimeSinceStartupAsDouble);
        }

        private DateTimeOffset ReadLocalOffsetNow()
        {
            if (!OnEngineThread()) return DateTimeOffset.Now;
            Interlocked.Increment(ref wallClockReads);
            return ModWallClock.LocalOffsetNow(Time.realtimeSinceStartupAsDouble);
        }

        private DateTimeOffset ReadUtcOffsetNow()
        {
            if (!OnEngineThread()) return DateTimeOffset.UtcNow;
            Interlocked.Increment(ref wallClockReads);
            return ModWallClock.UtcOffsetNow(Time.realtimeSinceStartupAsDouble);
        }

        private DateTime ReadLocalToday()
        {
            if (!OnEngineThread()) return DateTime.Today;
            Interlocked.Increment(ref wallClockReads);
            return ModWallClock.LocalNow(Time.realtimeSinceStartupAsDouble).Date;
        }

        internal void Verify()
        {
            if (!supported)
            {
                UnityEngine.Debug.LogWarning("[HKTAS] ModWallClockPolicy inactive (unsupported startup state).");
                return;
            }

            // Re-scan loaded assemblies once ModLoader has finished loading Mods so anything loaded
            // prior to ModLog initialization is also audited and logged clearly.
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                TryScanAssembly(assembly);

            string details;
            int methods;
            int sites;
            int reads;
            lock (sync)
            {
                methods = hookedMethodCount;
                sites = hookedCallSiteCount;
                reads = Volatile.Read(ref wallClockReads);
                details = hookedSummaries.Count > 0 ? string.Join(" | ", hookedSummaries) : "none";
            }

            var message = "[HKTAS] ModWallClockPolicy verified (" + ModWallClock.PolicyId
                + "): methods=" + methods + ", callSites=" + sites + ", reads=" + reads
                + ", targets=[" + details + "].";
            UnityEngine.Debug.Log(message);
            try
            {
                Modding.Logger.Log(message);
            }
            catch
            {
                // Ignore if Modding.Logger is unavailable in minimal test harnesses.
            }
        }

        public void Dispose()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                for (var index = hooks.Count - 1; index >= 0; index--)
                    hooks[index].Dispose();
                hooks.Clear();
            }
        }
    }
}
