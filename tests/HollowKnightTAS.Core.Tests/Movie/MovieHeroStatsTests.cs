using System;
using System.IO;
using System.Linq;
using HollowKnightTAS.Core.Movie;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Core.Tests.Movie
{
    [TestClass]
    public sealed class MovieHeroStatsTests
    {
        private static readonly MovieSourceSpan Span = new MovieSourceSpan("herostats", 1, 1, 1);

        private static MovieV2Document Movie(params NativeFrameRun[] runs) => new MovieV2Document(
            "herostats",
            new MovieV2Header("game", "api", "mod", MovieProtocolV2.NativeProfileId,
                MovieProtocolV2.ActionSchemaId, false, new string('a', 64), 800, 450),
            runs.Length == 0 ? new[] { new NativeFrameRun(10, Array.Empty<GameInputSample>(), Span) } : runs);

        private static string Text(MovieV2Document movie) => new MovieV2Codec().WriteCanonical(movie);

        [TestMethod]
        public void HeroStatsRoundTripAndNeverMerge()
        {
            var stats = new[]
            {
                new FrameHeroStats(health: 1, maxHealth: 9, healthBlue: 2, mpCharge: 99, mpReserve: 66, mpReserveMax: 99, geo: 500),
                new FrameHeroStats(health: 1, maxHealth: 9, healthBlue: 2, mpCharge: 99, mpReserve: 66, mpReserveMax: 99, geo: 500),
                new FrameHeroStats(mpCharge: 33)
            };
            var movie = Movie(stats.Select(s => new NativeFrameRun(1, Array.Empty<GameInputSample>(), Span, heroStats: s)).ToArray());
            var parsed = new MovieV2Codec().Parse(new StringReader(Text(movie)), "test");
            Assert.IsTrue(parsed.Success);
            Assert.AreEqual(3, parsed.Document!.Runs.Count);
            CollectionAssert.AreEqual(stats, parsed.Document.Runs.Select(r => r.HeroStats).ToArray());
            Assert.AreEqual(Text(movie), Text(parsed.Document));
            Assert.AreEqual("HP:1 MaxHP:9 Blue:2 MP:99 Res:66 MaxRes:99 Geo:500", stats[0].FormatDisplay());
            Assert.AreEqual("MP:33", stats[2].FormatDisplay());
        }

        [TestMethod]
        public void HeroStatsRunMustBeSingleFrameInParserWriterAndValidator()
        {
            var movie = Movie(new NativeFrameRun(2, Array.Empty<GameInputSample>(), Span, heroStats: new FrameHeroStats(health: 5)));
            Assert.IsFalse(new MovieV2Validator().Validate(movie, MovieV2ValidationContext.CreateDefault()).Success);
            Assert.ThrowsExactly<InvalidDataException>(() => Text(movie));
            var text = Text(Movie(new NativeFrameRun(1, Array.Empty<GameInputSample>(), Span, heroStats: new FrameHeroStats(health: 5))))
                .Replace("\"repeatCount\":1", "\"repeatCount\":2");
            Assert.IsFalse(new MovieV2Codec().Parse(new StringReader(text), "test").Success);
        }

        [TestMethod]
        public void InvalidHeroStatsValuesAndCrossFieldViolationsAreRejected()
        {
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(0, null, null, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(12, null, null, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, 0, null, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, 12, null, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(6, 5, null, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, -1, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, 51, null, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, -1, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, 100, null, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, null, -1, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, null, 100, null, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, null, null, 50, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, null, 66, 33, null, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, null, null, null, -1, out _, out _));
            Assert.IsFalse(FrameHeroStats.TryCreate(null, null, null, null, null, null, 10000000, out _, out _));

            var text = Text(MovieV2RangeEditor.SetHeroStats(Movie(), 0, new FrameHeroStats(health: 5)));
            Assert.IsFalse(new MovieV2Codec().Parse(
                new StringReader(text.Replace("\"health\":5", "\"health\":99")), "test").Success);
            Assert.IsFalse(new MovieV2Codec().Parse(
                new StringReader(text.Replace("\"health\":5", "\"unknown\":1")), "test").Success);
        }

        [TestMethod]
        public void ValidatorEmitsWarningForHeroStatsButRemainsValid()
        {
            var edited = MovieV2RangeEditor.SetHeroStats(Movie(), 3, new FrameHeroStats(mpCharge: 99));
            var report = new MovieV2Validator().Validate(edited, MovieV2ValidationContext.CreateDefault());
            Assert.IsTrue(report.Success);
            Assert.AreEqual(0, report.Diagnostics.Count);
            Assert.AreEqual(1, report.Warnings.Count);
            Assert.AreEqual(MovieDiagnosticCodes.FrameHeroStatsPresent, report.Warnings[0].Code);
        }

        [TestMethod]
        public void PrefixDivergesAtHeroStatsFrameAndClearKeepsSuffixAuthored()
        {
            var original = Movie();
            var edited = MovieV2RangeEditor.SetHeroStats(original, 4, new FrameHeroStats(health: 1, mpCharge: 99));
            Assert.IsTrue(MovieV2Prefix.Matches(original, edited, 4));
            Assert.IsFalse(MovieV2Prefix.Matches(original, edited, 5));
            var cleared = MovieV2RangeEditor.SetHeroStats(edited, 4, null);
            Assert.AreEqual(Text(MovieV2RangeEditor.AuthorFrom(original, 4)), Text(cleared));
            Assert.IsFalse(Text(cleared).Contains("\"heroStats\":"));
        }

        [TestMethod]
        public void InputFpsSeedWarpInsertDeleteAndSlicePreserveHeroStatsAttachment()
        {
            var editor = new MovieV2TimelineEditor();
            var withStats = MovieV2RangeEditor.SetHeroStats(Movie(), 4, new FrameHeroStats(health: 2, geo: 1234));
            var warped = MovieV2RangeEditor.SetWarp(withStats, 4, new FrameWarp("GG_Hollow_Knight", "door_dreamReturn"));
            var painted = MovieV2RangeEditor.Paint(warped, 2, 5, "Jump", true);
            var fps = MovieV2RangeEditor.SetFrameRate(painted, 0, 10, 120);
            var seeded = MovieV2RangeEditor.SetRngSeed(fps, 4, 77);
            var replaced = editor.ReplaceFrame(seeded, 4, seeded.Runs.Single(r => r.HeroStats != null).Samples);
            Assert.IsTrue(replaced.Success);

            var run = replaced.Movie.Runs.Single(r => r.HeroStats != null);
            Assert.AreEqual(2, run.HeroStats!.Health);
            Assert.AreEqual(1234, run.HeroStats.Geo);
            Assert.AreEqual("GG_Hollow_Knight", run.Warp!.SceneName);
            Assert.AreEqual(77, run.RngSeed);
            Assert.AreEqual(120, run.FramesPerSecond);
            Assert.IsTrue(run.Authored);

            var inserted = editor.InsertFrames(replaced.Movie, 2, new[] { new NativeFrameRun(3, Array.Empty<GameInputSample>(), Span) }).Movie;
            Assert.IsTrue(MovieV2Prefix.Take(inserted, 7).Runs.All(r => r.HeroStats == null));
            Assert.AreEqual(1234, MovieV2Prefix.Take(inserted, 8).Runs.Last().HeroStats?.Geo);
            var removed = editor.DeleteFrames(inserted, 7, 1).Movie;
            Assert.IsTrue(removed.Runs.All(r => r.HeroStats == null));
        }
    }
}
