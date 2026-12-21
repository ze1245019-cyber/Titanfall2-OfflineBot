using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using TF2Launcher.Models;

namespace TF2Launcher.Services
{
    public sealed class ModService
    {
        private sealed class ModJson
        {
            public string? Name { get; set; }
            public string? Version { get; set; }
            public string? Author { get; set; }
            public string? Description { get; set; }
        }

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly Dictionary<string, string> KnownAuthors =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["Northstar.Client"] = "Northstar 团队",
                ["Northstar.Custom"] = "Northstar 团队",
                ["Northstar.CustomServers"] = "Northstar 团队",
                ["TF2BOT.OfflineDelayedBots"] = "Titanfall2-OfflineBot",
                ["TF2BOT.OfflineLobbyBots"] = "Titanfall2-OfflineBot",
                ["TF2BOT.OfflineIntroBots"] = "Titanfall2-OfflineBot",
                ["大明皇帝猪元璋"] = "大明皇帝猪元璋"
            };

        public List<ModItem> GetMods(string gamePath)
        {
            var result = new List<ModItem>();
            string activeRoot = ActiveRoot(gamePath);
            string disabledRoot = DisabledRoot(gamePath);

            ReadModDirectory(activeRoot, true, result);
            ReadModDirectory(disabledRoot, false, result);
            return result
                .OrderByDescending(mod => mod.IsEnabled)
                .ThenBy(mod => mod.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public async Task SetEnabledAsync(string gamePath, ModItem mod, bool enabled)
        {
            string source = mod.FullPath;
            string activeRoot = ActiveRoot(gamePath);
            string disabledRoot = DisabledRoot(gamePath);
            string destinationRoot = enabled ? activeRoot : disabledRoot;
            string destination = Path.Combine(destinationRoot, mod.FolderName);

            if (!Directory.Exists(source))
            {
                throw new DirectoryNotFoundException("找不到模组目录：" + source);
            }
            if (File.Exists(destination) || Directory.Exists(destination))
            {
                throw new IOException("目标模组目录已存在：" + destination);
            }

            Directory.CreateDirectory(destinationRoot);
            await Task.Run(() => Directory.Move(source, destination));
        }

        public async Task<string> ImportArchiveAsync(string gamePath, string zipPath)
        {
            if (!File.Exists(zipPath))
            {
                throw new FileNotFoundException("找不到模组压缩包。", zipPath);
            }
            if (!Directory.Exists(ActiveRoot(gamePath)))
            {
                throw new DirectoryNotFoundException("Northstar 模组目录不存在，请先确认游戏路径。");
            }

            LauncherPaths.Ensure();
            string temp = Path.Combine(LauncherPaths.TempDir, "mod-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                string zipName = Path.GetFileNameWithoutExtension(zipPath);
                await Task.Run(() => ArchiveHelper.ExtractZipSafely(zipPath, temp, true));

                string? source;
                string targetName;

                if (File.Exists(Path.Combine(temp, "mod.json")))
                {
                    source = temp;
                    targetName = SafeFolderName(zipName, "imported_mod");
                }
                else
                {
                    string[] candidates = Directory.GetDirectories(temp)
                        .Where(dir => File.Exists(Path.Combine(dir, "mod.json")))
                        .ToArray();
                    if (candidates.Length != 1)
                    {
                        throw new InvalidDataException("压缩包里没有唯一的 mod.json。请导入 Northstar 模组文件夹格式的压缩包。");
                    }

                    source = candidates[0];
                    targetName = SafeFolderName(Path.GetFileName(source), "imported_mod");
                }

                string target = Path.Combine(ActiveRoot(gamePath), targetName);
                if (Directory.Exists(target) || File.Exists(target))
                {
                    throw new IOException("同名模组已经存在：" + targetName);
                }

                await Task.Run(() => ArchiveHelper.CopyDirectory(source, target, false));
                return targetName;
            }
            finally
            {
                try
                {
                    Directory.Delete(temp, true);
                }
                catch
                {
                    // Temp cleanup is best-effort.
                }
            }
        }

        private static void ReadModDirectory(string root, bool enabled, List<ModItem> result)
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (string directory in Directory.GetDirectories(root))
            {
                string folder = Path.GetFileName(directory);
                string metadataPath = Path.Combine(directory, "mod.json");
                var mod = new ModItem
                {
                    FolderName = folder,
                    FullPath = directory,
                    IsEnabled = enabled,
                    Name = folder
                };

                if (File.Exists(metadataPath))
                {
                    try
                    {
                        string json = File.ReadAllText(metadataPath);
                        ModJson? metadata = JsonSerializer.Deserialize<ModJson>(json, JsonOptions);
                        if (metadata != null)
                        {
                            if (!string.IsNullOrWhiteSpace(metadata.Name))
                            {
                                mod.Name = metadata.Name!;
                            }
                            mod.Version = metadata.Version ?? "";
                            mod.Author = metadata.Author ?? "";
                            mod.Description = metadata.Description ?? "";
                        }
                    }
                    catch
                    {
                        mod.Description = "mod.json 解析失败，仍可启用或禁用该目录。";
                    }
                }
                else
                {
                    mod.Description = "目录中没有 mod.json，Northstar 通常不会加载它。";
                }

                if (string.IsNullOrWhiteSpace(mod.Author))
                {
                    mod.Author = ResolveKnownAuthor(mod.Name, folder);
                }

                result.Add(mod);
            }
        }

        private static string ResolveKnownAuthor(string name, string folder)
        {
            if (KnownAuthors.TryGetValue(name, out string? author))
            {
                return author;
            }
            if (KnownAuthors.TryGetValue(folder, out author))
            {
                return author;
            }
            if (name.Contains("大明皇帝猪元璋", StringComparison.OrdinalIgnoreCase)
                || folder.Contains("大明皇帝猪元璋", StringComparison.OrdinalIgnoreCase))
            {
                return "大明皇帝猪元璋";
            }
            return "";
        }

        private static string SafeFolderName(string name, string fallback)
        {
            string cleaned = name.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                cleaned = cleaned.Replace(c, '_');
            }
            cleaned = cleaned.Trim('.', ' ');
            return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
        }

        private static string ActiveRoot(string gamePath)
        {
            return Path.Combine(gamePath, "R2Northstar", "mods");
        }

        private static string DisabledRoot(string gamePath)
        {
            return Path.Combine(gamePath, "R2Northstar", "mods-disabled");
        }
    }
}
