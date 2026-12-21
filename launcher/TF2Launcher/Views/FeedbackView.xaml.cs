using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class FeedbackView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private string _redactedLog = "";

        public FeedbackView()
        {
            InitializeComponent();
        }

        public void OnActivated()
        {
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                await _context.RefreshStatusAsync();
            }
            catch
            {
                // Feedback still works with the last known status.
            }
            UpdateEnvironment();
            await LoadLogAsync();
        }

        private void UpdateEnvironment()
        {
            GameStatus status = _context.Status;
            Version launcher = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 3, 1);
            var builder = new StringBuilder();
            builder.AppendLine($"TF2 Launcher: v{launcher.Major}.{launcher.Minor}.{Math.Max(0, launcher.Build)}");
            builder.AppendLine(status.GameFound ? $"Game: Titanfall 2 {status.GameVersion}" : "Game: 未找到");
            builder.AppendLine(status.NorthstarFound ? $"Northstar: {status.NorthstarVersion}" : "Northstar: 未安装");
            builder.AppendLine(status.OfflinePackageFound
                ? $"Offline Bot: {(status.OfflineVersionKnown ? "v" + status.OfflineVersion : "版本未知")}"
                : "Offline Bot: 未安装");
            if (status.OfflineVersionKnown)
            {
                builder.AppendLine($"Offline build date: {status.OfflineBuildDate}");
            }
            string pluginHash = string.IsNullOrWhiteSpace(status.OfflinePluginHash)
                ? status.PluginHash
                : status.OfflinePluginHash;
            builder.AppendLine($"Plugin: {status.PluginLabel} {ShortHash(pluginHash)}");
            builder.AppendLine($"Mode: {status.ModeLabel} ({status.ModeState})");
            EnvironmentText.Text = builder.ToString().TrimEnd();
        }

        private async Task LoadLogAsync()
        {
            if (!_context.Status.GameFound)
            {
                _redactedLog = "";
                LogPreviewBox.Text = "请先在设置中选择 Titanfall 2 游戏目录，再读取日志。";
                LogStatusText.Text = "未找到游戏目录。";
                return;
            }

            string? path = _context.Game.GetLatestLogPath(_context.GamePath);
            if (path == null)
            {
                _redactedLog = "";
                LogPreviewBox.Text = "没有找到 Northstar 日志。";
                LogStatusText.Text = "未找到日志。";
                return;
            }

            LogStatusText.Text = "正在读取 " + Path.GetFileName(path) + " ...";
            string raw = await _context.Game.ReadLatestLogTailAsync(_context.GamePath, 400);
            _redactedLog = Redact(raw);
            LogPreviewBox.Text = _redactedLog;
            LogPreviewBox.ScrollToEnd();
            LogStatusText.Text = "已载入最新日志末尾 400 行（已脱敏）：" + Path.GetFileName(path);
        }

        private string BuildEnvironmentText()
        {
            return (EnvironmentText.Text ?? "").Trim();
        }

        private string BuildFeedbackText(bool includeLog)
        {
            string title = (TitleBox.Text ?? "").Trim();
            string mapMode = (MapModeBox.Text ?? "").Trim();
            string description = (DescriptionBox.Text ?? "").Trim();
            string steps = (StepsBox.Text ?? "").Trim();

            var builder = new StringBuilder();
            builder.AppendLine("=== TF2 Launcher Bug Feedback ===");
            builder.AppendLine("Title: " + (title.Length == 0 ? "(未填写)" : title));
            builder.AppendLine("Map/Mode: " + (mapMode.Length == 0 ? "(未填写)" : mapMode));
            builder.AppendLine("Time: " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
            builder.AppendLine();
            builder.AppendLine("=== Description ===");
            builder.AppendLine(description.Length == 0 ? "(未填写)" : description);
            builder.AppendLine();
            builder.AppendLine("=== Steps to reproduce ===");
            builder.AppendLine(steps.Length == 0 ? "(未填写)" : steps);
            builder.AppendLine();
            builder.AppendLine("=== Environment ===");
            builder.AppendLine(BuildEnvironmentText());
            if (includeLog && !string.IsNullOrWhiteSpace(_redactedLog))
            {
                builder.AppendLine();
                builder.AppendLine("=== Recent log (redacted) ===");
                builder.AppendLine(_redactedLog);
            }
            return builder.ToString();
        }

        private string Redact(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }

            string result = text;
            string gamePath = _context.GamePath;
            if (!string.IsNullOrWhiteSpace(gamePath))
            {
                result = Regex.Replace(result, Regex.Escape(gamePath), "<GAME_PATH>", RegexOptions.IgnoreCase);
            }

            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(profile))
            {
                result = Regex.Replace(result, Regex.Escape(profile), "<USER_PROFILE>", RegexOptions.IgnoreCase);
            }

            result = Regex.Replace(result, @"(?i)C:\\Users\\[^\\\r\n""']+", @"C:\Users\<USER>");
            result = Regex.Replace(result, @"(?i)\bUID:\s*\d+", "UID:<REDACTED>");
            result = Regex.Replace(result, @"\b\d{11,20}\b", "<ID>");
            return result;
        }

        private static string ShortHash(string hash)
        {
            return string.IsNullOrWhiteSpace(hash) ? "—" : hash.Length > 16 ? hash[..16] + "…" : hash;
        }

        private async void RefreshLog_Click(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private void GeneratePackage_Click(object sender, RoutedEventArgs e)
        {
            string title = (TitleBox.Text ?? "").Trim();
            if (title.Length == 0)
            {
                MessageBox.Show("请先填写问题标题。", "Bug 反馈", MessageBoxButton.OK, MessageBoxImage.Warning);
                TitleBox.Focus();
                return;
            }

            try
            {
                Directory.CreateDirectory(LauncherPaths.FeedbackDir);
                string packagePath = Path.Combine(
                    LauncherPaths.FeedbackDir,
                    $"TF2Launcher-Feedback-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
                bool includeLog = IncludeLogsCheckBox.IsChecked == true;
                using (ZipArchive archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
                {
                    AddTextEntry(archive, "feedback.txt", BuildFeedbackText(includeLog));
                    AddTextEntry(archive, "environment.txt", BuildEnvironmentText());
                    if (includeLog && !string.IsNullOrWhiteSpace(_redactedLog))
                    {
                        AddTextEntry(archive, "latest-nslog-redacted.txt", _redactedLog);
                    }
                }

                FeedbackStatusText.Text = "已生成反馈包：" + packagePath;
                MessageBox.Show(
                    "反馈包已生成：\n" + packagePath + "\n\n请把它附加到 GitHub Issue。反馈包不会自动上传。",
                    "反馈包已生成",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                OpenInExplorer(packagePath);
            }
            catch (Exception ex)
            {
                FeedbackStatusText.Text = "生成反馈包失败：" + ex.Message;
                MessageBox.Show(ex.Message, "生成反馈包失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void AddTextEntry(ZipArchive archive, string name, string text)
        {
            ZipArchiveEntry entry = archive.CreateEntry(name, CompressionLevel.Optimal);
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(text ?? "");
        }

        private void CopyFeedback_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(BuildFeedbackText(IncludeLogsCheckBox.IsChecked == true));
                FeedbackStatusText.Text = "反馈文本已复制到剪贴板。";
            }
            catch (Exception ex)
            {
                FeedbackStatusText.Text = "复制失败：" + ex.Message;
            }
        }

        private void OpenIssue_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(BuildFeedbackText(false));
                _context.Game.OpenUrl("https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/issues/new");
                FeedbackStatusText.Text = "反馈文本已复制，并已打开 GitHub Issue 页面。请粘贴内容并附上反馈 ZIP。";
            }
            catch (Exception ex)
            {
                FeedbackStatusText.Text = "打开 Issue 失败：" + ex.Message;
            }
        }

        private void OpenIssues_Click(object sender, RoutedEventArgs e)
        {
            _context.Game.OpenUrl("https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/issues");
        }

        private static void OpenInExplorer(string filePath)
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"")
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                // Opening the folder is a convenience.
            }
        }
    }
}
