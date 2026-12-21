using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class HomeView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private bool _busy;

        public HomeView()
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
            ModeValueText.Text = status.GameFound ? status.ModeLabel : "未找到";
            NorthstarValueText.Text = status.NorthstarFound ? status.NorthstarVersion : "未安装";
            PluginValueText.Text = status.PluginFound ? status.PluginLabel : "未安装";
            PatchValueText.Text = status.OfflinePackageFound
                ? (status.OfflineMods > 0 ? $"{status.OfflineMods} 个模组" : "已安装")
                : "未安装";

            GameInfoPathText.Text = string.IsNullOrWhiteSpace(status.GamePath) ? "未检测" : status.GamePath;
            GameInfoVersionText.Text = status.GameFound ? status.GameVersion : "未检测";
            GameInfoModeText.Text = status.GameLabelWithRunning();
            GameInfoOfflineModsText.Text = status.OfflineMods > 0 ? $"{status.OfflineMods} 个" : "0";
            GameInfoBackupsText.Text = status.HasBackups ? "原始文件备份完整" : "缺少备份";

            HeroStatusText.Text = !status.GameFound
                ? "没有找到游戏，请到设置中选择安装目录。"
                : (status.GameRunning ? "游戏正在运行。" : "准备就绪，选择一种模式开始。");
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await RefreshAsync();
        }

        private async void LaunchOffline_Click(object sender, RoutedEventArgs e)
        {
            await LaunchModeAsync("Offline");
        }

        private async void LaunchManual_Click(object sender, RoutedEventArgs e)
        {
            await LaunchModeAsync("Manual");
        }

        private async void LaunchOfficial_Click(object sender, RoutedEventArgs e)
        {
            await LaunchModeAsync("Official");
        }

        private async Task LaunchModeAsync(string mode)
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
            HeroLaunchButton.IsEnabled = false;
            HeroManualButton.IsEnabled = false;
            HeroOfficialButton.IsEnabled = false;
            HeroStatusText.Text = "正在启动，请稍候...";

            try
            {
                CommandResult result = await _context.Game.RunModeAsync(_context.GamePath, mode);
                if (!result.Success)
                {
                    HeroStatusText.Text = "启动失败。";
                    MessageBox.Show(result.Output, "启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                else
                {
                    HeroStatusText.Text = "启动请求已发送。";
                }
            }
            catch (Exception ex)
            {
                HeroStatusText.Text = "启动失败。";
                MessageBox.Show(ex.Message, "启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                HeroLaunchButton.IsEnabled = true;
                HeroManualButton.IsEnabled = true;
                HeroOfficialButton.IsEnabled = true;
                await _context.RefreshStatusAsync();
            }
        }

        private void OpenOffline_Click(object sender, RoutedEventArgs e)
        {
            (Window.GetWindow(this) as MainWindow)?.Navigate("offline");
        }

        private void OpenServers_Click(object sender, RoutedEventArgs e)
        {
            (Window.GetWindow(this) as MainWindow)?.Navigate("servers");
        }

        private void OpenMods_Click(object sender, RoutedEventArgs e)
        {
            (Window.GetWindow(this) as MainWindow)?.Navigate("mods");
        }

        private void OpenBackups_Click(object sender, RoutedEventArgs e)
        {
            (Window.GetWindow(this) as MainWindow)?.Navigate("backups");
        }

        private void OpenUpdate_Click(object sender, RoutedEventArgs e)
        {
            (Window.GetWindow(this) as MainWindow)?.Navigate("update");
        }

        private void OpenGameFolder_Click(object sender, RoutedEventArgs e)
        {
            if (!_context.Status.GameFound)
            {
                return;
            }
            _context.Game.OpenFolder(_context.GamePath);
        }

        private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
        {
            if (!_context.Status.GameFound)
            {
                return;
            }
            _context.Game.OpenFolder(_context.GamePath, @"R2Northstar\logs");
        }
    }

    internal static class GameStatusUiExtensions
    {
        public static string GameLabelWithRunning(this GameStatus status)
        {
            if (!status.GameFound)
            {
                return "未找到游戏";
            }
            string label = string.IsNullOrWhiteSpace(status.ModeLabel) ? "未知" : status.ModeLabel;
            return status.GameRunning ? label + "（运行中）" : label;
        }
    }
}
