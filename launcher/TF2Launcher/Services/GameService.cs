using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using TF2Launcher.Models;

namespace TF2Launcher.Services
{
    public sealed class GameService
    {
        private static readonly string PowerShellExe =
            Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

        private static readonly Dictionary<string, string> KnownPlugins =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["c7cd9fdaf7dd304d809f7bf7b65400ec43037ab8562db8d063cf45375e60ee8a"] = "AI 导航 v4",
                ["5f083fede89525fe740d35b32a7db1c35daa950d32810e4664f79198e41c63dc"] = "AI 导航 v1",
                ["a8ac03b6063a30d57b129d2b692a12bdea4648dd6ac46775f39bae042b790247"] = "AI Bot v1",
                ["c17c2ce6d3e39f677ac3df78a13060b315931b7691df718e04341339f8e83a26"] = "AI 导航 v1.2",
                ["f49000c92d423c0ea591080b5f3645f7147add7eb902091d9a5872d789836156"] = "AI 导航 v1.3",
                ["03db4a779c919de5a22e87f499be5100d753bd305a6083c1b343c69289317dc2"] = "AI 导航 P1",
                ["8f140694765cbdfe52725a4c0d263c8f78af2646cd895f854f5568611b34c1d0"] = "原版 bp-ort"
            };

        public string? DetectGamePath()
        {
            var candidates = new List<string>();
            var steamPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                if (key?.GetValue("SteamPath") is string steam)
                {
                    steamPaths.Add(steam.Replace('/', '\\'));
                }
            }
            catch
            {
                // Registry lookup is best-effort.
            }

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
                if (key?.GetValue("InstallPath") is string steam)
                {
                    steamPaths.Add(steam.Replace('/', '\\'));
                }
            }
            catch
            {
                // Registry lookup is best-effort.
            }

            if (Environment.GetEnvironmentVariable("ProgramFiles(x86)") is string pf86)
            {
                steamPaths.Add(Path.Combine(pf86, "Steam"));
            }

            foreach (string steamPath in steamPaths)
            {
                if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
                {
                    continue;
                }

                candidates.Add(Path.Combine(steamPath, "steamapps", "common", "Titanfall2"));

                string vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    string text = File.ReadAllText(vdf);
                    foreach (Match match in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                    {
                        string library = match.Groups[1].Value.Replace(@"\\", @"\");
                        candidates.Add(Path.Combine(library, "steamapps", "common", "Titanfall2"));
                    }
                }
            }

            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady)
                    {
                        continue;
                    }
                    string root = drive.RootDirectory.FullName;
                    candidates.Add(Path.Combine(root, "steamapps", "common", "Titanfall2"));
                    candidates.Add(Path.Combine(root, "SteamLibrary", "steamapps", "common", "Titanfall2"));
                    candidates.Add(Path.Combine(root, "Games", "SteamLibrary", "steamapps", "common", "Titanfall2"));
                }
            }
            catch
            {
                // Drive discovery is best-effort.
            }

            return candidates
                .Select(path => path.Replace('/', '\\'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(path => File.Exists(Path.Combine(path, "Titanfall2.exe")));
        }

        public async Task<GameStatus> GetStatusAsync(string? gamePath)
        {
            return await Task.Run(() => GetStatus(gamePath ?? ""));
        }

        private GameStatus GetStatus(string gamePath)
        {
            var status = new GameStatus
            {
                GamePath = gamePath,
                GameFound = !string.IsNullOrWhiteSpace(gamePath)
                    && File.Exists(Path.Combine(gamePath, "Titanfall2.exe"))
            };

            if (!status.GameFound)
            {
                status.ModeLabel = "未找到游戏";
                return status;
            }

            string northstarLauncher = Path.Combine(gamePath, "NorthstarLauncher.exe");
            status.NorthstarFound = File.Exists(northstarLauncher);
            status.GameRunning = IsGameRunning();

            if (status.NorthstarFound)
            {
                status.NorthstarVersion = FileVersion(northstarLauncher) ?? "已检测";
            }

            string pluginPath = Path.Combine(gamePath, "R2Northstar", "plugins", "bp_ort.dll");
            if (File.Exists(pluginPath))
            {
                status.PluginFound = true;
                status.PluginHash = Sha256(pluginPath);
                status.PluginLabel = KnownPlugins.TryGetValue(status.PluginHash, out string? label)
                    ? label
                    : status.PluginHash[..Math.Min(8, status.PluginHash.Length)] + "…";
            }

            string switchScript = Path.Combine(gamePath, "TF2BOT_Offline", "tools", "Switch-TF2Mode.ps1");
            status.OfflinePackageFound = File.Exists(switchScript);

            if (status.OfflinePackageFound)
            {
                ReadOfflineVersion(gamePath, status);
                CommandResult result = RunPowerShellScript(
                    switchScript,
                    new[] { "-Mode", "Status", "-NoLaunch" },
                    new[] { ("TF2_LAUNCHER", "1") },
                    20000);

                var map = ParseKeyValueOutput(result.Output);
                if (map.TryGetValue("State", out string? state))
                {
                    status.ModeState = state;
                }
                if (map.TryGetValue("Label", out string? label))
                {
                    status.ModeLabel = label;
                }
                if (map.TryGetValue("OfflineMods", out string? mods) && int.TryParse(mods, out int count))
                {
                    status.OfflineMods = count;
                }
                if (map.TryGetValue("HasBackups", out string? backups))
                {
                    status.HasBackups = string.Equals(backups, "True", StringComparison.OrdinalIgnoreCase);
                }
                if (map.TryGetValue("HashesKnown", out string? known))
                {
                    status.HashesKnown = string.Equals(known, "True", StringComparison.OrdinalIgnoreCase);
                }

                if (status.HashesKnown)
                {
                    status.GameVersion = "v2_0_11_0";
                }
            }
            else
            {
                status.ModeState = "NoPackage";
                status.ModeLabel = "未安装离线 Bot 包";
            }

            return status;
        }

        private static void ReadOfflineVersion(string gamePath, GameStatus status)
        {
            string versionFile = Path.Combine(gamePath, "TF2BOT_Offline", "version.json");
            if (!File.Exists(versionFile))
            {
                return;
            }

            try
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(versionFile));
                JsonElement root = document.RootElement;
                status.OfflineVersion = GetVersionString(root, "version", "未知").TrimStart('v', 'V');
                status.OfflineBuildDate = GetVersionString(root, "buildDate", "");
                status.OfflinePluginHash = GetVersionString(root, "pluginSha256", "");
                status.OfflineVersionKnown = status.OfflineVersion != "未知";
            }
            catch
            {
                // A malformed version file should not break status detection.
            }
        }

        private static string GetVersionString(JsonElement element, string name, string fallback)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? fallback
                : fallback;
        }

        public async Task<CommandResult> RunModeAsync(string gamePath, string mode, bool noLaunch = false)
        {
            string switchScript = Path.Combine(gamePath, "TF2BOT_Offline", "tools", "Switch-TF2Mode.ps1");
            if (!File.Exists(switchScript))
            {
                return new CommandResult
                {
                    Success = false,
                    ExitCode = -1,
                    Output = "未找到模式切换脚本：\n" + switchScript
                };
            }

            var args = new List<string> { "-Mode", mode };
            if (noLaunch)
            {
                args.Add("-NoLaunch");
            }
            args.Add("-NoPause");

            return await Task.Run(() => RunPowerShellScript(
                switchScript,
                args.ToArray(),
                new[] { ("TF2_LAUNCHER", "1") },
                240000,
                false));
        }

        public string? GetLatestLogPath(string gamePath)
        {
            string logs = Path.Combine(gamePath, "R2Northstar", "logs");
            if (!Directory.Exists(logs))
            {
                return null;
            }

            return Directory.EnumerateFiles(logs, "nslog*.txt")
                .Select(path => new FileInfo(path))
                .OrderByDescending(info => info.LastWriteTimeUtc)
                .Select(info => info.FullName)
                .FirstOrDefault();
        }

        public async Task<string> ReadLatestLogTailAsync(string gamePath, int maxLines)
        {
            string? log = GetLatestLogPath(gamePath);
            if (log == null)
            {
                return "没有找到 Northstar 日志。";
            }

            try
            {
                using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8, true);
                var lines = new Queue<string>();
                string? line;
                while ((line = await reader.ReadLineAsync()) != null)
                {
                    lines.Enqueue(line);
                    if (lines.Count > maxLines)
                    {
                        lines.Dequeue();
                    }
                }

                return $"日志文件：{Path.GetFileName(log)}\n\n" + string.Join(Environment.NewLine, lines);
            }
            catch (Exception ex)
            {
                return "读取日志失败：" + ex.Message;
            }
        }

        public void OpenFolder(string gamePath, string relativePath = "")
        {
            string target = string.IsNullOrWhiteSpace(relativePath)
                ? gamePath
                : Path.Combine(gamePath, relativePath);

            if (File.Exists(target))
            {
                target = Path.GetDirectoryName(target) ?? gamePath;
            }

            if (!Directory.Exists(target))
            {
                Directory.CreateDirectory(target);
            }

            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
        }

        public void OpenUrl(string url)
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        private static CommandResult RunPowerShellScript(
            string scriptPath,
            IEnumerable<string> scriptArgs,
            IEnumerable<(string Key, string Value)> environment,
            int timeoutMilliseconds,
            bool waitForOutputClose = true)
        {
            var psi = new ProcessStartInfo
            {
                FileName = PowerShellExe,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(scriptPath) ?? Environment.CurrentDirectory,
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardErrorEncoding = new UTF8Encoding(false)
            };

            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(scriptPath);
            foreach (string arg in scriptArgs)
            {
                psi.ArgumentList.Add(arg);
            }
            foreach ((string key, string value) in environment)
            {
                psi.Environment[key] = value;
            }

            var stdoutBuilder = new StringBuilder();
            var stderrBuilder = new StringBuilder();
            var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            try
            {
                using var process = new Process { StartInfo = psi };
                process.OutputDataReceived += (_, e) =>
                {
                    if (e.Data == null)
                    {
                        stdoutDone.TrySetResult(true);
                        return;
                    }
                    lock (stdoutBuilder)
                    {
                        stdoutBuilder.AppendLine(e.Data);
                    }
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data == null)
                    {
                        stderrDone.TrySetResult(true);
                        return;
                    }
                    lock (stderrBuilder)
                    {
                        stderrBuilder.AppendLine(e.Data);
                    }
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                if (!process.WaitForExit(timeoutMilliseconds))
                {
                    try
                    {
                        process.Kill(true);
                        process.WaitForExit(2000);
                    }
                    catch
                    {
                        // Best effort.
                    }
                    return new CommandResult
                    {
                        Success = false,
                        ExitCode = -1,
                        Output = "命令执行超时。"
                    };
                }

                // Launch scripts start children that inherit the pipes. Do not
                // block waiting for those children to close the handles.
                if (waitForOutputClose)
                {
                    Task.WhenAll(stdoutDone.Task, stderrDone.Task).Wait(3000);
                }
                else
                {
                    Thread.Sleep(200);
                }

                try
                {
                    if (!stdoutDone.Task.IsCompleted)
                    {
                        process.CancelOutputRead();
                    }
                    if (!stderrDone.Task.IsCompleted)
                    {
                        process.CancelErrorRead();
                    }
                }
                catch
                {
                    // Streams may already be closed.
                }

                string stdout;
                lock (stdoutBuilder)
                {
                    stdout = stdoutBuilder.ToString();
                }
                string stderr;
                lock (stderrBuilder)
                {
                    stderr = stderrBuilder.ToString();
                }

                string output = (stdout + Environment.NewLine + stderr).Trim();
                if (string.IsNullOrWhiteSpace(output))
                {
                    output = $"process exit code: {process.ExitCode}";
                }

                return new CommandResult
                {
                    Success = process.ExitCode == 0,
                    ExitCode = process.ExitCode,
                    Output = output
                };
            }
            catch (Exception ex)
            {
                return new CommandResult
                {
                    Success = false,
                    ExitCode = -1,
                    Output = "无法启动 PowerShell：" + ex.Message
                };
            }
        }

        private static Dictionary<string, string> ParseKeyValueOutput(string output)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawLine in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                int index = line.IndexOf('=');
                if (index > 0)
                {
                    map[line[..index].Trim()] = line[(index + 1)..].Trim();
                }
            }
            return map;
        }

        private static string Sha256(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static string? FileVersion(string path)
        {
            try
            {
                return FileVersionInfo.GetVersionInfo(path).FileVersion;
            }
            catch
            {
                return null;
            }
        }

        public static bool IsGameRunning()
        {
            try
            {
                return Process.GetProcessesByName("NorthstarLauncher").Length > 0
                    || Process.GetProcessesByName("Titanfall2").Length > 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
