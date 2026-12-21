using System;
using HollowKnightTAS.Core.Movie;

namespace HollowKnightTAS.Core.FullRun
{
    /// <summary>
    /// Resolves the active clock frame rate for each native PlayerLoop frame.
    /// Non-input loading and scene-transition frames reuse the frame rate from the
    /// immediately preceding input-ready frame (or 50 FPS during initial startup
    /// before the first input-ready frame).
    /// </summary>
    public static class FullRunFrameRatePolicy
    {
        public const decimal DefaultFrameRate = 50m;

        public static decimal ResolveFrameRate(bool ready, decimal previousFrameRate, decimal readyFrameRate)
        {
            if (ready)
            {
                if (!MovieFrameRate.IsValid(readyFrameRate))
                {
                    throw new ArgumentOutOfRangeException(nameof(readyFrameRate), "Ready frame rate is out of range.");
                }

                return readyFrameRate;
            }

            return MovieFrameRate.IsValid(previousFrameRate)
                ? previousFrameRate
                : DefaultFrameRate;
        }

        public static decimal NormalizeRestoredFrameRate(decimal frameRate)
        {
            return MovieFrameRate.IsValid(frameRate)
                ? frameRate
                : DefaultFrameRate;
        }
    }
}
