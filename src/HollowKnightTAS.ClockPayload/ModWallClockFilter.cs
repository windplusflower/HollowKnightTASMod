using System;
using System.IO;

namespace HollowKnightTAS.ClockPayload
{
    /// <summary>
    /// Identifies BCL wall-clock property getters targeted for deterministic Mod substitution.
    /// </summary>
    public enum WallClockMemberKind
    {
        None = 0,
        DateTimeNow = 1,
        DateTimeUtcNow = 2,
        DateTimeOffsetNow = 3,
        DateTimeOffsetUtcNow = 4,
        DateTimeToday = 5
    }

    /// <summary>
    /// Pure filtering rules for identifying third-party Mod assemblies and wall-clock call sites.
    /// </summary>
    public static class ModWallClockFilter
    {
        private static readonly string[] ExcludedExactOrDotPrefixAssemblyNames =
        {
            "mscorlib",
            "netstandard",
            "System",
            "Microsoft",
            "Mono",
            "UnityEngine",
            "UnityEditor",
            "Unity",
            "PlayMaker",
            "Modding",
            "0Harmony",
            "Newtonsoft",
            "HollowKnightTAS",
            "HutongGames"
        };

        private static readonly string[] ExcludedRawPrefixAssemblyNames =
        {
            "MMHOOK_",
            "Assembly-CSharp"
        };

        /// <summary>
        /// Returns true when <paramref name="assemblyName"/> belongs to the BCL, engine,
        /// Modding API, or HollowKnightTAS runtime rather than a third-party Mod.
        /// </summary>
        public static bool IsExcludedAssemblyName(string? assemblyName)
        {
            if (string.IsNullOrWhiteSpace(assemblyName)) return true;
            var trimmed = assemblyName!.Trim();
            foreach (var name in ExcludedExactOrDotPrefixAssemblyNames)
            {
                if (string.Equals(trimmed, name, StringComparison.OrdinalIgnoreCase)
                    || trimmed.StartsWith(name + ".", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            foreach (var prefix in ExcludedRawPrefixAssemblyNames)
            {
                if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Returns true when <paramref name="candidatePath"/> resides inside
        /// <paramref name="directoryPath"/> (case-insensitive full-path check).
        /// </summary>
        public static bool IsUnderDirectory(string? candidatePath, string? directoryPath)
        {
            if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(directoryPath))
                return false;
            try
            {
                var fullCandidate = Path.GetFullPath(candidatePath!.Trim());
                var fullDir = Path.GetFullPath(directoryPath!.Trim())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                return fullCandidate.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns true only for third-party Mod assemblies located under <paramref name="modsRootDirectory"/>
        /// and outside <c>Mods\HollowKnightTAS\</c>, excluding BCL/engine/framework assemblies.
        /// </summary>
        public static bool IsThirdPartyModAssembly(
            string? assemblyName,
            string? assemblyLocation,
            string? modsRootDirectory)
        {
            if (IsExcludedAssemblyName(assemblyName)) return false;
            if (string.IsNullOrWhiteSpace(assemblyLocation) || string.IsNullOrWhiteSpace(modsRootDirectory))
                return false;
            if (!IsUnderDirectory(assemblyLocation, modsRootDirectory))
                return false;

            var hktasDir = Path.Combine(modsRootDirectory!, "HollowKnightTAS");
            if (IsUnderDirectory(assemblyLocation, hktasDir))
                return false;

            return true;
        }

        /// <summary>
        /// Matches supported BCL wall-clock getters (<c>DateTime.Now</c>, <c>DateTime.UtcNow</c>,
        /// <c>DateTimeOffset.Now</c>, <c>DateTimeOffset.UtcNow</c>).
        /// </summary>
        public static WallClockMemberKind MatchWallClockMember(string? declaringTypeFullName, string? methodName)
        {
            if (string.IsNullOrEmpty(declaringTypeFullName) || string.IsNullOrEmpty(methodName))
                return WallClockMemberKind.None;

            if (string.Equals(declaringTypeFullName, "System.DateTime", StringComparison.Ordinal))
            {
                if (string.Equals(methodName, "get_Now", StringComparison.Ordinal))
                    return WallClockMemberKind.DateTimeNow;
                if (string.Equals(methodName, "get_UtcNow", StringComparison.Ordinal))
                    return WallClockMemberKind.DateTimeUtcNow;
                if (string.Equals(methodName, "get_Today", StringComparison.Ordinal))
                    return WallClockMemberKind.DateTimeToday;
                return WallClockMemberKind.None;
            }

            if (string.Equals(declaringTypeFullName, "System.DateTimeOffset", StringComparison.Ordinal))
            {
                if (string.Equals(methodName, "get_Now", StringComparison.Ordinal))
                    return WallClockMemberKind.DateTimeOffsetNow;
                if (string.Equals(methodName, "get_UtcNow", StringComparison.Ordinal))
                    return WallClockMemberKind.DateTimeOffsetUtcNow;
            }

            return WallClockMemberKind.None;
        }
    }
}
