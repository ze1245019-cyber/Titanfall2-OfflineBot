using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using TF2Launcher.Models;

namespace TF2Launcher.Services
{
    public sealed class BackupService
    {
        private const string ManifestEntry = "TF2BOT_LAUNCHER_BACKUP.json";

        public List<BackupItem> GetBackups()
        {
            LauncherPaths.Ensure();
            return Directory.EnumerateFiles(LauncherPaths.BackupsDir, "*.zip")
                .Select(path =>
                {
                    var info = new FileInfo(path);
                    return new BackupItem
                    {
                        Name = info.Name,
                        FullPath = info.FullName,
                        Created = info.CreationTime,
                        Size = info.Length
                    };
                })
                .OrderByDescending(item => item.Created)
                .ToList();
        }

        public async Task<BackupItem> CreateBackupAsync(string gamePath, string? label = null)
        {
            if (!Directory.Exists(gamePath))
            {
                throw new DirectoryNotFoundException("游戏目录不存在。");
            }

            LauncherPaths.Ensure();
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string prefix = string.IsNullOrWhiteSpace(label) ? "backup" : "backup_" + SafeLabel(label);
            string finalPath = Path.Combine(LauncherPaths.BackupsDir, $"{prefix}_{stamp}.zip");
            string tempPath = finalPath + ".tmp";

            await Task.Run(() =>
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }

                using (var zip = ZipFile.Open(tempPath, ZipArchiveMode.Create))
                {
                    AddDirectory(zip, gamePath, Path.Combine("R2Northstar", "mods"));
                    AddDirectory(zip, gamePath, Path.Combine("R2Northstar", "mods-disabled"));
                    AddDirectory(zip, gamePath, Path.Combine("R2Northstar", "plugins"));
                    AddDirectory(zip, gamePath, Path.Combine("TF2BOT_Offline", "plugins"));

                    var manifest = new
                    {
                        CreatedUtc = DateTime.UtcNow.ToString("O"),
                        Label = label ?? "",
                        GamePath = gamePath,
                        LauncherVersion = "0.1.0"
                    };
                    ZipArchiveEntry entry = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal);
                    using StreamWriter writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                    writer.Write(JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
                }

                if (File.Exists(finalPath))
                {
                    File.Delete(finalPath);
                }
                File.Move(tempPath, finalPath);
            });

            var info = new FileInfo(finalPath);
            return new BackupItem
            {
                Name = info.Name,
                FullPath = info.FullName,
                Created = info.CreationTime,
                Size = info.Length
            };
        }

        public async Task RestoreBackupAsync(string gamePath, BackupItem backup)
        {
            if (!Directory.Exists(gamePath))
            {
                throw new DirectoryNotFoundException("游戏目录不存在。");
            }
            if (!File.Exists(backup.FullPath))
            {
                throw new FileNotFoundException("备份文件不存在。", backup.FullPath);
            }

            await Task.Run(() =>
            {
                ArchiveHelper.ExtractZipSafely(
                    backup.FullPath,
                    gamePath,
                    true,
                    entry => !string.Equals(entry.FullName, ManifestEntry, StringComparison.OrdinalIgnoreCase));
            });
        }

        public void DeleteBackup(BackupItem backup)
        {
            if (File.Exists(backup.FullPath))
            {
                File.Delete(backup.FullPath);
            }
        }

        private static void AddDirectory(ZipArchive zip, string gamePath, string relativeDirectory)
        {
            string directory = Path.Combine(gamePath, relativeDirectory);
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetRelativePath(gamePath, file).Replace('\\', '/');
                zip.CreateEntryFromFile(file, name, CompressionLevel.Optimal);
            }
        }

        private static string SafeLabel(string label)
        {
            string cleaned = label.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                cleaned = cleaned.Replace(c, '_');
            }
            return string.IsNullOrWhiteSpace(cleaned) ? "backup" : cleaned;
        }
    }
}
