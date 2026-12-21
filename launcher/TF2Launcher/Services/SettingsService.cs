using System;
using System.IO;
using System.Text.Json;

namespace TF2Launcher.Services
{
    public sealed class LauncherSettings
    {
        public string? GamePath { get; set; }
        public string Accent { get; set; } = "Orange";
    }

    public static class SettingsService
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static LauncherSettings Load()
        {
            try
            {
                LauncherPaths.Ensure();
                if (!File.Exists(LauncherPaths.SettingsFile))
                {
                    return new LauncherSettings();
                }

                string json = File.ReadAllText(LauncherPaths.SettingsFile);
                return JsonSerializer.Deserialize<LauncherSettings>(json, Options) ?? new LauncherSettings();
            }
            catch
            {
                return new LauncherSettings();
            }
        }

        public static void Save(LauncherSettings settings)
        {
            try
            {
                LauncherPaths.Ensure();
                string json = JsonSerializer.Serialize(settings, Options);
                File.WriteAllText(LauncherPaths.SettingsFile, json);
            }
            catch
            {
                // Settings persistence must never prevent the launcher from opening.
                // The in-memory settings remain usable for this session.
            }
        }
    }
}
