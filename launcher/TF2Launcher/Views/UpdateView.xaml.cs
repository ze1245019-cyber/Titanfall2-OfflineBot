using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class UpdateView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private LauncherUpdateInfo? _launcherUpdate;
        private ReleasePackage? _offlinePackage;
        private bool _busy;

        public UpdateView()
        {
            InitializeComponent();
            _context.StatusChanged += Context_StatusChanged;
        }

        public void OnActivated()
        {
            _ = RefreshAllAsync();
        }

        private void Context_StatusChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(UpdateEnvironmentStatus);
        }

        private async Task RefreshAllAsync()
        {
            if (_busy)
            {
                return;
            }

            SetBusy(true, "正在检查更新...");
            try
            {
                await _context.RefreshStatusAsync();
                UpdateEnvironmentStatus();

                try
                {
                    _launcherUpdate = await _context.Releases.GetLauncherUpdateInfoAsync();
                    UpdateLauncherUi();
                }
                catch (Exception ex)
                {
                    _launcherUpdate = null;
                    LauncherUpdateStatusText.Text = "检查启动器更新失败：" + ex.Message;
                    LauncherNotesText.Text = "请检查网络连接后重试。";
                }

                try
                {
                    _offlinePackage = await _context.Releases.GetLatestOfflinePackageAsync();
                    UpdateOfflineReleaseUi();
                }
                catch (Exception ex)
                {
                    _offlinePackage = null;
                    OfflineReleaseText.Text = "检查失败：" + ex.Message;
                }

                SetOperationStatus("检查完成。");
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void UpdateEnvironmentStatus()
        {
            GameStatus status = _context.Status;
            GameInstallStatusText.Text = status.GameFound ? status.GamePath : "未找到游戏，请先到设置中选择目录";
            NorthstarInstallStatusText.Text = status.NorthstarFound
                ? "已安装 " + status.NorthstarVersion
                : "未安装，将自动下载 v1.31.16";
            OfflineInstallStatusText.Text = status.OfflinePackageFound
                ? (status.OfflineMods > 0 ? $"已安装（{status.OfflineMods} 个离线模组）" : "已安装")
                : "未安装，将自动安装";
            RefreshButtons();
        }

        private void UpdateLauncherUi()
        {
            LauncherVersionText.Text = $"当前版本：v{_launcherUpdate?.CurrentVersion ?? "0.2.0"}";
            if (_launcherUpdate == null)
            {
                LauncherUpdateStatusText.Text = "检查失败。";
                LauncherNotesText.Text = "请检查网络连接后重试。";
                return;
            }

            if (_launcherUpdate.UpdateAvailable)
            {
                LauncherUpdateStatusText.Text = $"发现新版本 v{_launcherUpdate.LatestVersion}";
                LauncherNotesText.Text = string.IsNullOrWhiteSpace(_launcherUpdate.Release?.Body)
                    ? "有新版本可用。"
                    : _launcherUpdate.Release!.Body;
                SetOperationStatus($"发现启动器新版本 v{_launcherUpdate.LatestVersion}，可以点击“下载并更新”。");
            }
            else
            {
                Version current = ParseVersion(_launcherUpdate.CurrentVersion);
                Version latest = ParseVersion(_launcherUpdate.LatestVersion);
                LauncherUpdateStatusText.Text = current > latest
                    ? $"当前开发版本 v{_launcherUpdate.CurrentVersion} 高于发布通道 v{_launcherUpdate.LatestVersion}"
                    : $"当前已是最新版本 v{_launcherUpdate.LatestVersion}";
                LauncherNotesText.Text = string.IsNullOrWhiteSpace(_launcherUpdate.Release?.Body)
                    ? "当前没有新的启动器版本。"
                    : _launcherUpdate.Release!.Body;
            }
            RefreshButtons();
        }

        private void UpdateOfflineReleaseUi()
        {
            if (_offlinePackage == null)
            {
                OfflineReleaseText.Text = "未找到离线 Bot 发布包";
                return;
            }

            double mb = _offlinePackage.Asset.Size / (1024.0 * 1024.0);
            OfflineReleaseText.Text = $"v{_offlinePackage.VersionText}  ·  {mb:0.0} MB";
        }

        private void RefreshButtons()
        {
            CheckLauncherButton.IsEnabled = !_busy;
            ApplyLauncherButton.IsEnabled = !_busy && _launcherUpdate?.UpdateAvailable == true;
            InstallOfflineButton.IsEnabled = !_busy && _context.Status.GameFound;
        }

        private void SetBusy(bool busy, string? status = null)
        {
            _busy = busy;
            BusyProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            if (status != null)
            {
                OperationStatusText.Text = status;
            }
            RefreshButtons();
        }

        private void SetOperationStatus(string text)
        {
            Dispatcher.Invoke(() => OperationStatusText.Text = text);
        }

        private static Version ParseVersion(string text)
        {
            return Version.TryParse((text ?? "").Trim().TrimStart('v', 'V'), out Version? version)
                ? new Version(version.Major, version.Minor, Math.Max(0, version.Build))
                : new Version(0, 0, 0);
        }

        private void OpenReleases_Click(object sender, RoutedEventArgs e)
        {
            _context.Game.OpenUrl("https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/releases");
        }

        private async void CheckLauncher_Click(object sender, RoutedEventArgs e)
        {
            _context.Releases.InvalidateCache();
            await RefreshAllAsync();
        }

        private async void ApplyLauncher_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _launcherUpdate?.UpdateAvailable != true)
            {
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                $"将更新启动器到 v{_launcherUpdate.LatestVersion}。\n\n更新完成后启动器会自动重启并替换程序文件。\n继续吗？",
                "更新启动器",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            SetBusy(true, "正在下载启动器更新...");
            try
            {
                await _context.Setup.ApplyLauncherUpdateAsync(
                    _launcherUpdate,
                    new Progress<string>(SetOperationStatus));
                OperationStatusText.Text = "更新已准备完成，启动器即将重启...";
                await Task.Delay(800);
                Application.Current?.Shutdown();
            }
            catch (Exception ex)
            {
                SetBusy(false);
                OperationStatusText.Text = "更新失败：" + ex.Message;
                MessageBox.Show(ex.Message, "启动器更新失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void InstallOffline_Click(object sender, RoutedEventArgs e)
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
            if (GameService.IsGameRunning())
            {
                MessageBox.Show("请先退出正在运行的游戏，再进行安装或更新。", "TF2 Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                "将下载并安装 Northstar v1.31.16（缺失时）和最新离线 Bot 包，然后应用离线补丁，不启动游戏。\n\n继续吗？",
                "一键安装离线 Bot",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            SetBusy(true, "正在准备一键安装...");
            try
            {
                Progress<string> progress = new(SetOperationStatus);
                string message = await _context.Setup.InstallOfflineAsync(_context.GamePath, progress);
                await _context.RefreshStatusAsync();
                UpdateEnvironmentStatus();
                SetOperationStatus(message);
                MessageBox.Show(message, "安装完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                SetBusy(false);
                OperationStatusText.Text = "安装失败：" + ex.Message;
                MessageBox.Show(ex.Message, "一键安装失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (_busy)
                {
                    SetBusy(false);
                }
            }
        }
    }
}
