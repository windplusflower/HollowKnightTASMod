using System;
using System.IO;
using System.Linq;
using HollowKnightTAS.Core.Movie;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Core.Tests.Movie
{
    [TestClass]
    public sealed class MovieWarpTests
    {
        private static readonly MovieSourceSpan Span = new MovieSourceSpan("warp", 1, 1, 1);

        private static MovieV2Document Movie(params NativeFrameRun[] runs) => new MovieV2Document(
            "warp",
            new MovieV2Header("game", "api", "mod", MovieProtocolV2.NativeProfileId,
                MovieProtocolV2.ActionSchemaId, false, new string('a', 64), 800, 450),
            runs.Length == 0 ? new[] { new NativeFrameRun(10, Array.Empty<GameInputSample>(), Span) } : runs);

        private static string Text(MovieV2Document movie) => new MovieV2Codec().WriteCanonical(movie);

        [TestMethod]
        public void WarpsRoundTripAndNeverMergeIncludingGateAndGateless()
        {
            var warps = new[]
            {
                new FrameWarp("Crossroads_01", "left1"),
                new FrameWarp("Crossroads_01", "left1"),
                new FrameWarp("GG_Radiance")
            };
            var movie = Movie(warps.Select(w => new NativeFrameRun(1, Array.Empty<GameInputSample>(), Span, warp: w)).ToArray());
            var parsed = new MovieV2Codec().Parse(new StringReader(Text(movie)), "test");
            Assert.IsTrue(parsed.Success);
            Assert.AreEqual(3, parsed.Document!.Runs.Count);
            CollectionAssert.AreEqual(warps, parsed.Document.Runs.Select(r => r.Warp).ToArray());
            Assert.IsNull(parsed.Document.Runs[2].Warp!.EntryGateName);
            Assert.AreEqual(Text(movie), Text(parsed.Document));
        }

        [TestMethod]
        public void WarpRunMustBeSingleFrameInParserWriterAndValidator()
        {
            var movie = Movie(new NativeFrameRun(2, Array.Empty<GameInputSample>(), Span, warp: new FrameWarp("Town", "left1")));
            Assert.IsFalse(new MovieV2Validator().Validate(movie, MovieV2ValidationContext.CreateDefault()).Success);
            Assert.ThrowsExactly<InvalidDataException>(() => Text(movie));
            var text = Text(Movie(new NativeFrameRun(1, Array.Empty<GameInputSample>(), Span, warp: new FrameWarp("Town", "left1"))))
                .Replace("\"repeatCount\":1", "\"repeatCount\":2");
            Assert.IsFalse(new MovieV2Codec().Parse(new StringReader(text), "test").Success);
        }

        [TestMethod]
        public void InvalidAndNonGameplayWarpTargetsAreRejected()
        {
            Assert.IsFalse(FrameWarp.TryCreate("", null, out _, out _));
            Assert.IsFalse(FrameWarp.TryCreate("Menu_Title", "left1", out _, out _));
            Assert.IsFalse(FrameWarp.TryCreate("Quit_To_Menu", null, out _, out _));
            Assert.IsFalse(FrameWarp.TryCreate("Cinematic_Stag_travel", null, out _, out _));
            Assert.IsFalse(FrameWarp.TryCreate(new string('a', FrameWarp.MaxIdentifierLength + 1), null, out _, out _));
            Assert.IsFalse(FrameWarp.TryCreate("Town", "bad\"gate", out _, out _));

            var text = Text(MovieV2RangeEditor.SetWarp(Movie(), 0, new FrameWarp("Town", "left1")));
            Assert.IsFalse(new MovieV2Codec().Parse(
                new StringReader(text.Replace("\"scene\":\"Town\"", "\"scene\":\"Menu_Title\"")), "test").Success);
            Assert.IsFalse(new MovieV2Codec().Parse(
                new StringReader(text.Replace("\"entryGate\":\"left1\"", "\"unknown\":1")), "test").Success);
        }

        [TestMethod]
        public void ValidatorEmitsWarningForWarpedSequenceButRemainsValid()
        {
            var warped = MovieV2RangeEditor.SetWarp(Movie(), 3, new FrameWarp("GG_Workshop", "left1"));
            var report = new MovieV2Validator().Validate(warped, MovieV2ValidationContext.CreateDefault());
            Assert.IsTrue(report.Success);
            Assert.AreEqual(0, report.Diagnostics.Count);
            Assert.AreEqual(1, report.Warnings.Count);
            Assert.AreEqual(MovieDiagnosticCodes.FrameWarpPresent, report.Warnings[0].Code);
        }

        [TestMethod]
        public void PrefixDivergesAtWarpedFrameAndClearKeepsSuffixAuthored()
        {
            var original = Movie();
            var edited = MovieV2RangeEditor.SetWarp(original, 4, new FrameWarp("Ruins1_24", "right1"));
            Assert.IsTrue(MovieV2Prefix.Matches(original, edited, 4));
            Assert.IsFalse(MovieV2Prefix.Matches(original, edited, 5));
            var cleared = MovieV2RangeEditor.SetWarp(edited, 4, null);
            Assert.AreEqual(Text(MovieV2RangeEditor.AuthorFrom(original, 4)), Text(cleared));
            Assert.IsFalse(Text(cleared).Contains("\"warp\":"));
        }

        [TestMethod]
        public void InputFpsSeedInsertDeleteAndSlicePreserveWarpAttachment()
        {
            var editor = new MovieV2TimelineEditor();
            var warped = MovieV2RangeEditor.SetWarp(Movie(), 4, new FrameWarp("GG_Hollow_Knight", "door_dreamReturn"));
            var painted = MovieV2RangeEditor.Paint(warped, 2, 5, "Jump", true);
            var fps = MovieV2RangeEditor.SetFrameRate(painted, 0, 10, 120);
            var seeded = MovieV2RangeEditor.SetRngSeed(fps, 4, 77);
            var replaced = editor.ReplaceFrame(seeded, 4, seeded.Runs.Single(r => r.Warp != null).Samples);
            Assert.IsTrue(replaced.Success);

            var run = replaced.Movie.Runs.Single(r => r.Warp != null);
            Assert.AreEqual("GG_Hollow_Knight", run.Warp!.SceneName);
            Assert.AreEqual("door_dreamReturn", run.Warp.EntryGateName);
            Assert.AreEqual(77, run.RngSeed);
            Assert.AreEqual(120, run.FramesPerSecond);
            Assert.IsTrue(run.Authored);

            var inserted = editor.InsertFrames(replaced.Movie, 2, new[] { new NativeFrameRun(3, Array.Empty<GameInputSample>(), Span) }).Movie;
            Assert.IsTrue(MovieV2Prefix.Take(inserted, 7).Runs.All(r => r.Warp == null));
            Assert.AreEqual("GG_Hollow_Knight", MovieV2Prefix.Take(inserted, 8).Runs.Last().Warp?.SceneName);
            var removed = editor.DeleteFrames(inserted, 7, 1).Movie;
            Assert.IsTrue(removed.Runs.All(r => r.Warp == null));
        }
    }
}
