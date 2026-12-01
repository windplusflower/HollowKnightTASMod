using System;
using System.IO;
using HollowKnightTAS.ClockPayload;
using HollowKnightTAS.Core.Movie;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Core.Tests.Movie
{
    [TestClass]
    public sealed class ModWallClockTests
    {
        [TestMethod]
        public void RealtimeUsesFixed1970EpochAndPreservesTimerIntervals()
        {
            var localOrigin = ModWallClock.LocalNow(0);
            Assert.AreEqual(ModWallClock.Origin, localOrigin);
            Assert.AreEqual(ModWallClock.UtcOrigin, localOrigin.ToUniversalTime());
            Assert.AreEqual(DateTimeKind.Local, localOrigin.Kind);
            Assert.AreEqual(1000d, (ModWallClock.LocalNow(11.25) - ModWallClock.LocalNow(10.25)).TotalMilliseconds);
            Assert.AreEqual(1L, (ModWallClock.LocalNow(0.0000001) - localOrigin).Ticks);

            var utcOrigin = ModWallClock.UtcNow(0);
            Assert.AreEqual(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc), utcOrigin);
            Assert.AreEqual(DateTimeKind.Utc, utcOrigin.Kind);
            Assert.AreEqual(1000d, (ModWallClock.UtcNow(11.25) - ModWallClock.UtcNow(10.25)).TotalMilliseconds);
            Assert.AreEqual(1L, (ModWallClock.UtcNow(0.0000001) - utcOrigin).Ticks);

            var localOffsetOrigin = ModWallClock.LocalOffsetNow(0);
            Assert.AreEqual(localOrigin, localOffsetOrigin.DateTime);
            Assert.AreEqual(TimeZoneInfo.Local.GetUtcOffset(utcOrigin), localOffsetOrigin.Offset);
            Assert.AreEqual(0L, localOffsetOrigin.ToUnixTimeSeconds());
            Assert.AreEqual(
                ModWallClock.UtcOffsetNow(123.5).ToUnixTimeSeconds(),
                ModWallClock.LocalOffsetNow(123.5).ToUnixTimeSeconds());
            Assert.AreEqual(1000d, (ModWallClock.LocalOffsetNow(11.25) - ModWallClock.LocalOffsetNow(10.25)).TotalMilliseconds);
            Assert.AreEqual(1L, (ModWallClock.LocalOffsetNow(0.0000001) - localOffsetOrigin).Ticks);

            var utcOffsetOrigin = ModWallClock.UtcOffsetNow(0);
            Assert.AreEqual(new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero), utcOffsetOrigin);
            Assert.AreEqual(TimeSpan.Zero, utcOffsetOrigin.Offset);
            Assert.AreEqual(1000d, (ModWallClock.UtcOffsetNow(11.25) - ModWallClock.UtcOffsetNow(10.25)).TotalMilliseconds);
            Assert.AreEqual(1L, (ModWallClock.UtcOffsetNow(0.0000001) - utcOffsetOrigin).Ticks);
        }

        [TestMethod]
        public void InvalidOrUnrepresentableTimeRejects()
        {
            foreach (var value in new[] { -1d, double.NaN, double.PositiveInfinity, double.MaxValue })
            {
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ModWallClock.LocalNow(value));
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ModWallClock.UtcNow(value));
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ModWallClock.LocalOffsetNow(value));
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ModWallClock.UtcOffsetNow(value));
            }
        }

        [TestMethod]
        public void ThirdPartyModFilterAllowsExternalModsAndExcludesBclAndHktas()
        {
            var root = Path.Combine(Path.GetTempPath(), "HKTest", "hollow_knight_Data", "Managed", "Mods");
            var managed = Path.GetDirectoryName(root)!;

            Assert.IsTrue(ModWallClockFilter.IsThirdPartyModAssembly(
                "ImmortalLight", Path.Combine(root, "ImmortalLight", "ImmortalLight.dll"), root));
            Assert.IsTrue(ModWallClockFilter.IsThirdPartyModAssembly(
                "CustomKnight", Path.Combine(root, "CustomKnight", "CustomKnight.dll"), root));
            foreach (var allowedPrefixMod in new[]
            {
                "MonoCustomMod", "SystemHelperMod", "UnityCustomMod", "ModdingExtra", "NewtonsoftHelper"
            })
            {
                Assert.IsTrue(ModWallClockFilter.IsThirdPartyModAssembly(
                    allowedPrefixMod, Path.Combine(root, allowedPrefixMod, allowedPrefixMod + ".dll"), root), allowedPrefixMod);
            }

            Assert.IsFalse(ModWallClockFilter.IsThirdPartyModAssembly(
                "HollowKnightTAS", Path.Combine(root, "HollowKnightTAS", "HollowKnightTAS.dll"), root));
            Assert.IsFalse(ModWallClockFilter.IsThirdPartyModAssembly(
                "SomeHelper", Path.Combine(root, "HollowKnightTAS", "Companion", "SomeHelper.dll"), root));
            Assert.IsFalse(ModWallClockFilter.IsThirdPartyModAssembly(
                "SomeManagedLib", Path.Combine(managed, "SomeManagedLib.dll"), root));
            Assert.IsFalse(ModWallClockFilter.IsThirdPartyModAssembly(
                "DynamicMod", "", root));

            foreach (var excluded in new[]
            {
                "mscorlib", "netstandard", "System.Core", "Microsoft.CSharp", "Mono.Cecil",
                "UnityEngine", "UnityEngine.CoreModule", "PlayMaker", "Assembly-CSharp", "Assembly-CSharp-firstpass",
                "Modding.Utils", "MMHOOK_Assembly-CSharp", "0Harmony", "Newtonsoft.Json", "HollowKnightTAS.Core"
            })
            {
                Assert.IsFalse(ModWallClockFilter.IsThirdPartyModAssembly(
                    excluded, Path.Combine(root, "ThirdParty", excluded + ".dll"), root), excluded);
            }
        }

        [TestMethod]
        public void WallClockMemberFilterMatchesDateTimeAndDateTimeOffsetGetters()
        {
            Assert.AreEqual(WallClockMemberKind.DateTimeNow,
                ModWallClockFilter.MatchWallClockMember("System.DateTime", "get_Now"));
            Assert.AreEqual(WallClockMemberKind.DateTimeUtcNow,
                ModWallClockFilter.MatchWallClockMember("System.DateTime", "get_UtcNow"));
            Assert.AreEqual(WallClockMemberKind.DateTimeToday,
                ModWallClockFilter.MatchWallClockMember("System.DateTime", "get_Today"));
            Assert.AreEqual(WallClockMemberKind.DateTimeOffsetNow,
                ModWallClockFilter.MatchWallClockMember("System.DateTimeOffset", "get_Now"));
            Assert.AreEqual(WallClockMemberKind.DateTimeOffsetUtcNow,
                ModWallClockFilter.MatchWallClockMember("System.DateTimeOffset", "get_UtcNow"));

            Assert.AreEqual(WallClockMemberKind.None,
                ModWallClockFilter.MatchWallClockMember("System.Diagnostics.Stopwatch", "GetTimestamp"));
        }
    }
}
