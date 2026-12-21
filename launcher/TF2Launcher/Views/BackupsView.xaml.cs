using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TF2Launcher.Models;
using TF2Launcher.Services;

namespace TF2Launcher.Views
{
    public partial class BackupsView : UserControl, IRefreshable
    {
        private readonly LauncherContext _context = LauncherContext.Current;
        private bool _busy;

        public BackupsView()
        {
            InitializeComponent();
        }

        public void OnActivated()
        {
            RefreshBackups();
        }

        private void RefreshBackups()
        {
            try
            {
                List<BackupItem> backups = _context.Backups.GetBackups();
                BackupsList.ItemsSource = backups;
                EmptyText.Visibility = backups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                SummaryText.Text = $"共 {backups.Count} 份备份";
            }
            catch (Exception ex)
            {
                SummaryText.Text = "读取备份列表失败。";
                StatusText.Text = ex.Message;
            }
        }

        private async void Create_Click(object sender, RoutedEventArgs e)
        {
            if (_busy)
            {
                return;
            }
            if (!_context.Status.GameFound)
            {
                MessageBox.Show("没有找到 Titanfall 2，请先在设置中选择游戏目录。", "TF2 Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _busy = true;
            CreateButton.IsEnabled = false;
            StatusText.Text = "正在创建备份，请稍候...";
            try
            {
                BackupItem backup = await _context.Backups.CreateBackupAsync(_context.GamePath);
                StatusText.Text = "已创建备份：" + backup.Name;
                RefreshBackups();
            }
            catch (Exception ex)
            {
                StatusText.Text = "创建备份失败：" + ex.Message;
                MessageBox.Show(ex.Message, "创建备份失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                CreateButton.IsEnabled = true;
            }
        }

        private async void Restore_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: BackupItem backup } || _busy)
            {
                return;
            }
            if (!_context.Status.GameFound)
            {
                MessageBox.Show("没有找到 Titanfall 2，请先在设置中选择游戏目录。", "TF2 Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                $"将恢复备份：\n{backup.Name}\n\n恢复会覆盖当前的模组和插件文件。\n会先自动保存一份当前状态备份。\n\n继续吗？",
                "恢复备份",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            _busy = true;
            CreateButton.IsEnabled = false;
            BackupsList.IsEnabled = false;
            StatusText.Text = "正在保存当前状态，然后恢复备份...";
            try
            {
                await _context.Backups.CreateBackupAsync(_context.GamePath, "before_restore");
                await _context.Backups.RestoreBackupAsync(_context.GamePath, backup);
                StatusText.Text = "已恢复备份：" + backup.Name;
                await _context.RefreshStatusAsync();
                RefreshBackups();
            }
            catch (Exception ex)
            {
                StatusText.Text = "恢复失败：" + ex.Message;
                MessageBox.Show(ex.Message, "恢复备份失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                CreateButton.IsEnabled = true;
                BackupsList.IsEnabled = true;
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: BackupItem backup } || _busy)
            {
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                $"确定删除备份吗？\n{backup.Name}",
                "删除备份",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                _context.Backups.DeleteBackup(backup);
                StatusText.Text = "已删除备份：" + backup.Name;
                RefreshBackups();
            }
            catch (Exception ex)
            {
                StatusText.Text = "删除失败：" + ex.Message;
            }
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            LauncherPaths.Ensure();
            _context.Game.OpenFolder(LauncherPaths.BackupsDir);
        }
    }
}
