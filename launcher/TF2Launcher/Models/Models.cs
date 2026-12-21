using System;
using System.IO;
using System.Text.RegularExpressions;

namespace TF2Launcher.Models
{
    public sealed class GameStatus
    {
        public bool GameFound { get; set; }
        public bool NorthstarFound { get; set; }
        public bool OfflinePackageFound { get; set; }
        public bool PluginFound { get; set; }
        public bool OfflineVersionKnown { get; set; }
        public bool GameRunning { get; set; }
        public bool HasBackups { get; set; }
        public bool HashesKnown { get; set; }
        public string GamePath { get; set; } = "";
        public string GameVersion { get; set; } = "未检测";
        public string NorthstarVersion { get; set; } = "未检测";
        public string PluginLabel { get; set; } = "未安装";
        public string PluginHash { get; set; } = "";
        public string OfflineVersion { get; set; } = "未知";
        public string OfflineBuildDate { get; set; } = "";
        public string OfflinePluginHash { get; set; } = "";
        public string ModeState { get; set; } = "NotFound";
        public string ModeLabel { get; set; } = "未检测";
        public int OfflineMods { get; set; }
        public string Error { get; set; } = "";
    }

    public sealed class ModItem
    {
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Author { get; set; } = "";
        public string Description { get; set; } = "";
        public string FolderName { get; set; } = "";
        public string FullPath { get; set; } = "";
        public bool IsEnabled { get; set; }

        public string VersionText => string.IsNullOrWhiteSpace(Version) ? "版本未标注" : "v" + Version.TrimStart('v', 'V');
        public string AuthorText => string.IsNullOrWhiteSpace(Author) ? "作者未标注" : "作者 " + Author;
        public string DescriptionText => string.IsNullOrWhiteSpace(Description) ? "没有描述" : Description;
        public string StatusText => IsEnabled ? "已启用" : "已禁用";
        public string StatusBackground => IsEnabled ? "#173A2B" : "#2A3140";
        public string StatusForeground => IsEnabled ? "#3DDC97" : "#A9B8D0";
        public string ActionText => IsEnabled ? "禁用" : "启用";
    }

    public sealed class BackupItem
    {
        public string Name { get; set; } = "";
        public string FullPath { get; set; } = "";
        public DateTime Created { get; set; }
        public long Size { get; set; }
        public string DateText => Created.ToString("yyyy-MM-dd HH:mm");
        public string SizeText
        {
            get
            {
                double mb = Size / (1024.0 * 1024.0);
                if (mb < 1.0)
                {
                    return $"{Size / 1024.0:0} KB";
                }
                return $"{mb:0.0} MB";
            }
        }
    }

    public sealed class ServerEntry
    {
        private static readonly Regex ColorCodeRegex = new(@"\^[0-9a-fA-F]{6,8}", RegexOptions.Compiled);

        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Region { get; set; } = "";
        public string Description { get; set; } = "";
        public int PlayerCount { get; set; }
        public int MaxPlayers { get; set; }
        public string Map { get; set; } = "";
        public string Playlist { get; set; } = "";
        public bool HasPassword { get; set; }
        public int ModCount { get; set; }

        public string PlayerText => $"{PlayerCount} / {MaxPlayers}";
        public string InfoText => $"{Map}  ·  {Playlist}";
        public string RegionText => string.IsNullOrWhiteSpace(Region) ? "私密 / 未知区域" : Region;
        public string SecurityText => HasPassword ? "需要密码" : "无密码";
        public string ModsText => ModCount > 0 ? $"需要 {ModCount} 个模组" : "无客户端模组";
        public string DescriptionText => string.IsNullOrWhiteSpace(Description) ? "服务器没有填写描述" : Description;
        public string IdShort => Id.Length > 10 ? Id[..10] + "…" : Id;

        public static string CleanText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            return ColorCodeRegex.Replace(text, "").Replace("^", "").Trim();
        }
    }

    public sealed class CommandResult
    {
        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string Output { get; set; } = "";
    }
}
