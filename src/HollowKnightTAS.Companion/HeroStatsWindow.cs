using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Movie;

namespace HollowKnightTAS.Companion
{
    public sealed class HeroStatsWindow : Window
    {
        public HeroStatsWindow(MainViewModel vm, long frame, FrameHeroStats? stats)
        {
            Title = UiText.T("修改当前帧小骑士属性") + " · " + frame;
            Width = 490;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var panel = new StackPanel { Margin = new Thickness(18) };
            panel.Children.Add(new TextBlock
            {
                Text = UiText.T("在此帧开始前修改小骑士资源并刷新 HUD。留空字段表示不修改；全部留空并确定可清除。"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBox AddTextRow(string labelKey, string automationId, int? initialValue)
            {
                var rowIndex = grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var label = new TextBlock
                {
                    Text = UiText.T(labelKey),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                Grid.SetRow(label, rowIndex);
                Grid.SetColumn(label, 0);
                grid.Children.Add(label);

                var box = new TextBox
                {
                    Text = initialValue?.ToString(CultureInfo.InvariantCulture) ?? "",
                    MaxLength = 12,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                System.Windows.Automation.AutomationProperties.SetAutomationId(box, automationId);
                Grid.SetRow(box, rowIndex);
                Grid.SetColumn(box, 2);
                grid.Children.Add(box);
                return box;
            }

            var healthBox = AddTextRow("血量 (1–11)：", "HktasStudio.HeroStatsHealth", stats?.Health);
            var maxHealthBox = AddTextRow("血量上限 (1–11)：", "HktasStudio.HeroStatsMaxHealth", stats?.MaxHealth);
            var healthBlueBox = AddTextRow("蓝血 (0–50)：", "HktasStudio.HeroStatsHealthBlue", stats?.HealthBlue);
            var mpChargeBox = AddTextRow("主魂量 (0–99)：", "HktasStudio.HeroStatsMpCharge", stats?.MpCharge);
            var mpReserveBox = AddTextRow("备用魂量 (0–99)：", "HktasStudio.HeroStatsMpReserve", stats?.MpReserve);

            var reserveMaxRowIndex = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var reserveMaxLabel = new TextBlock
            {
                Text = UiText.T("备用魂槽上限："),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(reserveMaxLabel, reserveMaxRowIndex);
            Grid.SetColumn(reserveMaxLabel, 0);
            grid.Children.Add(reserveMaxLabel);

            var noChangeLabel = UiText.T("不修改");
            var reserveMaxItems = new[] { noChangeLabel, "0", "33", "66", "99" };
            var reserveMaxCombo = new ComboBox
            {
                ItemsSource = reserveMaxItems,
                SelectedIndex = stats?.MpReserveMax switch
                {
                    0 => 1,
                    33 => 2,
                    66 => 3,
                    99 => 4,
                    _ => 0
                },
                Margin = new Thickness(0, 0, 0, 8)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(reserveMaxCombo, "HktasStudio.HeroStatsMpReserveMax");
            Grid.SetRow(reserveMaxCombo, reserveMaxRowIndex);
            Grid.SetColumn(reserveMaxCombo, 2);
            grid.Children.Add(reserveMaxCombo);

            var geoBox = AddTextRow("吉欧 (0–9999999)：", "HktasStudio.HeroStatsGeo", stats?.Geo);

            panel.Children.Add(grid);

            var error = new TextBlock
            {
                Margin = new Thickness(0, 4, 0, 8),
                TextWrapping = TextWrapping.Wrap
            };
            panel.Children.Add(error);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var clear = new Button { Content = UiText.T("清空全部"), Margin = new Thickness(0, 0, 8, 0) };
            clear.Click += (_, _) =>
            {
                healthBox.Clear();
                maxHealthBox.Clear();
                healthBlueBox.Clear();
                mpChargeBox.Clear();
                mpReserveBox.Clear();
                reserveMaxCombo.SelectedIndex = 0;
                geoBox.Clear();
                error.Text = "";
                healthBox.Focus();
            };

            var ok = new Button { Content = UiText.T("确定"), IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (_, _) =>
            {
                if (!TryParseOptionalInt(healthBox.Text, out var health)
                    || !TryParseOptionalInt(maxHealthBox.Text, out var maxHealth)
                    || !TryParseOptionalInt(healthBlueBox.Text, out var healthBlue)
                    || !TryParseOptionalInt(mpChargeBox.Text, out var mpCharge)
                    || !TryParseOptionalInt(mpReserveBox.Text, out var mpReserve)
                    || !TryParseOptionalInt(geoBox.Text, out var geo))
                {
                    error.Text = UiText.T("所有数值字段必须为整数或留空。");
                    return;
                }

                int? mpReserveMax = reserveMaxCombo.SelectedIndex switch
                {
                    1 => 0,
                    2 => 33,
                    3 => 66,
                    4 => 99,
                    _ => null
                };

                FrameHeroStats? candidate = null;
                if (health.HasValue || maxHealth.HasValue || healthBlue.HasValue
                    || mpCharge.HasValue || mpReserve.HasValue || mpReserveMax.HasValue || geo.HasValue)
                {
                    if (!FrameHeroStats.TryCreate(health, maxHealth, healthBlue, mpCharge, mpReserve, mpReserveMax, geo, out candidate, out var validationError))
                    {
                        error.Text = UiText.T(validationError);
                        return;
                    }
                }

                if (!vm.TrySetGridHeroStats(frame, candidate))
                {
                    error.Text = UiText.T(vm.GridStatus);
                    return;
                }
                DialogResult = true;
            };

            buttons.Children.Add(clear);
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = UiText.T("取消"), IsCancel = true });
            panel.Children.Add(buttons);
            Content = panel;

            Loaded += (_, _) => { healthBox.Focus(); healthBox.SelectAll(); };
        }

        private static bool TryParseOptionalInt(string text, out int? value)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                value = null;
                return true;
            }
            if (int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
            {
                value = parsed;
                return true;
            }
            value = null;
            return false;
        }
    }
}
