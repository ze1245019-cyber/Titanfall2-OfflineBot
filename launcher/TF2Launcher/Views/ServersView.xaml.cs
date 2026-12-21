using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class ServersView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private List<ServerEntry> _allServers = new();
        private DateTime _lastLoadedUtc = DateTime.MinValue;
        private bool _loading;

        public ServersView()
        {
            InitializeComponent();
        }

        public void OnActivated()
        {
            if (_allServers.Count == 0 || DateTime.UtcNow - _lastLoadedUtc > TimeSpan.FromSeconds(30))
            {
                _ = LoadServersAsync();
            }
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadServersAsync();
        }

        private async Task LoadServersAsync()
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            RefreshButton.IsEnabled = false;
            StatusText.Text = "正在从 Northstar 主服务器获取列表...";
            try
            {
                _allServers = await _context.Servers.GetServersAsync();
                _lastLoadedUtc = DateTime.UtcNow;
                ApplyFilter();
                StatusText.Text = "列表已更新。服务器连接请在 Northstar 在线模式或游戏内服务器浏览器中进行。";
            }
            catch (Exception ex)
            {
                StatusText.Text = "获取服务器列表失败：" + ex.Message;
                SummaryText.Text = "列表不可用";
            }
            finally
            {
                _loading = false;
                RefreshButton.IsEnabled = true;
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string query = (SearchBox.Text ?? "").Trim();
            List<ServerEntry> filtered = string.IsNullOrWhiteSpace(query)
                ? _allServers
                : _allServers.Where(server =>
                    server.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || server.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || server.Map.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || server.Playlist.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || server.Region.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || server.Id.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            ServersList.ItemsSource = filtered;
            int players = filtered.Sum(server => server.PlayerCount);
            SummaryText.Text = $"共 {filtered.Count} 个服务器  ·  在线玩家 {players}";
        }

        private void CopyServer_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: ServerEntry server })
            {
                string text = $"{server.Name} | {server.Id} | {server.Map} | {server.Playlist} | {server.PlayerText}";
                try
                {
                    Clipboard.SetText(text);
                    StatusText.Text = "服务器信息已复制。";
                }
                catch (Exception ex)
                {
                    StatusText.Text = "复制失败：" + ex.Message;
                }
            }
        }

        private void OpenWeb_Click(object sender, RoutedEventArgs e)
        {
            _context.Game.OpenUrl("https://northstar.tf/servers/");
        }
    }
}
