using System;

namespace HollowKnightTAS.Core.Movie
{
    // V5+ third-party Mod wall-clock policy: Mod call sites read a fixed
    // 1970-01-01 00:00:00 epoch advanced deterministically by engine realtime,
    // while BCL/runtime clocks (logging, IPC, watchdogs, files) remain real.
    public static class ModWallClock
    {
        public const string PolicyId = "mod-wall-clock-1970-engine-realtime-100ns-v2";
        public static readonly DateTime UtcOrigin = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static readonly DateTime Origin = UtcOrigin.ToLocalTime();
        private static readonly long MaxLocalAddableTicks = DateTime.MaxValue.Ticks - UtcOrigin.Ticks - TimeSpan.TicksPerDay;

        private static long ComputeValidatedTicks(double realtimeSeconds, long maxAddableTicks)
        {
            if (double.IsNaN(realtimeSeconds) || double.IsInfinity(realtimeSeconds) || realtimeSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(realtimeSeconds));
            var ticks = Math.Round(realtimeSeconds * TimeSpan.TicksPerSecond, MidpointRounding.ToEven);
            if (ticks > maxAddableTicks)
                throw new ArgumentOutOfRangeException(nameof(realtimeSeconds));
            return checked((long)ticks);
        }

        public static DateTime LocalNow(double realtimeSeconds)
            => UtcOrigin.AddTicks(ComputeValidatedTicks(realtimeSeconds, MaxLocalAddableTicks)).ToLocalTime();

        public static DateTime UtcNow(double realtimeSeconds)
            => UtcOrigin.AddTicks(ComputeValidatedTicks(realtimeSeconds, DateTime.MaxValue.Ticks - UtcOrigin.Ticks));

        public static DateTimeOffset LocalOffsetNow(double realtimeSeconds)
            => new DateTimeOffset(UtcOrigin.AddTicks(ComputeValidatedTicks(realtimeSeconds, MaxLocalAddableTicks)), TimeSpan.Zero).ToLocalTime();

        public static DateTimeOffset UtcOffsetNow(double realtimeSeconds)
            => new DateTimeOffset(UtcNow(realtimeSeconds), TimeSpan.Zero);
    }
}
