using System;
using System.Windows;
using System.Windows.Threading;

namespace TF2Launcher
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += OnDispatcherUnhandledException;

            var context = Services.LauncherContext.Current;
            context.ApplySavedTheme();

            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            MessageBox.Show(
                "启动器遇到错误：\n\n" + e.Exception.Message,
                "TF2 Launcher",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
