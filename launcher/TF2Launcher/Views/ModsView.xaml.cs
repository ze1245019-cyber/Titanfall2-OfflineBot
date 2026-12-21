using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class ModsView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private List<ModItem> _mods = new();
        private bool _busy;

        public ModsView()
        {
            InitializeComponent();
        }

        public void OnActivated()
        {
            _ = LoadModsAsync();
        }

        private async Task LoadModsAsync()
        {
            if (string.IsNullOrWhiteSpace(_context.GamePath))
            {
                EmptyText.Visibility = Visibility.Visible;
                ModsList.ItemsSource = null;
                SummaryText.Text = "未找到游戏。";
                return;
            }

            try
            {
                _mods = await Task.Run(() => _context.Mods.GetMods(_context.GamePath));
                ModsList.ItemsSource = _mods;
                EmptyText.Visibility = _mods.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                int enabled = _mods.Count(mod => mod.IsEnabled);
                SummaryText.Text = $"共 {_mods.Count} 个模组  ·  已启用 {enabled} 个";
            }
            catch (Exception ex)
            {
                SummaryText.Text = "读取模组失败。";
                StatusText.Text = ex.Message;
            }
        }

        private async void Toggle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: ModItem mod } || _busy)
            {
                return;
            }

            _busy = true;
            SetBusy(true);
            StatusText.Text = (mod.IsEnabled ? "正在禁用 " : "正在启用 ") + mod.Name + " ...";
            try
            {
                await _context.Mods.SetEnabledAsync(_context.GamePath, mod, !mod.IsEnabled);
                StatusText.Text = "已更新 " + mod.Name + "，重启游戏后生效。";
                await LoadModsAsync();
            }
            catch (Exception ex)
            {
                StatusText.Text = "操作失败：" + ex.Message;
                MessageBox.Show(ex.Message, "模组操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private async void Import_Click(object sender, RoutedEventArgs e)
        {
            if (_busy)
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Title = "选择 Northstar 模组压缩包",
                Filter = "ZIP 压缩包 (*.zip)|*.zip"
            };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            _busy = true;
            SetBusy(true);
            StatusText.Text = "正在导入模组压缩包...";
            try
            {
                string name = await _context.Mods.ImportArchiveAsync(_context.GamePath, dialog.FileName);
                StatusText.Text = $"已导入模组：{name}";
                await LoadModsAsync();
            }
            catch (Exception ex)
            {
                StatusText.Text = "导入失败：" + ex.Message;
                MessageBox.Show(ex.Message, "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                SetBusy(false);
            }
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_context.Status.GameFound)
            {
                _context.Game.OpenFolder(_context.GamePath, @"R2Northstar\mods");
            }
        }

        private void OpenModFolder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: ModItem mod } && System.IO.Directory.Exists(mod.FullPath))
            {
                _context.Game.OpenFolder(mod.FullPath);
            }
        }

        private void SetBusy(bool busy)
        {
            ImportButton.IsEnabled = !busy;
            ModsList.IsEnabled = !busy;
        }
    }
}
