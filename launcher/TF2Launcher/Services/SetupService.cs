using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TF2Launcher.Models;

namespace TF2Launcher.Services
{
    public sealed class SetupService
    {
        private readonly GameService _game;
        private readonly GitHubReleaseService _releases;

        public SetupService(GameService game, GitHubReleaseService releases)
        {
            _game = game;
            _releases = releases;
        }

        public async Task<string> InstallOfflineAsync(
            string gamePath,
            IProgress<string>? status = null,
            CancellationToken cancellationToken = default)
        {
            if (!Directory.Exists(gamePath))
            {
                throw new DirectoryNotFoundException("游戏目录不存在。");
            }
            if (GameService.IsGameRunning())
            {
                throw new InvalidOperationException("请先退出正在运行的 Titanfall 2。");
            }

            LauncherPaths.Ensure();
            string tempRoot = Path.Combine(LauncherPaths.TempDir, "install-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            try
            {
                bool northstarPresent = File.Exists(Path.Combine(gamePath, "NorthstarLauncher.exe"))
                    && File.Exists(Path.Combine(gamePath, "R2Northstar", "Northstar.dll"));
                if (!northstarPresent)
                {
                    status?.Report("正在获取 Northstar v1.31.16...");
                    ReleasePackage northstar = await _releases.GetNorthstarPackageAsync(cancellationToken)
                        ?? throw new InvalidOperationException("没有找到北星 v1.31.16 的发布包。");
                    string northstarZip = Path.Combine(tempRoot, "northstar.zip");
                    await _releases.DownloadAssetAsync(
                        northstar.Release,
                        northstar.Asset,
                        northstarZip,
                        null,
                        cancellationToken);
                    if (!await _releases.VerifyChecksumAsync(northstar.Release, northstar.Asset, northstarZip, cancellationToken))
                    {
                        throw new InvalidDataException("Northstar 下载文件校验失败。");
                    }

                    string northstarExtract = Path.Combine(tempRoot, "northstar");
                    ArchiveHelper.ExtractZipSafely(northstarZip, northstarExtract, true);
                    string northstarRoot = FindContentRoot(northstarExtract, "NorthstarLauncher.exe", false)
                        ?? throw new InvalidDataException("Northstar 压缩包结构不正确。");
                    status?.Report("正在安装 Northstar...");
                    ArchiveHelper.CopyDirectory(northstarRoot, gamePath, true);
                }

                status?.Report("正在检查最新离线 Bot 包...");
                ReleasePackage package = await _releases.GetLatestOfflinePackageAsync(cancellationToken)
                    ?? throw new InvalidOperationException("没有找到离线 Bot 发布包。");
                string packageZip = Path.Combine(tempRoot, "offline-bot.zip");
                status?.Report($"正在下载离线 Bot 包 v{package.VersionText}...");
                await _releases.DownloadAssetAsync(
                    package.Release,
                    package.Asset,
                    packageZip,
                    null,
                    cancellationToken);
                if (!await _releases.VerifyChecksumAsync(package.Release, package.Asset, packageZip, cancellationToken))
                {
                    throw new InvalidDataException("离线 Bot 包下载文件校验失败。");
                }

                string packageExtract = Path.Combine(tempRoot, "offline-bot");
                ArchiveHelper.ExtractZipSafely(packageZip, packageExtract, true);
                string packageRoot = FindContentRoot(packageExtract, "TF2BOT_Offline", true)
                    ?? throw new InvalidDataException("离线 Bot 压缩包里没有 TF2BOT_Offline。");
                status?.Report("正在安装离线 Bot 文件...");
                ArchiveHelper.CopyDirectory(packageRoot, gamePath, true);

                status?.Report("正在应用离线补丁...");
                CommandResult result = await _game.RunModeAsync(gamePath, "Offline", true);
                if (!result.Success)
                {
                    throw new InvalidOperationException("离线补丁应用失败：\n" + result.Output);
                }

                status?.Report("安装完成。");
                return $"已安装离线 Bot v{package.VersionText}，当前游戏文件已切换为离线模式。";
            }
            finally
            {
                TryDeleteDirectory(tempRoot);
            }
        }

        public async Task ApplyLauncherUpdateAsync(
            LauncherUpdateInfo update,
            IProgress<string>? status = null,
            CancellationToken cancellationToken = default)
        {
            if (!update.UpdateAvailable || update.Release == null || update.Asset == null)
            {
                throw new InvalidOperationException("当前没有可用的启动器更新。");
            }

            LauncherPaths.Ensure();
            string tempRoot = Path.Combine(LauncherPaths.TempDir, "update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);

            string zipPath = Path.Combine(tempRoot, "launcher-update.zip");
            status?.Report($"正在下载启动器 v{update.LatestVersion}...");
            await _releases.DownloadAssetAsync(
                update.Release,
                update.Asset,
                zipPath,
                null,
                cancellationToken);
            if (!await _releases.VerifyChecksumAsync(update.Release, update.Asset, zipPath, cancellationToken))
            {
                throw new InvalidDataException("启动器更新包校验失败。");
            }

            string extractRoot = Path.Combine(tempRoot, "extracted");
            ArchiveHelper.ExtractZipSafely(zipPath, extractRoot, true);
            string sourceDir = FindContentRoot(extractRoot, "TF2Launcher.exe", false)
                ?? throw new InvalidDataException("更新包里没有 TF2Launcher.exe。");

            string targetDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string scriptPath = Path.Combine(tempRoot, "apply-update.ps1");
            string logPath = Path.Combine(tempRoot, "update-error.log");
            int processId = Environment.ProcessId;

            string script = """
                param([int]$ProcessId, [string]$SourceDir, [string]$TargetDir)
                try {
                    $deadline = (Get-Date).AddSeconds(90)
                    while ((Get-Date) -lt $deadline) {
                        if (-not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) { break }
                        Start-Sleep -Milliseconds 300
                    }
                    Start-Sleep -Milliseconds 900
                    Copy-Item -Path (Join-Path $SourceDir '*') -Destination $TargetDir -Recurse -Force
                    Start-Process -FilePath (Join-Path $TargetDir 'TF2Launcher.exe') -WorkingDirectory $TargetDir
                } catch {
                    $_ | Out-File -LiteralPath '__LOG__' -Encoding utf8
                }
                """.Replace("__LOG__", EscapePowerShellSingleQuoted(logPath));
            File.WriteAllText(scriptPath, script, new UTF8Encoding(true));

            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = tempRoot
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(scriptPath);
            psi.ArgumentList.Add("-ProcessId");
            psi.ArgumentList.Add(processId.ToString());
            psi.ArgumentList.Add("-SourceDir");
            psi.ArgumentList.Add(sourceDir);
            psi.ArgumentList.Add("-TargetDir");
            psi.ArgumentList.Add(targetDir);

            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("无法启动更新程序。");
            status?.Report("正在重启并应用更新...");
        }

        private static string? FindContentRoot(string extractRoot, string markerRelativePath, bool markerIsDirectory)
        {
            var candidates = new List<string> { extractRoot };
            candidates.AddRange(Directory.GetDirectories(extractRoot));
            foreach (string candidate in candidates)
            {
                string marker = Path.Combine(candidate, markerRelativePath);
                if (markerIsDirectory ? Directory.Exists(marker) : File.Exists(marker))
                {
                    return candidate;
                }
            }
            return null;
        }

        private static string EscapePowerShellSingleQuoted(string value)
        {
            return value.Replace("'", "''");
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
                // Best effort.
            }
        }
    }
}
