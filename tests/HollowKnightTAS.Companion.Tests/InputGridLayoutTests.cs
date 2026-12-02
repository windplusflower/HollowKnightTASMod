using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using HollowKnightTAS.Companion.Automation;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Movie;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Companion.Tests;

[TestClass]
public sealed class InputGridLayoutTests
{
    [TestMethod]
    public void SaveAndLoad_RoundTripsAndNormalizesInvalidEntries()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "hktas-grid-layout-" + Guid.NewGuid().ToString("N"));
        var layoutPath = Path.Combine(tempDir, "nested", "layout.json");
        try
        {
            var settings = new InputGridLayoutSettings
            {
                ColumnOrder = new List<string> { "Current", "", "  ", "Tick", "Tick", "Jump", "Key:282" },
                ColumnWidths = new Dictionary<string, double>(StringComparer.Ordinal)
                {
                    ["Tick"] = 123.45,
                    ["Jump"] = 88.0,
                    ["TooSmall"] = InputGridLayoutSettings.MinColumnWidth - 0.1,
                    ["TooLarge"] = InputGridLayoutSettings.MaxColumnWidth + 0.1,
                    ["NotFinite"] = double.NaN,
                    ["   "] = 100.0
                }
            };

            InputGridLayoutSettings.Save(settings, layoutPath);
            Assert.IsTrue(File.Exists(layoutPath));
            Assert.IsFalse(File.Exists(layoutPath + ".new"));

            var loaded = InputGridLayoutSettings.Load(layoutPath);
            Assert.AreEqual(InputGridLayoutSettings.CurrentVersion, loaded.Version);
            CollectionAssert.AreEqual(new[] { "Current", "Tick", "Jump", "Key:282" }, loaded.ColumnOrder);
            Assert.AreEqual(2, loaded.ColumnWidths.Count);
            Assert.AreEqual(123.45, loaded.ColumnWidths["Tick"], 0.001);
            Assert.AreEqual(88.0, loaded.ColumnWidths["Jump"], 0.001);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [TestMethod]
    public void Load_ReturnsEmptyDefaultsWhenMissingCorruptOversizedOrWrongVersion()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "hktas-grid-invalid-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var missing = Path.Combine(tempDir, "missing.json");
            var missingResult = InputGridLayoutSettings.Load(missing);
            Assert.AreEqual(0, missingResult.ColumnOrder.Count);
            Assert.AreEqual(0, missingResult.ColumnWidths.Count);

            var corrupt = Path.Combine(tempDir, "corrupt.json");
            File.WriteAllText(corrupt, "{ not valid json !!!");
            var corruptResult = InputGridLayoutSettings.Load(corrupt);
            Assert.AreEqual(0, corruptResult.ColumnOrder.Count);
            Assert.AreEqual(0, corruptResult.ColumnWidths.Count);

            var oversized = Path.Combine(tempDir, "oversized.json");
            File.WriteAllText(oversized, new string(' ', InputGridLayoutSettings.MaxFileBytes + 1));
            var oversizedResult = InputGridLayoutSettings.Load(oversized);
            Assert.AreEqual(0, oversizedResult.ColumnOrder.Count);
            Assert.AreEqual(0, oversizedResult.ColumnWidths.Count);

            var wrongVersion = Path.Combine(tempDir, "wrong-version.json");
            File.WriteAllText(wrongVersion, JsonSerializer.Serialize(new
            {
                Version = 999,
                ColumnOrder = new[] { "Tick" },
                ColumnWidths = new Dictionary<string, double> { ["Tick"] = 120 }
            }));
            var wrongVersionResult = InputGridLayoutSettings.Load(wrongVersion);
            Assert.AreEqual(0, wrongVersionResult.ColumnOrder.Count);
            Assert.AreEqual(0, wrongVersionResult.ColumnWidths.Count);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [TestMethod]
    public void StaticColumnOrderAndWidthsPersistAcrossWindowReopen()
    {
        RunIsolatedUiTest((layoutPath, _, _) =>
        {
            MainWindow? first = null;
            MainWindow? second = null;
            try
            {
                using var sessions1 = new SessionRegistry("grid-layout-reopen-1");
                using var broker1 = new AutomationBroker(sessions1, automationDirectory: Path.Combine(AppContext.BaseDirectory, "grid-layout-reopen-1"));
                var vm1 = CreateViewModel(sessions1, broker1);
                first = new MainWindow { DataContext = vm1 };
                first.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                var grid1 = (DataGrid)first.FindName("InputGrid");
                var tick1 = FindColumn(grid1, "Tick");
                var jump1 = FindColumn(grid1, "Jump");

                var targetDisplayIndex = tick1.DisplayIndex + 1;
                jump1.DisplayIndex = targetDisplayIndex;
                RaiseColumnReordered(grid1, jump1);

                tick1.Width = new DataGridLength(142);
                jump1.Width = new DataGridLength(96);

                // Closing flushes dirty layout synchronously without waiting for the 350ms debounce timer.
                first.DataContext = null;
                first.Close();
                first = null;

                Assert.IsTrue(File.Exists(layoutPath));

                using var sessions2 = new SessionRegistry("grid-layout-reopen-2");
                using var broker2 = new AutomationBroker(sessions2, automationDirectory: Path.Combine(AppContext.BaseDirectory, "grid-layout-reopen-2"));
                var vm2 = CreateViewModel(sessions2, broker2);
                second = new MainWindow { DataContext = vm2 };
                second.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                var grid2 = (DataGrid)second.FindName("InputGrid");
                var tick2 = FindColumn(grid2, "Tick");
                var jump2 = FindColumn(grid2, "Jump");

                Assert.AreEqual(tick2.DisplayIndex + 1, jump2.DisplayIndex, "Jump column must remain immediately after Tick.");
                Assert.AreEqual(142.0, tick2.Width.Value, 0.01);
                Assert.AreEqual(96.0, jump2.Width.Value, 0.01);
            }
            finally
            {
                if (first != null) { first.DataContext = null; first.Close(); }
                if (second != null) { second.DataContext = null; second.Close(); }
            }
        });
    }

    [TestMethod]
    public void RefreshInputBindingHeadersPreservesUserWidthAndAutoSizesOthers()
    {
        RunIsolatedUiTest((_, _, _) =>
        {
            MainWindow? window = null;
            try
            {
                using var sessions = new SessionRegistry("grid-layout-headers");
                using var broker = new AutomationBroker(sessions, automationDirectory: Path.Combine(AppContext.BaseDirectory, "grid-layout-headers"));
                var vm = CreateViewModel(sessions, broker);
                window = new MainWindow { DataContext = vm };
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                var grid = (DataGrid)window.FindName("InputGrid");
                var attackColumn = FindColumn(grid, "Attack");
                var jumpColumn = FindColumn(grid, "Jump");

                attackColumn.Width = new DataGridLength(110);
                var initialJumpWidth = jumpColumn.Width.Value;

                var bindingUpdate = typeof(MainViewModel).GetMethod("UpdateInputBindingLabels",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                bindingUpdate.Invoke(vm, new object[]
                {
                    new Dictionary<string, string>
                    {
                        ["inputBinding.Attack"] = "J",
                        ["inputBinding.Jump"] = "RightControl"
                    }
                });
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                Assert.AreEqual(110.0, attackColumn.Width.Value, 0.01,
                    "User-customized checkbox column width must not be overwritten by binding label updates.");
                Assert.AreNotEqual(initialJumpWidth, jumpColumn.Width.Value,
                    "Unmodified checkbox columns should still auto-resize when binding labels change.");
                var autoWidthAfterBinding = jumpColumn.Width.Value;

                UiText.Current.LanguageIndex = 1;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                Assert.AreEqual(110.0, attackColumn.Width.Value, 0.01,
                    "User-customized checkbox column width must survive language switches.");
                Assert.AreEqual(autoWidthAfterBinding, jumpColumn.Width.Value, 0.01);
            }
            finally
            {
                if (window != null) { window.DataContext = null; window.Close(); }
            }
        });
    }

    [TestMethod]
    public void CustomKeyColumnOrderAndWidthSurviveRemovalReaddAndWindowReopen()
    {
        RunIsolatedUiTest((layoutPath, _, _) =>
        {
            MainWindow? first = null;
            MainWindow? second = null;
            try
            {
                using var sessions1 = new SessionRegistry("grid-layout-custom-1");
                using var broker1 = new AutomationBroker(sessions1, automationDirectory: Path.Combine(AppContext.BaseDirectory, "grid-layout-custom-1"));
                var vm1 = CreateViewModel(sessions1, broker1);
                first = new MainWindow { DataContext = vm1 };
                first.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                var grid1 = (DataGrid)first.FindName("InputGrid");
                vm1.SelectedCustomKey = 282;
                vm1.AddCustomKeyCommand.Execute(null);
                first.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                var tick1 = FindColumn(grid1, "Tick");
                var custom1 = FindColumn(grid1, "Key:282");
                custom1.DisplayIndex = tick1.DisplayIndex + 1;
                RaiseColumnReordered(grid1, custom1);
                custom1.Width = new DataGridLength(128);

                // Removing and re-adding the custom key column must restore both saved width and order.
                vm1.RemoveCustomKeyCommand.Execute(null);
                first.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Assert.IsFalse(grid1.Columns.Any(c => InputGridLayoutSettings.GetColumnKey(c) == "Key:282"));

                // Reordering another column while Key:282 is absent must retain Key:282 in ColumnOrder.
                var jump1 = FindColumn(grid1, "Jump");
                jump1.DisplayIndex = tick1.DisplayIndex + 1;
                RaiseColumnReordered(grid1, jump1);

                vm1.AddCustomKeyCommand.Execute(null);
                first.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var readded = FindColumn(grid1, "Key:282");
                Assert.AreEqual(128.0, readded.Width.Value, 0.01);

                // Move Key:282 right after Tick again, then reopen in a fresh MainWindow.
                readded.DisplayIndex = tick1.DisplayIndex + 1;
                RaiseColumnReordered(grid1, readded);
                var expectedMovie = vm1.MovieText;

                first.DataContext = null;
                first.Close();
                first = null;

                var savedLayout = InputGridLayoutSettings.Load(layoutPath);
                CollectionAssert.Contains(savedLayout.ColumnOrder, "Key:282");
                Assert.AreEqual(128.0, savedLayout.ColumnWidths["Key:282"], 0.01);

                using var sessions2 = new SessionRegistry("grid-layout-custom-2");
                using var broker2 = new AutomationBroker(sessions2, automationDirectory: Path.Combine(AppContext.BaseDirectory, "grid-layout-custom-2"));
                var vm2 = CreateViewModel(sessions2, broker2, expectedMovie);
                second = new MainWindow { DataContext = vm2 };
                second.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                var grid2 = (DataGrid)second.FindName("InputGrid");
                var tick2 = FindColumn(grid2, "Tick");
                var custom2 = FindColumn(grid2, "Key:282");
                Assert.AreEqual(128.0, custom2.Width.Value, 0.01);
                Assert.AreEqual(tick2.DisplayIndex + 1, custom2.DisplayIndex);
            }
            finally
            {
                if (first != null) { first.DataContext = null; first.Close(); }
                if (second != null) { second.DataContext = null; second.Close(); }
            }
        });
    }

    private static MainViewModel CreateViewModel(SessionRegistry sessions, AutomationBroker broker, string? movieText = null)
    {
        var vm = new MainViewModel(sessions, new MovieEditorService(),
            new CapabilityBroker(), new NativeHostLauncher(AppContext.BaseDirectory), broker);
        if (movieText == null)
        {
            var doc = new MovieV2Document("grid-layout-test",
                new MovieV2Header("game", "api", "mod",
                    MovieProtocolV2.NativeProfileId, MovieProtocolV2.ActionSchemaId, false, "none", 0, 0),
                new[]
                {
                    new NativeFrameRun(10, Array.Empty<GameInputSample>(), new MovieSourceSpan("grid-layout-test", 1, 1, 1))
                });
            movieText = new MovieV2Codec().WriteCanonical(doc);
        }
        vm.MovieText = movieText;
        vm.RefreshGridCommand.Execute(null);
        return vm;
    }

    private static DataGridColumn FindColumn(DataGrid grid, string key) =>
        grid.Columns.Single(c => InputGridLayoutSettings.GetColumnKey(c) == key);

    private static void RaiseColumnReordered(DataGrid grid, DataGridColumn column)
    {
        var method = typeof(DataGrid).GetMethod("OnColumnReordered", BindingFlags.Instance | BindingFlags.NonPublic)!;
        method.Invoke(grid, new object[] { new DataGridColumnEventArgs(column) });
    }

    private static void RunIsolatedUiTest(Action<string, string, int> body)
    {
        var originalGridLayoutPath = InputGridLayoutSettings.SettingPathOverride;
        var gridLayoutTestPath = Path.Combine(AppContext.BaseDirectory, "grid-layout-test-" + Guid.NewGuid().ToString("N") + ".json");
        InputGridLayoutSettings.SettingPathOverride = gridLayoutTestPath;

        var infoPathProperty = typeof(MainViewModel).GetProperty("InfoOverlaySettingPathOverride",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var originalInfoPath = infoPathProperty.GetValue(null);
        var infoTestPath = Path.Combine(AppContext.BaseDirectory, "info-grid-test-" + Guid.NewGuid().ToString("N") + ".json");
        infoPathProperty.SetValue(null, infoTestPath);

        var languagePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HollowKnightTAS", "studio-language.txt");
        var originalLanguage = File.Exists(languagePath) ? File.ReadAllBytes(languagePath) : null;
        var originalLanguageIndex = UiText.Current.LanguageIndex;

        try
        {
            WpfTestApplication.Run(() =>
            {
                try
                {
                    UiText.Current.LanguageIndex = 0;
                    body(gridLayoutTestPath, infoTestPath, originalLanguageIndex);
                }
                finally
                {
                    UiText.Current.LanguageIndex = originalLanguageIndex;
                    if (originalLanguage == null) File.Delete(languagePath);
                    else File.WriteAllBytes(languagePath, originalLanguage);
                }
            }, TimeSpan.FromSeconds(30), loadStudioTheme: true);
        }
        finally
        {
            infoPathProperty.SetValue(null, originalInfoPath);
            File.Delete(infoTestPath);
            File.Delete(infoTestPath + ".new");
            InputGridLayoutSettings.SettingPathOverride = originalGridLayoutPath;
            File.Delete(gridLayoutTestPath);
            File.Delete(gridLayoutTestPath + ".new");
        }
    }
}
