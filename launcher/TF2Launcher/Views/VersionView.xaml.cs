using System;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class VersionView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private ReleasePackage? _latest;
        private bool _busy;

        public VersionView()
        {
            InitializeComponent();
        }

        public void OnActivated()
        {
            _ = RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            if (_busy)
            {
                return;
            }

            _busy = true;
            CheckVersionButton.IsEnabled = false;
            CurrentVersionText.Text = "检测中...";
            LatestVersionText.Text = "检查中...";
            try
            {
                await _context.RefreshStatusAsync();
                UpdateCurrentUi();

                try
                {
                    _latest = await _context.Releases.GetLatestOfflinePackageAsync();
                    UpdateLatestUi();
                }
                catch (Exception ex)
                {
                    _latest = null;
                    LatestVersionText.Text = "检查失败";
                    LatestDateText.Text = "无法连接 GitHub Releases";
                    LatestNotesText.Text = ex.Message;
                    UpdateAdviceText.Text = "暂时无法检查最新发布版本，请检查网络后重试。";
                }
            }
            finally
            {
                _busy = false;
                CheckVersionButton.IsEnabled = true;
            }
        }

        private void UpdateCurrentUi()
        {
            GameStatus status = _context.Status;
            CurrentVersionText.Text = status.OfflineVersionKnown
                ? "v" + status.OfflineVersion
                : (status.OfflinePackageFound ? "未知版本" : "未安装");
            CurrentStatusText.Text = status.OfflineVersionKnown
                ? "已安装离线 Bot，可直接比较最新发布版本。"
                : (status.OfflinePackageFound
                    ? "离线包缺少 version.json，无法准确判断版本。"
                    : "当前没有安装离线 Bot 包。");
            CurrentBuildText.Text = string.IsNullOrWhiteSpace(status.OfflineBuildDate) ? "—" : status.OfflineBuildDate;

            string pluginHash = string.IsNullOrWhiteSpace(status.OfflinePluginHash)
                ? status.PluginHash
                : status.OfflinePluginHash;
            if (string.IsNullOrWhiteSpace(pluginHash))
            {
                CurrentPluginHashText.Text = "—";
                CurrentPluginHashText.ToolTip = null;
            }
            else
            {
                CurrentPluginHashText.Text = pluginHash.Length > 16 ? pluginHash[..16] + "…" : pluginHash;
                CurrentPluginHashText.ToolTip = pluginHash;
            }

            CurrentGameVersionText.Text = status.GameFound ? status.GameVersion : "未找到游戏";
            OpenFolderButton.IsEnabled = status.OfflinePackageFound;
            GoUpdateButton.IsEnabled = status.GameFound;

            Version launcher = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 3, 0);
            LauncherVersionText.Text = $"TF2 Launcher v{launcher.Major}.{launcher.Minor}.{Math.Max(0, launcher.Build)}";
        }

        private void UpdateLatestUi()
        {
            if (_latest == null)
            {
                LatestVersionText.Text = "未找到";
                LatestDateText.Text = "GitHub Releases 中没有离线 Bot 发布包";
                LatestNotesText.Text = "暂时没有可用的离线 Bot 发布信息。";
                UpdateAdviceText.Text = "没有找到最新离线 Bot 发布包。";
                return;
            }

            LatestVersionText.Text = "v" + _latest.VersionText;
            LatestDateText.Text = _latest.Release?.PublishedAt is DateTimeOffset published
                ? "发布时间 " + published.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                : "发布时间未知";

            string notes = _latest.Release?.Body ?? "";
            LatestNotesText.Text = string.IsNullOrWhiteSpace(notes) ? "这个版本没有填写更新说明。" : notes;
            LatestNotesText.ToolTip = notes;

            GameStatus status = _context.Status;
            if (!status.OfflinePackageFound)
            {
                UpdateAdviceText.Text = $"当前未安装离线 Bot。最新版本是 v{_latest.VersionText}，请前往更新页安装。";
                return;
            }
            if (!status.OfflineVersionKnown)
            {
                UpdateAdviceText.Text = $"无法读取当前离线包版本。最新版本是 v{_latest.VersionText}，建议在更新页重新安装。";
                return;
            }

            if (!Version.TryParse(status.OfflineVersion, out Version? current))
            {
                UpdateAdviceText.Text = $"当前离线版本号“{status.OfflineVersion}”无法解析。最新版本是 v{_latest.VersionText}。";
                return;
            }

            int compare = current.CompareTo(_latest.Version);
            if (compare < 0)
            {
                UpdateAdviceText.Text = $"需要更新：当前离线 Bot 是 v{status.OfflineVersion}，最新是 v{_latest.VersionText}。";
            }
            else if (compare == 0)
            {
                UpdateAdviceText.Text = $"已是最新版本：v{status.OfflineVersion}。";
            }
            else
            {
                UpdateAdviceText.Text = $"当前离线 Bot v{status.OfflineVersion} 高于发布通道最新版本 v{_latest.VersionText}。";
            }
        }

        private async void CheckVersion_Click(object sender, RoutedEventArgs e)
        {
            _context.Releases.InvalidateCache();
            await RefreshAsync();
        }

        private void GoUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (Window.GetWindow(this) is MainWindow main)
            {
                main.Navigate("update");
            }
        }

        private void OpenRelease_Click(object sender, RoutedEventArgs e)
        {
            _context.Game.OpenUrl("https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/releases");
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_context.Status.OfflinePackageFound)
            {
                _context.Game.OpenFolder(_context.GamePath, "TF2BOT_Offline");
            }
        }
    }
}
