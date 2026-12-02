using System;
using System.Collections.Generic;
using System.Globalization;

namespace HollowKnightTAS.Core.Movie
{
    public sealed class FrameHeroStats : IEquatable<FrameHeroStats>
    {
        public const int MinHealth = 1;
        public const int MaxHealthLimit = 11;
        public const int MinMaxHealth = 1;
        public const int MaxMaxHealth = 11;
        public const int MinHealthBlue = 0;
        public const int MaxHealthBlue = 50;
        public const int MinMpCharge = 0;
        public const int MaxMpCharge = 99;
        public const int MinMpReserve = 0;
        public const int MaxMpReserve = 99;
        public const int MinGeo = 0;
        public const int MaxGeo = 9999999;

        public static readonly int[] AllowedMpReserveMax = { 0, 33, 66, 99 };

        public FrameHeroStats(
            int? health = null,
            int? maxHealth = null,
            int? healthBlue = null,
            int? mpCharge = null,
            int? mpReserve = null,
            int? mpReserveMax = null,
            int? geo = null)
        {
            if (!TryCreate(health, maxHealth, healthBlue, mpCharge, mpReserve, mpReserveMax, geo, out var validated, out var error) || validated == null)
                throw new ArgumentException(error);
            Health = validated.Health;
            MaxHealth = validated.MaxHealth;
            HealthBlue = validated.HealthBlue;
            MpCharge = validated.MpCharge;
            MpReserve = validated.MpReserve;
            MpReserveMax = validated.MpReserveMax;
            Geo = validated.Geo;
        }

        private FrameHeroStats(
            int? health,
            int? maxHealth,
            int? healthBlue,
            int? mpCharge,
            int? mpReserve,
            int? mpReserveMax,
            int? geo,
            bool _)
        {
            Health = health;
            MaxHealth = maxHealth;
            HealthBlue = healthBlue;
            MpCharge = mpCharge;
            MpReserve = mpReserve;
            MpReserveMax = mpReserveMax;
            Geo = geo;
        }

        public int? Health { get; }
        public int? MaxHealth { get; }
        public int? HealthBlue { get; }
        public int? MpCharge { get; }
        public int? MpReserve { get; }
        public int? MpReserveMax { get; }
        public int? Geo { get; }

        public static bool IsValidMpReserveMax(int value)
            => value == 0 || value == 33 || value == 66 || value == 99;

        public static bool TryCreate(
            int? health,
            int? maxHealth,
            int? healthBlue,
            int? mpCharge,
            int? mpReserve,
            int? mpReserveMax,
            int? geo,
            out FrameHeroStats? stats,
            out string error)
        {
            stats = null;
            if (!health.HasValue && !maxHealth.HasValue && !healthBlue.HasValue
                && !mpCharge.HasValue && !mpReserve.HasValue && !mpReserveMax.HasValue && !geo.HasValue)
            {
                error = "At least one hero stat field must be specified.";
                return false;
            }

            if (health.HasValue && (health.Value < MinHealth || health.Value > MaxHealthLimit))
            {
                error = $"Hero health must be between {MinHealth} and {MaxHealthLimit}.";
                return false;
            }
            if (maxHealth.HasValue && (maxHealth.Value < MinMaxHealth || maxHealth.Value > MaxMaxHealth))
            {
                error = $"Hero maxHealth must be between {MinMaxHealth} and {MaxMaxHealth}.";
                return false;
            }
            if (health.HasValue && maxHealth.HasValue && health.Value > maxHealth.Value)
            {
                error = "Hero health cannot exceed maxHealth.";
                return false;
            }
            if (healthBlue.HasValue && (healthBlue.Value < MinHealthBlue || healthBlue.Value > MaxHealthBlue))
            {
                error = $"Hero healthBlue must be between {MinHealthBlue} and {MaxHealthBlue}.";
                return false;
            }
            if (mpCharge.HasValue && (mpCharge.Value < MinMpCharge || mpCharge.Value > MaxMpCharge))
            {
                error = $"Hero mpCharge must be between {MinMpCharge} and {MaxMpCharge}.";
                return false;
            }
            if (mpReserveMax.HasValue && !IsValidMpReserveMax(mpReserveMax.Value))
            {
                error = "Hero mpReserveMax must be one of 0, 33, 66, 99.";
                return false;
            }
            if (mpReserve.HasValue && (mpReserve.Value < MinMpReserve || mpReserve.Value > MaxMpReserve))
            {
                error = $"Hero mpReserve must be between {MinMpReserve} and {MaxMpReserve}.";
                return false;
            }
            if (mpReserve.HasValue && mpReserveMax.HasValue && mpReserve.Value > mpReserveMax.Value)
            {
                error = "Hero mpReserve cannot exceed mpReserveMax.";
                return false;
            }
            if (geo.HasValue && (geo.Value < MinGeo || geo.Value > MaxGeo))
            {
                error = $"Hero geo must be between {MinGeo} and {MaxGeo}.";
                return false;
            }

            stats = new FrameHeroStats(health, maxHealth, healthBlue, mpCharge, mpReserve, mpReserveMax, geo, true);
            error = string.Empty;
            return true;
        }

        public string FormatDisplay()
        {
            var parts = new List<string>(7);
            if (Health.HasValue) parts.Add("HP:" + Health.Value.ToString(CultureInfo.InvariantCulture));
            if (MaxHealth.HasValue) parts.Add("MaxHP:" + MaxHealth.Value.ToString(CultureInfo.InvariantCulture));
            if (HealthBlue.HasValue) parts.Add("Blue:" + HealthBlue.Value.ToString(CultureInfo.InvariantCulture));
            if (MpCharge.HasValue) parts.Add("MP:" + MpCharge.Value.ToString(CultureInfo.InvariantCulture));
            if (MpReserve.HasValue) parts.Add("Res:" + MpReserve.Value.ToString(CultureInfo.InvariantCulture));
            if (MpReserveMax.HasValue) parts.Add("MaxRes:" + MpReserveMax.Value.ToString(CultureInfo.InvariantCulture));
            if (Geo.HasValue) parts.Add("Geo:" + Geo.Value.ToString(CultureInfo.InvariantCulture));
            return string.Join(" ", parts);
        }

        public bool Equals(FrameHeroStats? other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other == null) return false;
            return Health == other.Health
                && MaxHealth == other.MaxHealth
                && HealthBlue == other.HealthBlue
                && MpCharge == other.MpCharge
                && MpReserve == other.MpReserve
                && MpReserveMax == other.MpReserveMax
                && Geo == other.Geo;
        }

        public override bool Equals(object? obj) => Equals(obj as FrameHeroStats);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = Health.GetHashCode();
                hash = (hash * 397) ^ MaxHealth.GetHashCode();
                hash = (hash * 397) ^ HealthBlue.GetHashCode();
                hash = (hash * 397) ^ MpCharge.GetHashCode();
                hash = (hash * 397) ^ MpReserve.GetHashCode();
                hash = (hash * 397) ^ MpReserveMax.GetHashCode();
                hash = (hash * 397) ^ Geo.GetHashCode();
                return hash;
            }
        }

        public override string ToString() => FormatDisplay();

        public static bool operator ==(FrameHeroStats? left, FrameHeroStats? right) => Equals(left, right);
        public static bool operator !=(FrameHeroStats? left, FrameHeroStats? right) => !Equals(left, right);
    }
}
