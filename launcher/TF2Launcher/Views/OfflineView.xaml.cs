using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class OfflineView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private bool _busy;

        public OfflineView()
        {
            InitializeComponent();
            _context.StatusChanged += Context_StatusChanged;
        }

        public void OnActivated()
        {
            _ = RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            await _context.RefreshStatusAsync();
            UpdateStatus(_context.Status);
        }

        private void Context_StatusChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() => UpdateStatus(_context.Status));
        }

        private void UpdateStatus(GameStatus status)
        {
            StateValueText.Text = status.GameFound ? status.GameLabelWithRunning() : "未找到游戏";
            VersionValueText.Text = status.GameFound ? status.GameVersion : "未检测";
            ModsValueText.Text = status.OfflineMods.ToString();
            BackupsValueText.Text = status.HasBackups ? "完整" : "缺失";
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            _ = RefreshAsync();
        }

        private async void StartOffline_Click(object sender, RoutedEventArgs e)
        {
            await RunModeAsync("Offline", false);
        }

        private async void StartManual_Click(object sender, RoutedEventArgs e)
        {
            await RunModeAsync("Manual", false);
        }

        private async void StartOfficial_Click(object sender, RoutedEventArgs e)
        {
            await RunModeAsync("Official", false);
        }

        private async void SwitchOfficialOnly_Click(object sender, RoutedEventArgs e)
        {
            await RunModeAsync("Official", true);
        }

        private async Task RunModeAsync(string mode, bool noLaunch)
        {
            if (_busy)
            {
                return;
            }
            if (!_context.Status.GameFound)
            {
                MessageBox.Show("没有找到 Titanfall 2，请先在设置中选择游戏目录。", "TF2 Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _busy = true;
            SetButtonsEnabled(false);
            BusyText.Text = noLaunch ? "正在切换文件..." : "正在启动，请稍候...";
            OutputBox.Text = "正在执行：Switch-TF2Mode.ps1 -Mode " + mode + (noLaunch ? " -NoLaunch" : "");

            try
            {
                CommandResult result = await _context.Game.RunModeAsync(_context.GamePath, mode, noLaunch);
                OutputBox.Text = result.Output;
                BusyText.Text = result.Success ? "操作完成。" : "操作失败，请查看输出。";
                if (!result.Success)
                {
                    MessageBox.Show(result.Output, "模式切换失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                OutputBox.Text = ex.Message;
                BusyText.Text = "操作失败。";
                MessageBox.Show(ex.Message, "模式切换失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                SetButtonsEnabled(true);
                await _context.RefreshStatusAsync();
            }
        }

        private void SetButtonsEnabled(bool enabled)
        {
            OfflineButton.IsEnabled = enabled;
            ManualButton.IsEnabled = enabled;
            OfficialButton.IsEnabled = enabled;
            SwitchOfficialOnlyButton.IsEnabled = enabled;
        }
    }
}
