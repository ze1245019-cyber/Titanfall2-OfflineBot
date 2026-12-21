using System;
using System.IO;

namespace TF2Launcher.Services
{
    public static class LauncherPaths
    {
        public static string DataDir { get; } = ResolveDataDir();

        private static string ResolveDataDir()
        {
            string local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TF2Launcher");
            string portable = Path.Combine(AppContext.BaseDirectory, "data");
            string temp = Path.Combine(Path.GetTempPath(), "TF2Launcher");

            foreach (string candidate in new[] { local, portable, temp })
            {
                try
                {
                    Directory.CreateDirectory(candidate);
                    string probe = Path.Combine(candidate, ".write-test");
                    File.WriteAllText(probe, "");
                    File.Delete(probe);
                    return candidate;
                }
                catch
                {
                    // Try the next writable location.
                }
            }

            return local;
        }

        public static string SettingsFile => Path.Combine(DataDir, "settings.json");
        public static string BackupsDir => Path.Combine(DataDir, "Backups");
        public static string TempDir => Path.Combine(DataDir, "Temp");
        public static string FeedbackDir => Path.Combine(DataDir, "Feedback");

        public static void Ensure()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(BackupsDir);
            Directory.CreateDirectory(TempDir);
            Directory.CreateDirectory(FeedbackDir);
        }
    }
}
