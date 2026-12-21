using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class SettingsView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;

        public SettingsView()
        {
            InitializeComponent();
        }

        public void OnActivated()
        {
            GamePathBox.Text = _context.GamePath;
            AccentStatusText.Text = "当前主题：" + AccentName(_context.Settings.Accent);
            try
            {
                VersionText.Text = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.2.0";
            }
            catch
            {
                VersionText.Text = "0.2.0";
            }
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择 Titanfall 2 安装目录",
                UseDescriptionForTitle = true
            };

            if (Directory.Exists(GamePathBox.Text))
            {
                dialog.SelectedPath = GamePathBox.Text;
            }

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                GamePathBox.Text = dialog.SelectedPath;
            }
        }

        private void Detect_Click(object sender, RoutedEventArgs e)
        {
            string? path = _context.Game.DetectGamePath();
            if (string.IsNullOrWhiteSpace(path))
            {
                GamePathStatusText.Text = "未自动检测到游戏，请手动选择目录。";
                return;
            }
            GamePathBox.Text = path;
            GamePathStatusText.Text = "已检测到游戏目录，点击“应用”保存。";
        }

        private async void Apply_Click(object sender, RoutedEventArgs e)
        {
            string path = (GamePathBox.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            {
                GamePathStatusText.Text = "目录不存在。";
                return;
            }

            await _context.SetGamePathAsync(path);
            GamePathStatusText.Text = File.Exists(Path.Combine(path, "Titanfall2.exe"))
                ? "游戏目录已保存。"
                : "目录已保存，但没有找到 Titanfall2.exe。";
        }

        private void Accent_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: string accent })
            {
                _context.SetAccent(accent);
                AccentStatusText.Text = "当前主题：" + AccentName(accent);
            }
        }

        private void OpenGitHub_Click(object sender, RoutedEventArgs e)
        {
            _context.Game.OpenUrl("https://github.com/ze1245019-cyber/Titanfall2-OfflineBot");
        }

        private void OpenPackageFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_context.Status.GameFound)
            {
                _context.Game.OpenFolder(_context.GamePath, "TF2BOT_Offline");
            }
        }

        private static string AccentName(string accent)
        {
            return accent switch
            {
                "Cyan" => "青色",
                "Violet" => "紫色",
                _ => "橙色"
            };
        }
    }
}
