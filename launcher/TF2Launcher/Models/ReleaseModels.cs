using System;
using System.Collections.Generic;

namespace TF2Launcher.Models
{
    public sealed class ReleaseAssetInfo
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
        public string BrowserDownloadUrl { get; set; } = "";
        public long Size { get; set; }
    }

    public sealed class ReleaseInfo
    {
        public string Repository { get; set; } = "";
        public string TagName { get; set; } = "";
        public string Name { get; set; } = "";
        public string Body { get; set; } = "";
        public bool Draft { get; set; }
        public bool Prerelease { get; set; }
        public DateTimeOffset? PublishedAt { get; set; }
        public List<ReleaseAssetInfo> Assets { get; set; } = new();
    }

    public sealed class ReleasePackage
    {
        public ReleaseInfo Release { get; set; } = new();
        public ReleaseAssetInfo Asset { get; set; } = new();
        public Version Version { get; set; } = new(0, 0);

        public string VersionText => Version.ToString(3);
    }

    public sealed class LauncherUpdateInfo
    {
        public string CurrentVersion { get; set; } = "";
        public string LatestVersion { get; set; } = "";
        public ReleaseInfo? Release { get; set; }
        public ReleaseAssetInfo? Asset { get; set; }
        public bool UpdateAvailable { get; set; }
    }
}
