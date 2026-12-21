using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class LogsView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;

        public LogsView()
        {
            InitializeComponent();
        }

        public void OnActivated()
        {
            _ = LoadLogAsync();
        }

        private async Task LoadLogAsync()
        {
            if (!_context.Status.GameFound)
            {
                LogFileText.Text = "没有找到游戏。";
                LogBox.Text = "请先在设置中选择 Titanfall 2 安装目录。";
                return;
            }

            LogFileText.Text = "正在读取最新日志...";
            string text = await _context.Game.ReadLatestLogTailAsync(_context.GamePath, 500);
            LogBox.Text = text;
            LogBox.ScrollToEnd();
            string? log = _context.Game.GetLatestLogPath(_context.GamePath);
            LogFileText.Text = log == null ? "没有找到日志文件。" : "显示最新日志末尾 500 行：" + System.IO.Path.GetFileName(log);
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadLogAsync();
        }

        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(LogBox.Text ?? "");
                LogFileText.Text = "日志内容已复制到剪贴板。";
            }
            catch (Exception ex)
            {
                LogFileText.Text = "复制失败：" + ex.Message;
            }
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_context.Status.GameFound)
            {
                _context.Game.OpenFolder(_context.GamePath, @"R2Northstar\logs");
            }
        }
    }
}
