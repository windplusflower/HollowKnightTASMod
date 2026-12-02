using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Data;

namespace HollowKnightTAS.Companion.Services
{
    /// <summary>
    /// Persists and restores user-customized column order and pixel widths for the Studio InputGrid.
    /// </summary>
    public sealed class InputGridLayoutSettings
    {
        public const int CurrentVersion = 1;
        public const double MinColumnWidth = 16.0;
        public const double MaxColumnWidth = 2000.0;
        public const int MaxFileBytes = 65536;

        public int Version { get; set; } = CurrentVersion;
        public List<string> ColumnOrder { get; set; } = new();
        public Dictionary<string, double> ColumnWidths { get; set; } = new(StringComparer.Ordinal);

        internal static string? SettingPathOverride { get; set; }

        private static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HollowKnightTAS",
            "studio-input-grid-layout.json");

        private static string ResolvePath(string? path) => path ?? SettingPathOverride ?? DefaultPath;

        public static InputGridLayoutSettings Load(string? path = null)
        {
            var target = ResolvePath(path);
            try
            {
                if (string.IsNullOrWhiteSpace(target) || !File.Exists(target))
                    return new InputGridLayoutSettings();
                if (new FileInfo(target).Length > MaxFileBytes)
                    return new InputGridLayoutSettings();

                var raw = JsonSerializer.Deserialize<InputGridLayoutSettings>(File.ReadAllText(target));
                if (raw == null || raw.Version != CurrentVersion)
                    return new InputGridLayoutSettings();

                return Normalize(raw);
            }
            catch
            {
                return new InputGridLayoutSettings();
            }
        }

        public static void Save(InputGridLayoutSettings settings, string? path = null)
        {
            ArgumentNullException.ThrowIfNull(settings);
            var normalized = Normalize(settings);
            var json = JsonSerializer.Serialize(normalized, new JsonSerializerOptions { WriteIndented = true });
            if (Encoding.UTF8.GetByteCount(json) > MaxFileBytes)
                throw new InvalidDataException("输入表格布局设置文件过大。");

            var target = ResolvePath(path);
            var directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var tmp = target + ".new";
            File.WriteAllText(tmp, json);
            File.Move(tmp, target, true);
        }

        private static InputGridLayoutSettings Normalize(InputGridLayoutSettings source)
        {
            var normalized = new InputGridLayoutSettings
            {
                Version = CurrentVersion
            };

            if (source.ColumnOrder != null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var key in source.ColumnOrder)
                {
                    if (!string.IsNullOrWhiteSpace(key) && seen.Add(key))
                        normalized.ColumnOrder.Add(key);
                }
            }

            if (source.ColumnWidths != null)
            {
                foreach (var pair in source.ColumnWidths)
                {
                    if (!string.IsNullOrWhiteSpace(pair.Key)
                        && double.IsFinite(pair.Value)
                        && pair.Value >= MinColumnWidth
                        && pair.Value <= MaxColumnWidth)
                    {
                        normalized.ColumnWidths[pair.Key] = pair.Value;
                    }
                }
            }

            return normalized;
        }

        public static string? GetColumnKey(DataGridColumn column)
        {
            if (column == null)
                return null;
            if (!string.IsNullOrWhiteSpace(column.SortMemberPath))
                return column.SortMemberPath;
            if (column is DataGridBoundColumn bound
                && bound.Binding is Binding binding
                && !string.IsNullOrWhiteSpace(binding.Path?.Path))
            {
                return binding.Path.Path;
            }
            return null;
        }

        public static bool TryGetColumnWidth(DataGridColumn column, out double width)
        {
            width = 0;
            if (column == null)
                return false;

            var candidate = column.Width.IsAbsolute
                ? column.Width.Value
                : (column.Width.DisplayValue > 0 ? column.Width.DisplayValue : column.ActualWidth);
            if (!double.IsFinite(candidate) || candidate < MinColumnWidth || candidate > MaxColumnWidth)
                return false;

            width = candidate;
            return true;
        }

        public void ApplyTo(DataGrid grid)
        {
            if (grid == null)
                return;

            foreach (var column in grid.Columns)
            {
                var key = GetColumnKey(column);
                if (key != null
                    && ColumnWidths.TryGetValue(key, out var savedWidth)
                    && double.IsFinite(savedWidth)
                    && savedWidth >= MinColumnWidth
                    && savedWidth <= MaxColumnWidth)
                {
                    column.Width = new DataGridLength(Math.Max(column.MinWidth, savedWidth));
                }
            }

            if (ColumnOrder.Count == 0 || grid.Columns.Count == 0)
                return;

            var orderMap = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < ColumnOrder.Count; i++)
            {
                var key = ColumnOrder[i];
                if (!string.IsNullOrWhiteSpace(key) && !orderMap.ContainsKey(key))
                    orderMap[key] = i;
            }

            if (orderMap.Count == 0)
                return;

            var ordered = grid.Columns
                .Select((column, index) =>
                {
                    var key = GetColumnKey(column);
                    var rank = key != null && orderMap.TryGetValue(key, out var pos) ? pos : int.MaxValue;
                    return (Column: column, Rank: rank, OriginalIndex: index);
                })
                .OrderBy(item => item.Rank)
                .ThenBy(item => item.OriginalIndex)
                .Select(item => item.Column)
                .ToList();

            for (var i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].DisplayIndex != i)
                    ordered[i].DisplayIndex = i;
            }
        }

        public void CaptureOrder(DataGrid grid)
        {
            if (grid == null)
                return;

            var captured = new List<string>(grid.Columns.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var column in grid.Columns.OrderBy(c => c.DisplayIndex))
            {
                var key = GetColumnKey(column);
                if (string.IsNullOrWhiteSpace(key) || !seen.Add(key))
                    continue;
                captured.Add(key);
            }

            foreach (var previousKey in ColumnOrder)
            {
                if (!string.IsNullOrWhiteSpace(previousKey)
                    && previousKey.StartsWith("Key:", StringComparison.Ordinal)
                    && seen.Add(previousKey))
                {
                    captured.Add(previousKey);
                }
            }

            ColumnOrder = captured;
        }
    }
}
