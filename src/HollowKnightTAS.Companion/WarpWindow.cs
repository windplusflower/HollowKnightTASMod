using System.Windows;
using System.Windows.Controls;
using HollowKnightTAS.Companion.Services;
using HollowKnightTAS.Companion.ViewModels;
using HollowKnightTAS.Core.Movie;

namespace HollowKnightTAS.Companion
{
    public sealed class WarpWindow : Window
    {
        public WarpWindow(MainViewModel vm, long frame, FrameWarp? warp)
        {
            Title = UiText.T("设置当前帧传送 (Warp)") + " · " + frame;
            Width = 560;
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

            panel.Children.Add(new TextBlock { Text = UiText.T("搜索常用房间："), Margin = new Thickness(0, 0, 0, 4) });
            var searchInput = new TextBox { Margin = new Thickness(0, 0, 0, 6) };
            System.Windows.Automation.AutomationProperties.SetAutomationId(searchInput, "HktasStudio.WarpSearch");
            panel.Children.Add(searchInput);

            var roomList = new ListBox
            {
                Height = 140,
                DisplayMemberPath = nameof(RoomCatalogEntry.Summary),
                ItemsSource = HollowKnightRoomCatalog.Entries,
                Margin = new Thickness(0, 0, 0, 8)
            };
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

            panel.Children.Add(new TextBlock { Text = UiText.T("入口门名 (EntryGateName，可选)："), Margin = new Thickness(0, 0, 0, 4) });
            var gateInput = new TextBox
            {
                Text = warp?.EntryGateName ?? "",
                MaxLength = FrameWarp.MaxIdentifierLength,
                Margin = new Thickness(0, 0, 0, 4)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(gateInput, "HktasStudio.WarpGate");
            panel.Children.Add(gateInput);

            var gatesPanel = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
            panel.Children.Add(gatesPanel);

            panel.Children.Add(new TextBlock
            {
                Text = UiText.T("入口门留空时将自动落到目标房间的第一个有效入口门。"),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
                Margin = new Thickness(0, 0, 0, 6)
            });

            var error = new TextBlock { Margin = new Thickness(0, 2, 0, 8), TextWrapping = TextWrapping.Wrap };
            System.Windows.Automation.AutomationProperties.SetAutomationId(error, "HktasStudio.WarpError");
            panel.Children.Add(error);

            void RefreshGateSuggestions(RoomCatalogEntry? entry)
            {
                gatesPanel.Children.Clear();
                if (entry == null || entry.CommonGates.Count == 0) return;
                gatesPanel.Children.Add(new TextBlock
                {
                    Text = UiText.T("常用门："),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 4)
                });
                foreach (var gate in entry.CommonGates)
                {
                    var chip = new Button
                    {
                        Content = gate,
                        Padding = new Thickness(8, 2, 8, 2),
                        Margin = new Thickness(0, 0, 6, 4)
                    };
                    chip.Click += (_, _) => gateInput.Text = gate;
                    gatesPanel.Children.Add(chip);
                }
            }

            searchInput.TextChanged += (_, _) =>
            {
                roomList.ItemsSource = HollowKnightRoomCatalog.Search(searchInput.Text);
            };
            roomList.SelectionChanged += (_, _) =>
            {
                if (roomList.SelectedItem is not RoomCatalogEntry selected) return;
                sceneInput.Text = selected.SceneName;
                RefreshGateSuggestions(selected);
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
                gatesPanel.Children.Clear();
                sceneInput.Focus();
            };
            buttons.Children.Add(clear);
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = UiText.T("取消"), IsCancel = true });
            panel.Children.Add(buttons);
            Content = panel;
            Loaded += (_, _) => { sceneInput.Focus(); sceneInput.SelectAll(); };
        }
    }
}
