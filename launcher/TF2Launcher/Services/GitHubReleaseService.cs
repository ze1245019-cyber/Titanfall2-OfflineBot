using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TF2Launcher.Models;

namespace TF2Launcher.Services
{
    public sealed class GitHubReleaseService
    {
        private const string Owner = "ze1245019-cyber";
        private const string Repo = "Titanfall2-OfflineBot";
        private const string LauncherTagPrefix = "launcher-v";
        private const string OfflineAssetPrefix = "Titanfall2_OfflineBot_Patch_";
        private const string OfflineAssetSuffix = "_Share.zip";

        private static readonly HttpClient ApiClient = CreateClient(true);
        private static readonly HttpClient DownloadClient = CreateClient(false);

        private IReadOnlyList<ReleaseInfo>? _cache;
        private DateTime _cacheUtc;

        public void InvalidateCache()
        {
            _cache = null;
            _cacheUtc = DateTime.MinValue;
        }

        public async Task<LauncherUpdateInfo> GetLauncherUpdateInfoAsync(CancellationToken cancellationToken = default)
        {
            Version current = CurrentVersion();
            LauncherUpdateInfo result = new LauncherUpdateInfo
            {
                CurrentVersion = current.ToString(3),
                LatestVersion = current.ToString(3)
            };

            IReadOnlyList<ReleaseInfo> releases = await GetReleasesAsync(cancellationToken);
            ReleasePackage? best = null;
            foreach (ReleaseInfo release in releases)
            {
                if (release.Draft || release.Prerelease
                    || !release.TagName.StartsWith(LauncherTagPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!TryParseVersion(release.TagName[LauncherTagPrefix.Length..], out Version? version))
                {
                    continue;
                }

                ReleaseAssetInfo? asset = release.Assets
                    .Where(a => a.Name.StartsWith("TF2Launcher-", StringComparison.OrdinalIgnoreCase)
                        && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                        && !a.Name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(a => a.Name.Contains(version.ToString(3), StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .FirstOrDefault();
                if (asset == null)
                {
                    continue;
                }

                if (best == null || version > best.Version)
                {
                    best = new ReleasePackage { Release = release, Asset = asset, Version = version };
                }
            }

            if (best != null)
            {
                result.LatestVersion = best.Version.ToString(3);
                result.Release = best.Release;
                result.Asset = best.Asset;
                result.UpdateAvailable = best.Version > current;
            }

            return result;
        }

        public async Task<ReleasePackage?> GetLatestOfflinePackageAsync(CancellationToken cancellationToken = default)
        {
            IReadOnlyList<ReleaseInfo> releases = await GetReleasesAsync(cancellationToken);
            ReleasePackage? best = null;

            foreach (ReleaseInfo release in releases)
            {
                if (release.Draft || release.Prerelease)
                {
                    continue;
                }

                ReleaseAssetInfo? asset = release.Assets.FirstOrDefault(a =>
                    a.Name.StartsWith(OfflineAssetPrefix, StringComparison.OrdinalIgnoreCase)
                    && a.Name.EndsWith(OfflineAssetSuffix, StringComparison.OrdinalIgnoreCase));
                if (asset == null)
                {
                    continue;
                }

                Version version = ParseVersionFromText(release.TagName)
                    ?? ParseVersionFromText(asset.Name)
                    ?? new Version(0, 0);

                if (best == null
                    || version > best.Version
                    || (version == best.Version && (release.PublishedAt ?? DateTimeOffset.MinValue) > (best.Release.PublishedAt ?? DateTimeOffset.MinValue)))
                {
                    best = new ReleasePackage { Release = release, Asset = asset, Version = version };
                }
            }

            return best;
        }

        public async Task<ReleasePackage?> GetNorthstarPackageAsync(CancellationToken cancellationToken = default)
        {
            ReleaseInfo? release = await GetReleaseByTagAsync("R2Northstar/Northstar", "v1.31.16", cancellationToken);
            if (release == null)
            {
                return null;
            }

            ReleaseAssetInfo? asset = release.Assets.FirstOrDefault(a =>
                a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                && a.Name.Contains("1.31.16", StringComparison.OrdinalIgnoreCase));
            if (asset == null)
            {
                return null;
            }

            return new ReleasePackage
            {
                Release = release,
                Asset = asset,
                Version = new Version(1, 31, 16)
            };
        }

        public async Task DownloadAssetAsync(
            ReleaseInfo release,
            ReleaseAssetInfo asset,
            string destinationPath,
            IProgress<double>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(release.Repository))
            {
                throw new InvalidOperationException("发布信息缺少仓库名。");
            }

            string? parent = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            Exception? firstError = null;
            if (!string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
            {
                try
                {
                    using HttpResponseMessage response = await DownloadClient.GetAsync(
                        asset.BrowserDownloadUrl,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken);
                    response.EnsureSuccessStatusCode();
                    await SaveResponseToFileAsync(response, destinationPath, asset.Size, progress, cancellationToken);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    firstError = ex;
                    TryDelete(destinationPath);
                }
            }

            try
            {
                Uri apiUri = new($"https://api.github.com/repos/{release.Repository}/releases/assets/{asset.Id}");
                using var request = new HttpRequestMessage(HttpMethod.Get, apiUri);
                request.Headers.Accept.ParseAdd("application/octet-stream");
                using HttpResponseMessage response = await DownloadClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);
                response.EnsureSuccessStatusCode();
                await SaveResponseToFileAsync(response, destinationPath, asset.Size, progress, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                TryDelete(destinationPath);
                throw new InvalidOperationException(
                    "下载失败：" + (firstError?.Message ?? ex.Message),
                    firstError ?? ex);
            }
        }

        public async Task<bool> VerifyChecksumAsync(
            ReleaseInfo release,
            ReleaseAssetInfo asset,
            string filePath,
            CancellationToken cancellationToken = default)
        {
            ReleaseAssetInfo? checksumAsset = release.Assets.FirstOrDefault(a =>
                string.Equals(a.Name, asset.Name + ".sha256", StringComparison.OrdinalIgnoreCase));
            if (checksumAsset == null)
            {
                return true;
            }

            string checksumPath = filePath + ".sha256";
            try
            {
                await DownloadAssetAsync(release, checksumAsset, checksumPath, null, cancellationToken);
                string text = File.ReadAllText(checksumPath);
                Match match = Regex.Match(text, @"[0-9a-fA-F]{64}");
                if (!match.Success)
                {
                    return false;
                }

                using FileStream stream = File.OpenRead(filePath);
                using SHA256 sha = SHA256.Create();
                string actual = Convert.ToHexString(sha.ComputeHash(stream));
                return string.Equals(actual, match.Value, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return false;
            }
            finally
            {
                TryDelete(checksumPath);
            }
        }

        private async Task<IReadOnlyList<ReleaseInfo>> GetReleasesAsync(CancellationToken cancellationToken)
        {
            if (_cache != null && DateTime.UtcNow - _cacheUtc < TimeSpan.FromMinutes(5))
            {
                return _cache;
            }

            string url = $"https://api.github.com/repos/{Owner}/{Repo}/releases?per_page=50";
            using HttpResponseMessage response = await ApiClient.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync(cancellationToken);
            _cache = ParseReleases(json, Owner + "/" + Repo);
            _cacheUtc = DateTime.UtcNow;
            return _cache;
        }

        private async Task<ReleaseInfo?> GetReleaseByTagAsync(
            string repository,
            string tag,
            CancellationToken cancellationToken)
        {
            string url = $"https://api.github.com/repos/{repository}/releases/tags/{Uri.EscapeDataString(tag)}";
            using HttpResponseMessage response = await ApiClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken);
            using JsonDocument document = JsonDocument.Parse(json);
            return ParseRelease(document.RootElement, repository);
        }

        private static List<ReleaseInfo> ParseReleases(string json, string repository)
        {
            var result = new List<ReleaseInfo>();
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                result.Add(ParseRelease(element, repository));
            }
            return result;
        }

        private static ReleaseInfo ParseRelease(JsonElement element, string repository)
        {
            var release = new ReleaseInfo
            {
                Repository = repository,
                TagName = GetString(element, "tag_name"),
                Name = GetString(element, "name"),
                Body = GetString(element, "body"),
                Draft = GetBool(element, "draft"),
                Prerelease = GetBool(element, "prerelease"),
                PublishedAt = DateTimeOffset.TryParse(GetString(element, "published_at"), out DateTimeOffset date)
                    ? date
                    : null
            };

            if (element.TryGetProperty("assets", out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in assets.EnumerateArray())
                {
                    release.Assets.Add(new ReleaseAssetInfo
                    {
                        Id = GetLong(item, "id"),
                        Name = GetString(item, "name"),
                        BrowserDownloadUrl = GetString(item, "browser_download_url"),
                        Size = GetLong(item, "size")
                    });
                }
            }

            return release;
        }

        private static async Task SaveResponseToFileAsync(
            HttpResponseMessage response,
            string destinationPath,
            long expectedSize,
            IProgress<double>? progress,
            CancellationToken cancellationToken)
        {
            await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var output = new FileStream(
                destinationPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true);

            byte[] buffer = new byte[81920];
            long total = response.Content.Headers.ContentLength ?? expectedSize;
            long written = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                written += read;
                if (total > 0)
                {
                    progress?.Report(Math.Clamp((double)written / total, 0, 1));
                }
            }
        }

        private static Version CurrentVersion()
        {
            Version? version = Assembly.GetExecutingAssembly().GetName().Version;
            if (version == null)
            {
                return new Version(0, 2, 0);
            }
            return new Version(version.Major, version.Minor, Math.Max(0, version.Build));
        }

        private static bool TryParseVersion(string text, out Version version)
        {
            string normalized = text.Trim().TrimStart('v', 'V');
            if (Version.TryParse(normalized, out Version? parsed))
            {
                version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
                return true;
            }
            version = new Version(0, 0, 0);
            return false;
        }

        private static Version? ParseVersionFromText(string text)
        {
            Match match = Regex.Match(text, @"(\d+)\.(\d+)(?:\.(\d+))?");
            if (!match.Success)
            {
                return null;
            }
            return new Version(
                int.Parse(match.Groups[1].Value),
                int.Parse(match.Groups[2].Value),
                match.Groups[3].Success ? int.Parse(match.Groups[3].Value) : 0);
        }

        private static HttpClient CreateClient(bool api)
        {
            var client = new HttpClient
            {
                Timeout = api ? TimeSpan.FromSeconds(30) : TimeSpan.FromMinutes(20)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TF2Launcher/0.2.0");
            if (api)
            {
                client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            }
            return client;
        }

        private static string GetString(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? ""
                : "";
        }

        private static bool GetBool(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;
        }

        private static long GetLong(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.TryGetInt64(out long result)
                ? result
                : 0;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Best effort.
            }
        }
    }
}
