using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using TF2Launcher.Models;

namespace TF2Launcher.Services
{
    public sealed class ServerBrowserService
    {
        private static readonly HttpClient Client = CreateClient();
        private const string ServersUrl = "https://northstar.tf/client/servers";

        public async Task<List<ServerEntry>> GetServersAsync()
        {
            string json = await Client.GetStringAsync(ServersUrl);
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("Northstar 服务器列表返回了意外的数据格式。");
            }

            var servers = new List<ServerEntry>();
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                string name = ServerEntry.CleanText(GetString(element, "name"));
                string region = ServerEntry.CleanText(GetString(element, "region"));
                string description = ServerEntry.CleanText(GetString(element, "description"));
                string map = ServerEntry.CleanText(GetString(element, "map"));
                string playlist = ServerEntry.CleanText(GetString(element, "playlist"));

                int modCount = 0;
                if (element.TryGetProperty("modInfo", out JsonElement modInfo)
                    && modInfo.ValueKind == JsonValueKind.Object
                    && modInfo.TryGetProperty("Mods", out JsonElement mods)
                    && mods.ValueKind == JsonValueKind.Array)
                {
                    modCount = mods.GetArrayLength();
                }

                servers.Add(new ServerEntry
                {
                    Id = GetString(element, "id"),
                    Name = string.IsNullOrWhiteSpace(name) ? "未命名服务器" : name,
                    Region = region,
                    Description = description,
                    PlayerCount = GetInt(element, "playerCount"),
                    MaxPlayers = GetInt(element, "maxPlayers"),
                    Map = string.IsNullOrWhiteSpace(map) ? "未知地图" : map,
                    Playlist = string.IsNullOrWhiteSpace(playlist) ? "未知模式" : playlist,
                    HasPassword = GetBool(element, "hasPassword"),
                    ModCount = modCount
                });
            }

            servers.Sort((a, b) =>
            {
                int byPlayers = b.PlayerCount.CompareTo(a.PlayerCount);
                return byPlayers != 0 ? byPlayers : StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            });
            return servers;
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("R2Northstar/1.31.16");
            return client;
        }

        private static string GetString(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? ""
                : "";
        }

        private static int GetInt(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int result)
                ? result
                : 0;
        }

        private static bool GetBool(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;
        }
    }
}
