using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TF2Launcher.Services;
using TF2Launcher.Views;

namespace TF2Launcher
{
    public partial class MainWindow : Window
    {
        private readonly Dictionary<string, UserControl> _pages;

        public MainWindow()
        {
            InitializeComponent();

            _pages = new Dictionary<string, UserControl>
            {
                ["home"] = new HomeView(),
                ["offline"] = new OfflineView(),
                ["servers"] = new ServersView(),
                ["mods"] = new ModsView(),
                ["backups"] = new BackupsView(),
                ["logs"] = new LogsView(),
                ["settings"] = new SettingsView(),
                ["update"] = new UpdateView(),
                ["version"] = new VersionView(),
                ["feedback"] = new FeedbackView()
            };

            LauncherContext.Current.StatusChanged += Context_StatusChanged;
            StateChanged += MainWindow_StateChanged;
            Loaded += MainWindow_Loaded;
            HomeRadio.IsChecked = true;
        }

        public void Navigate(string key)
        {
            ShowPage(key);
        }

        private void ShowPage(string key)
        {
            if (!_pages.TryGetValue(key, out UserControl? page))
            {
                return;
            }

            PageHost.Content = page;
            if (page is IRefreshable refreshable)
            {
                refreshable.OnActivated();
            }
        }

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radio && radio.Tag is string key)
            {
                ShowPage(key);
            }
        }

        private void Context_StatusChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(UpdateTitleStatus);
        }

        private void UpdateTitleStatus()
        {
            var status = LauncherContext.Current.Status;
            if (!status.GameFound)
            {
                TitleStatusText.Text = "未找到游戏";
                TitleStatusDot.Fill = (Brush)FindResource("WarningBrush");
            }
            else if (status.GameRunning)
            {
                TitleStatusText.Text = "游戏运行中";
                TitleStatusDot.Fill = (Brush)FindResource("SuccessBrush");
            }
            else
            {
                TitleStatusText.Text = string.IsNullOrWhiteSpace(status.ModeLabel) ? "已检测" : status.ModeLabel;
                TitleStatusDot.Fill = (Brush)FindResource("AccentBrush");
            }
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject source && FindAncestor<Button>(source) != null)
            {
                return;
            }

            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }

            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try
                {
                    DragMove();
                }
                catch
                {
                    // Dragging can fail while the window state is changing.
                }
            }
        }

        private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T result)
                {
                    return result;
                }
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            MaxButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var update = await LauncherContext.Current.Releases.GetLauncherUpdateInfoAsync();
                if (update.UpdateAvailable)
                {
                    UpdateNavLabel.Text = "更新  ●";
                    UpdateNavLabel.Foreground = (Brush)FindResource("AccentBrush");
                }
            }
            catch
            {
                // Automatic update checks are silent when offline.
            }
        }

        private void MinButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MaxButton_Click(object sender, RoutedEventArgs e)
        {
            ToggleMaximize();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                int dark = 1;
                _ = DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
                int corner = 2;
                _ = DwmSetWindowAttribute(handle, 33, ref corner, sizeof(int));
            }
            catch
            {
                // Visual refinements are optional.
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
