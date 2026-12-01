using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HollowKnightTAS.Companion.Services
{
    public sealed class RoomGateEntry
    {
        public RoomGateEntry(string name, string? targetScene = null, string? fromScene = null, bool isDoor = false)
        {
            Name = name;
            TargetScene = string.IsNullOrWhiteSpace(targetScene) ? null : targetScene.Trim();
            FromScene = string.IsNullOrWhiteSpace(fromScene) ? null : fromScene.Trim();
            IsDoor = isDoor;
        }

        public string Name { get; }
        public string? TargetScene { get; }
        public string? FromScene { get; }
        public bool IsDoor { get; }

        public string DisplayText
        {
            get
            {
                if (!string.IsNullOrEmpty(TargetScene) && !string.IsNullOrEmpty(FromScene)
                    && !string.Equals(TargetScene, FromScene, StringComparison.OrdinalIgnoreCase))
                    return $"{Name}  → {TargetScene} (← {FromScene})";
                if (!string.IsNullOrEmpty(TargetScene))
                    return $"{Name}  → {TargetScene}";
                if (!string.IsNullOrEmpty(FromScene))
                    return $"{Name}  ← 来自 {FromScene}";
                return Name;
            }
        }
    }

    public sealed class RoomCatalogEntry
    {
        public RoomCatalogEntry(string sceneName, string displayName, string area, string mapZone, IEnumerable<RoomGateEntry> gates)
        {
            SceneName = sceneName;
            DisplayName = displayName;
            Area = area;
            MapZone = mapZone;
            Gates = Array.AsReadOnly(gates.ToArray());
            CommonGates = Array.AsReadOnly(Gates.Select(g => g.Name).ToArray());
        }

        public string SceneName { get; }
        public string DisplayName { get; }
        public string Area { get; }
        public string MapZone { get; }
        public IReadOnlyList<RoomGateEntry> Gates { get; }
        public IReadOnlyList<string> CommonGates { get; }

        public string Summary => string.IsNullOrWhiteSpace(DisplayName)
            ? $"{SceneName} [{Area}] ({Gates.Count} 门)"
            : $"{SceneName} — {DisplayName} [{Area}] ({Gates.Count} 门)";
    }

    public static class HollowKnightRoomCatalog
    {
        private const string ResourceName = "HollowKnightTAS.Companion.HollowKnightRooms.json";
        private static readonly Lazy<CatalogData> Data = new(LoadCatalog);

        public static IReadOnlyList<RoomCatalogEntry> Entries => Data.Value.Entries;
        public static IReadOnlyList<string> Areas => Data.Value.Areas;

        public static RoomCatalogEntry? FindByScene(string? sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) return null;
            return Data.Value.ByScene.TryGetValue(sceneName.Trim(), out var entry) ? entry : null;
        }

        public static IReadOnlyList<RoomCatalogEntry> Search(string? query, string? area = null)
        {
            IEnumerable<RoomCatalogEntry> source = Entries;
            if (!string.IsNullOrWhiteSpace(area))
            {
                var targetArea = area.Trim();
                source = source.Where(e => string.Equals(e.Area, targetArea, StringComparison.OrdinalIgnoreCase));
            }
            if (string.IsNullOrWhiteSpace(query))
                return source is IReadOnlyList<RoomCatalogEntry> list ? list : source.ToArray();

            var trimmed = query.Trim();
            return source.Where(entry =>
                entry.SceneName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || entry.DisplayName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || entry.Area.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || entry.MapZone.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || entry.Gates.Any(g =>
                    g.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || (g.TargetScene != null && g.TargetScene.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                    || (g.FromScene != null && g.FromScene.Contains(trimmed, StringComparison.OrdinalIgnoreCase))))
                .ToArray();
        }

        private static CatalogData LoadCatalog()
        {
            using var stream = typeof(HollowKnightRoomCatalog).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException("Missing embedded room catalog resource: " + ResourceName);
            using var reader = new StreamReader(stream);
            var raw = JsonSerializer.Deserialize<List<RawRoom>>(reader.ReadToEnd())
                ?? throw new InvalidDataException("Invalid embedded room catalog JSON.");

            var entries = new List<RoomCatalogEntry>(raw.Count);
            var byScene = new Dictionary<string, RoomCatalogEntry>(StringComparer.OrdinalIgnoreCase);
            var areas = new List<string>();
            var seenAreas = new HashSet<string>(StringComparer.Ordinal);

            foreach (var item in raw)
            {
                if (string.IsNullOrWhiteSpace(item.SceneName)) continue;
                var gates = (item.Gates ?? new List<RawGate>())
                    .Where(g => !string.IsNullOrWhiteSpace(g.Name))
                    .Select(g => new RoomGateEntry(g.Name!, g.TargetScene, g.FromScene, g.IsDoor))
                    .ToArray();
                var area = string.IsNullOrWhiteSpace(item.Area) ? "其他区域" : item.Area!;
                var entry = new RoomCatalogEntry(
                    item.SceneName!,
                    item.DisplayName ?? "",
                    area,
                    item.MapZone ?? "",
                    gates);
                entries.Add(entry);
                byScene.TryAdd(entry.SceneName, entry);
                if (seenAreas.Add(area)) areas.Add(area);
            }

            return new CatalogData(
                Array.AsReadOnly(entries.ToArray()),
                Array.AsReadOnly(areas.ToArray()),
                byScene);
        }

        private sealed class CatalogData
        {
            public CatalogData(IReadOnlyList<RoomCatalogEntry> entries, IReadOnlyList<string> areas,
                Dictionary<string, RoomCatalogEntry> byScene)
            {
                Entries = entries;
                Areas = areas;
                ByScene = byScene;
            }

            public IReadOnlyList<RoomCatalogEntry> Entries { get; }
            public IReadOnlyList<string> Areas { get; }
            public Dictionary<string, RoomCatalogEntry> ByScene { get; }
        }

        private sealed class RawRoom
        {
            [JsonPropertyName("sceneName")]
            public string? SceneName { get; set; }
            [JsonPropertyName("displayName")]
            public string? DisplayName { get; set; }
            [JsonPropertyName("area")]
            public string? Area { get; set; }
            [JsonPropertyName("mapZone")]
            public string? MapZone { get; set; }
            [JsonPropertyName("gates")]
            public List<RawGate>? Gates { get; set; }
        }

        private sealed class RawGate
        {
            [JsonPropertyName("name")]
            public string? Name { get; set; }
            [JsonPropertyName("targetScene")]
            public string? TargetScene { get; set; }
            [JsonPropertyName("fromScene")]
            public string? FromScene { get; set; }
            [JsonPropertyName("isDoor")]
            public bool IsDoor { get; set; }
        }
    }
}
