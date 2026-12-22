using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Threading;

namespace PocketEQ
{
    internal sealed class TrayPanel
    {
        readonly Presenter shell;
        internal readonly Window View;
        readonly Button[] slots = new Button[3];
        readonly TextBlock device, notice;
        readonly Panel panel;
        readonly Border frame;
        readonly Button boot;
        readonly DispatcherTimer refresh = new DispatcherTimer();
        string visibleKey;
        Skin activeSkin;
        internal TrayPanel(Presenter presenter)
        {
            shell = presenter;
            View = new Window
            {
                Width = 308,
                Height = 374,
                Title = Product.Name + " · 托盘",
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                UseLayoutRounding = true,
                ShowActivated = true,
                FontSize = 13
            };
            View.SetResourceReference(Window.FontFamilyProperty, "UiFont");
            View.Resources.MergedDictionaries.Add(shell.W.Resources.MergedDictionaries[0]);
            TextOptions.SetTextFormattingMode(View, TextFormattingMode.Display);
            frame = new Border
            {
                Margin = new Thickness(8),
                Padding = new Thickness(10, 9, 10, 9),
                BorderThickness = new Thickness(1)
            };
            frame.SetResourceReference(Border.BackgroundProperty, "Surface");
            frame.SetResourceReference(Border.BorderBrushProperty, "Border");
            frame.SetResourceReference(Border.CornerRadiusProperty, "CardRadius");
            frame.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 11,
                ShadowDepth = 2,
                Direction = 270,
                Opacity = .24,
                Color = Color.FromRgb(10, 30, 65)
            };
            View.Content = frame;
            panel = new StackPanel();
            frame.Child = panel;
            var head = new DockPanel
            {
                Margin = new Thickness(6, 1, 5, 8),
                Height = 28
            };
            device = Components.Line("检测中", "Accent", 12, true);
            DockPanel.SetDock(device, Dock.Right);
            head.Children.Add(device);
            head.Children.Add(Components.Line(Product.Name, "Text", 15, true));
            panel.Children.Add(head);
            for (int i = 1; i <= 3; i++)
            {
                int id = i;
                var b = shell.ui.Preset(i, false, () => shell.QuickSwitch(id, visibleKey), panel);
                b.Height = 37;
                b.FontSize = 13;
                slots[i - 1] = b;
            }

            notice = Components.Line("", "Warn", 11.5);
            notice.Margin = new Thickness(5, 6, 5, 0);
            panel.Children.Add(notice);
            panel.Children.Add(Components.Divider(9, 9));
            panel.Children.Add(Components.ShareButtons(() => Navigate(Page.Share), () => Navigate(Page.Receive)));
            var row = (DockPanel)Components.SwitchRow("开机启动", false, shell.ToggleStartup);
            boot = (Button)row.Children[0];
            row.Margin = new Thickness(6, 4, 1, 0);
            panel.Children.Add(row);
            panel.Children.Add(Components.Divider(3, 5));
            var restore = Components.ActionButton("打开控件", () =>
            {
                Dismiss();
                shell.Show();
            }, "Base", Components.GearIcon);
            restore.Height = 32;
            var exit = Components.ActionButton("退出", () =>
            {
                Dismiss();
                shell.Quit();
            }, "Base", Components.CloseIcon);
            exit.Height = 32;
            exit.HorizontalContentAlignment = HorizontalAlignment.Right;
            panel.Children.Add(Components.Pair(restore, exit, 0));
            shell.StateUpdated += () =>
            {
                if (View.IsVisible)
                    Update();
            };
            View.Deactivated += (s, e) => Dismiss();
            View.Closed += (s, e) => refresh.Stop();
            View.PreviewKeyDown += HandleKeys;
            refresh.Interval = TimeSpan.FromMilliseconds(2100);
            refresh.Tick += (s, e) =>
            {
                if (!shell.W.IsVisible)
                    shell.Refresh();
            };
            Update();
        }

        internal void Update()
        {
            var snap = shell.DeviceState;
            if (activeSkin != shell.Appearance)
            {
                activeSkin = shell.Appearance;
                foreach (var pair in activeSkin.Values)
                    View.Resources[pair.Key] = pair.Value;
            }

            visibleKey = snap.Key;
            string status = snap.Active >= 1 && snap.Active <= 3 ? "EQ" + snap.Active : snap.Active == 0 ? "PEQ 关" : "其他";
            device.Text = snap.Connected ? "DX1 II  ·  " + (snap.Found.Count > 1 ? snap.Unit.ShortID + "  ·  " : "") + status : snap.Choose ? "选择设备" : "未连接";
            for (int i = 1; i <= 3; i++)
                shell.ui.ShowPreset(slots[i - 1], i, shell.Preferences.Name(snap.Key, i), false, snap.Active == i, shell.CanSwitch);
            Components.Select(boot, shell.Boot.Enabled);
            AutomationProperties.SetHelpText(boot, shell.Boot.Enabled ? "已开启" : "已关闭");
            notice.Text = snap.Choose ? "请打开控件选择设备" : !string.IsNullOrEmpty(shell.Boot.Error) ? shell.Boot.Error : snap.Error;
            notice.Visibility = string.IsNullOrEmpty(notice.Text) ? Visibility.Collapsed : Visibility.Visible;
            panel.Measure(new Size(270, double.PositiveInfinity));
            View.Height = 39 + Math.Ceiling(panel.DesiredSize.Height);
        }

        void HandleKeys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Dismiss();
                e.Handled = true;
                return;
            }

            if (Keyboard.Modifiers != ModifierKeys.None || e.IsRepeat)
                return;
            int slot = e.Key >= Key.D1 && e.Key <= Key.D3 ? e.Key - Key.D0 : e.Key >= Key.NumPad1 && e.Key <= Key.NumPad3 ? e.Key - Key.NumPad0 : 0;
            if (slot > 0)
            {
                shell.QuickSwitch(slot, visibleKey);
                e.Handled = true;
            }
        }

        void Navigate(Page p)
        {
            Dismiss();
            shell.OpenPage(p);
        }

        internal void Show()
        {
            Update();
            if (!View.IsVisible)
                View.Show();
            View.Activate();
            View.UpdateLayout();
            refresh.Start();
            shell.Refresh();
        }

        internal void Dismiss()
        {
            refresh.Stop();
            if (View.IsVisible)
                View.Hide();
        }
    }
}
