using System;
using System.Collections.Generic;

namespace HollowKnightTAS.Core.Movie
{
    public sealed class FrameWarp : IEquatable<FrameWarp>
    {
        public const int MaxIdentifierLength = 128;

        private static readonly HashSet<string> DisallowedNonGameplayScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Menu_Title",
            "Quit_To_Menu",
            "Pre_Menu_Intro",
            "End_Credits",
            "Menu_Credits",
            "Knight Pickup",
            "Opening_Sequence"
        };

        public FrameWarp(string sceneName, string? entryGateName = null)
        {
            if (!TryCreate(sceneName, entryGateName, out var validated, out var error) || validated == null)
                throw new ArgumentException(error, nameof(sceneName));
            SceneName = validated.SceneName;
            EntryGateName = validated.EntryGateName;
        }

        private FrameWarp(string sceneName, string? entryGateName, bool _)
        {
            SceneName = sceneName;
            EntryGateName = entryGateName;
        }

        public string SceneName { get; }
        public string? EntryGateName { get; }

        public static bool IsDisallowedNonGameplayScene(string? sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) return false;
            var trimmed = sceneName!.Trim();
            return DisallowedNonGameplayScenes.Contains(trimmed)
                || trimmed.StartsWith("Cinematic_", StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryCreate(string? sceneName, string? entryGateName, out FrameWarp? warp, out string error)
        {
            warp = null;
            var normalizedScene = sceneName?.Trim() ?? string.Empty;
            if (!TryValidateIdentifier(normalizedScene, "Warp scene name", out error))
                return false;
            if (IsDisallowedNonGameplayScene(normalizedScene))
            {
                error = "Warp target scene cannot be a non-gameplay or cinematic scene: " + normalizedScene;
                return false;
            }

            string? normalizedGate = null;
            if (!string.IsNullOrWhiteSpace(entryGateName))
            {
                var trimmedGate = entryGateName!.Trim();
                if (!TryValidateIdentifier(trimmedGate, "Warp entry gate name", out error))
                    return false;
                normalizedGate = trimmedGate;
            }

            warp = new FrameWarp(normalizedScene, normalizedGate, true);
            error = string.Empty;
            return true;
        }

        private static bool TryValidateIdentifier(string value, string label, out string error)
        {
            if (string.IsNullOrEmpty(value))
            {
                error = label + " is required.";
                return false;
            }
            if (value.Length > MaxIdentifierLength)
            {
                error = label + " exceeds " + MaxIdentifierLength + " characters.";
                return false;
            }
            if (!MovieProtocolV1.HasValidUtf16(value))
            {
                error = label + " contains invalid UTF-16 characters.";
                return false;
            }
            foreach (var c in value)
            {
                if (char.IsControl(c) || c == '"')
                {
                    error = label + " contains invalid control or quote characters.";
                    return false;
                }
            }
            error = string.Empty;
            return true;
        }

        public string FormatDisplay()
            => string.IsNullOrEmpty(EntryGateName) ? SceneName : SceneName + " (" + EntryGateName + ")";

        public bool Equals(FrameWarp? other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other == null) return false;
            return string.Equals(SceneName, other.SceneName, StringComparison.Ordinal)
                && string.Equals(EntryGateName, other.EntryGateName, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => Equals(obj as FrameWarp);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = StringComparer.Ordinal.GetHashCode(SceneName);
                return (hash * 397) ^ (EntryGateName == null ? 0 : StringComparer.Ordinal.GetHashCode(EntryGateName));
            }
        }

        public override string ToString() => FormatDisplay();

        public static bool operator ==(FrameWarp? left, FrameWarp? right) => Equals(left, right);
        public static bool operator !=(FrameWarp? left, FrameWarp? right) => !Equals(left, right);
    }
}
