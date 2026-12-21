using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using TF2Launcher.Models;

namespace TF2Launcher.Services
{
    public sealed class LauncherContext
    {
        private static readonly SemaphoreSlim StatusLock = new(1, 1);

        public static LauncherContext Current { get; } = new();

        public LauncherSettings Settings { get; private set; }
        public GameService Game { get; } = new();
        public ModService Mods { get; } = new();
        public BackupService Backups { get; } = new();
        public ServerBrowserService Servers { get; } = new();
        public GitHubReleaseService Releases { get; } = new();
        public SetupService Setup { get; }
        public GameStatus Status { get; private set; } = new();

        public event EventHandler? StatusChanged;

        public string GamePath => Settings.GamePath ?? "";

        private LauncherContext()
        {
            LauncherPaths.Ensure();
            Settings = SettingsService.Load();
            Setup = new SetupService(Game, Releases);

            if (string.IsNullOrWhiteSpace(Settings.GamePath))
            {
                Settings.GamePath = Game.DetectGamePath() ?? "";
                SettingsService.Save(Settings);
            }
        }

        public void SaveSettings()
        {
            SettingsService.Save(Settings);
        }

        public void SetAccent(string accent)
        {
            Settings.Accent = accent;
            if (string.Equals(accent, "Cyan", StringComparison.OrdinalIgnoreCase))
            {
                SetBrush("AccentBrush", "#22D3EE");
                SetBrush("AccentSoftBrush", "#102A30");
            }
            else if (string.Equals(accent, "Violet", StringComparison.OrdinalIgnoreCase))
            {
                SetBrush("AccentBrush", "#8B5CF6");
                SetBrush("AccentSoftBrush", "#231B36");
            }
            else
            {
                SetBrush("AccentBrush", "#FF7A18");
                SetBrush("AccentSoftBrush", "#2A1D16");
            }

            SaveSettings();
        }

        public void ApplySavedTheme()
        {
            SetAccent(Settings.Accent);
        }

        public async Task SetGamePathAsync(string path)
        {
            Settings.GamePath = (path ?? "").Trim().TrimEnd('\\');
            SaveSettings();
            await RefreshStatusAsync();
        }

        public async Task RefreshStatusAsync()
        {
            await StatusLock.WaitAsync();
            try
            {
                Status = await Game.GetStatusAsync(GamePath);
            }
            finally
            {
                StatusLock.Release();
            }

            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        private static void SetBrush(string key, string hex)
        {
            try
            {
                if (Application.Current != null)
                {
                    Application.Current.Resources[key] = new SolidColorBrush(
                        (Color)ColorConverter.ConvertFromString(hex));
                }
            }
            catch
            {
                // Theme application is non-critical.
            }
        }
    }
}
