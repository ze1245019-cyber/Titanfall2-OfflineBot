using System;
using System.IO;

namespace TF2Launcher.Services
{
    public static class LauncherPaths
    {
        public static string DataDir { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TF2Launcher");

        public static string SettingsFile => Path.Combine(DataDir, "settings.json");
        public static string BackupsDir => Path.Combine(DataDir, "Backups");
        public static string TempDir => Path.Combine(DataDir, "Temp");

        public static void Ensure()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(BackupsDir);
            Directory.CreateDirectory(TempDir);
        }
    }
}
