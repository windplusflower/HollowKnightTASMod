using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Movie;

namespace HollowKnightTAS.Companion
{
    public sealed class WarpWindow : Window
    {
        private sealed class GateChoice
        {
            public GateChoice(string gateName, string label)
            {
                GateName = gateName;
                Label = label;
            }

            public string GateName { get; }
            public string Label { get; }
        }

        public WarpWindow(MainViewModel vm, long frame, FrameWarp? warp)
        {
            Title = UiText.T("设置当前帧传送 (Warp)") + " · " + frame;
            Width = 620;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var panel = new StackPanel { Margin = new Thickness(18) };
            panel.Children.Add(new TextBlock
            {
                Text = UiText.T("在此帧开始前走 S0 切场景传送到指定房间。房间名留空并点确定可清除传送。"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            panel.Children.Add(new TextBlock
            {
                Text = UiText.T("按区域筛选或搜索全部房间（支持房间名 / 中文名 / 门名）："),
                Margin = new Thickness(0, 0, 0, 4)
            });

            var filterGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var allAreasLabel = UiText.T("全部区域");
            var areaItems = new List<string> { allAreasLabel };
            areaItems.AddRange(HollowKnightRoomCatalog.Areas);
            var areaCombo = new ComboBox
            {
                ItemsSource = areaItems,
                SelectedIndex = 0
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(areaCombo, "HktasStudio.WarpAreaFilter");
            Grid.SetColumn(areaCombo, 0);
            filterGrid.Children.Add(areaCombo);

            var searchInput = new TextBox();
            System.Windows.Automation.AutomationProperties.SetAutomationId(searchInput, "HktasStudio.WarpSearch");
            Grid.SetColumn(searchInput, 2);
            filterGrid.Children.Add(searchInput);

            var countLabel = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.8
            };
            Grid.SetColumn(countLabel, 4);
            filterGrid.Children.Add(countLabel);
            panel.Children.Add(filterGrid);

            var roomList = new ListBox
            {
                Height = 165,
                DisplayMemberPath = nameof(RoomCatalogEntry.Summary),
                Margin = new Thickness(0, 0, 0, 8)
            };
            VirtualizingPanel.SetIsVirtualizing(roomList, true);
            System.Windows.Automation.AutomationProperties.SetAutomationId(roomList, "HktasStudio.WarpRoomList");
            panel.Children.Add(roomList);

            panel.Children.Add(new TextBlock { Text = UiText.T("目标房间名 (SceneName)："), Margin = new Thickness(0, 0, 0, 4) });
            var sceneInput = new TextBox
            {
                Text = warp?.SceneName ?? "",
                MaxLength = FrameWarp.MaxIdentifierLength,
                Margin = new Thickness(0, 0, 0, 8)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(sceneInput, "HktasStudio.WarpScene");
            panel.Children.Add(sceneInput);

            panel.Children.Add(new TextBlock
            {
                Text = UiText.T("该房间可用入口门（单击填入，支持全部真实门）："),
                Margin = new Thickness(0, 0, 0, 4)
            });

            var gateList = new ListBox
            {
                Height = 125,
                DisplayMemberPath = nameof(GateChoice.Label),
                Margin = new Thickness(0, 0, 0, 6)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(gateList, "HktasStudio.WarpGateList");
            panel.Children.Add(gateList);

            var gateNote = new TextBlock
            {
                Opacity = 0.8,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            };
            panel.Children.Add(gateNote);

            panel.Children.Add(new TextBlock { Text = UiText.T("入口门名 (EntryGateName，可选)："), Margin = new Thickness(0, 0, 0, 4) });
            var gateInput = new TextBox
            {
                Text = warp?.EntryGateName ?? "",
                MaxLength = FrameWarp.MaxIdentifierLength,
                Margin = new Thickness(0, 0, 0, 6)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(gateInput, "HktasStudio.WarpGate");
            panel.Children.Add(gateInput);

            var error = new TextBlock { Margin = new Thickness(0, 2, 0, 8), TextWrapping = TextWrapping.Wrap };
            System.Windows.Automation.AutomationProperties.SetAutomationId(error, "HktasStudio.WarpError");
            panel.Children.Add(error);

            var syncRoomSelection = false;
            var syncGateSelection = false;

            void RefreshRoomFilter(string? preferScene = null)
            {
                var selectedArea = areaCombo.SelectedIndex > 0 ? areaCombo.SelectedItem as string : null;
                var results = HollowKnightRoomCatalog.Search(searchInput.Text, selectedArea);
                roomList.ItemsSource = results;
                countLabel.Text = $"{results.Count} / {HollowKnightRoomCatalog.Entries.Count}";
                if (!string.IsNullOrWhiteSpace(preferScene))
                {
                    var match = results.FirstOrDefault(r => string.Equals(r.SceneName, preferScene, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                    {
                        syncRoomSelection = true;
                        roomList.SelectedItem = match;
                        roomList.ScrollIntoView(match);
                        syncRoomSelection = false;
                    }
                }
            }

            void RefreshGateList(string? sceneName, string? currentGate)
            {
                var entry = HollowKnightRoomCatalog.FindByScene(sceneName);
                var choices = new List<GateChoice>
                {
                    new GateChoice("", UiText.T("（留空：自动选择该房间首个有效门）"))
                };
                if (entry != null)
                {
                    foreach (var gate in entry.Gates)
                        choices.Add(new GateChoice(gate.Name, gate.DisplayText));
                    gateNote.Text = "";
                    gateNote.Visibility = Visibility.Collapsed;
                }
                else if (!string.IsNullOrWhiteSpace(sceneName))
                {
                    gateNote.Text = UiText.T("未在内置目录中找到该房间，可手动输入门名或留空自动选择。");
                    gateNote.Visibility = Visibility.Visible;
                }
                else
                {
                    gateNote.Text = "";
                    gateNote.Visibility = Visibility.Collapsed;
                }

                syncGateSelection = true;
                gateList.ItemsSource = choices;
                var trimmedGate = currentGate?.Trim() ?? "";
                var matched = string.IsNullOrEmpty(trimmedGate)
                    ? choices[0]
                    : choices.FirstOrDefault(c => string.Equals(c.GateName, trimmedGate, StringComparison.OrdinalIgnoreCase));
                gateList.SelectedItem = matched;
                if (matched != null) gateList.ScrollIntoView(matched);
                syncGateSelection = false;
            }

            areaCombo.SelectionChanged += (_, _) => RefreshRoomFilter(sceneInput.Text);
            searchInput.TextChanged += (_, _) => RefreshRoomFilter(sceneInput.Text);

            roomList.SelectionChanged += (_, _) =>
            {
                if (syncRoomSelection || roomList.SelectedItem is not RoomCatalogEntry selected) return;
                sceneInput.Text = selected.SceneName;
                RefreshGateList(selected.SceneName, gateInput.Text);
            };

            sceneInput.TextChanged += (_, _) =>
            {
                RefreshGateList(sceneInput.Text, gateInput.Text);
            };

            gateList.SelectionChanged += (_, _) =>
            {
                if (syncGateSelection || gateList.SelectedItem is not GateChoice choice) return;
                gateInput.Text = choice.GateName;
            };

            gateInput.TextChanged += (_, _) =>
            {
                if (gateList.ItemsSource is not IEnumerable<GateChoice> choices) return;
                var trimmed = gateInput.Text.Trim();
                var matched = string.IsNullOrEmpty(trimmed)
                    ? choices.FirstOrDefault()
                    : choices.FirstOrDefault(c => string.Equals(c.GateName, trimmed, StringComparison.OrdinalIgnoreCase));
                syncGateSelection = true;
                gateList.SelectedItem = matched;
                syncGateSelection = false;
            };

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = new Button { Content = UiText.T("确定"), IsDefault = true };
            ok.Click += (_, _) =>
            {
                if (!vm.TrySetGridWarp(frame, sceneInput.Text, gateInput.Text))
                {
                    error.Text = UiText.T(vm.GridStatus);
                    return;
                }
                DialogResult = true;
            };
            var clear = new Button { Content = UiText.T("清除传送") };
            clear.Click += (_, _) =>
            {
                sceneInput.Clear();
                gateInput.Clear();
                sceneInput.Focus();
            };
            buttons.Children.Add(clear);
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = UiText.T("取消"), IsCancel = true });
            panel.Children.Add(buttons);
            Content = panel;

            RefreshRoomFilter(warp?.SceneName);
            RefreshGateList(warp?.SceneName, warp?.EntryGateName);
            Loaded += (_, _) => { searchInput.Focus(); };
        }
    }
}
