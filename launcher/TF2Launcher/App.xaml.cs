using System;
using System.Windows;
using System.Windows.Threading;

namespace TF2Launcher
{
    public partial class App : Application
    {
        private static bool _errorDialogOpen;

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
            if (_errorDialogOpen)
            {
                Current?.Shutdown(1);
                return;
            }

            _errorDialogOpen = true;
            try
            {
                MessageBox.Show(
                    "启动器遇到错误：\n\n" + e.Exception.Message,
                    "TF2 Launcher",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                _errorDialogOpen = false;
            }

            // An unhandled UI exception should not create an endless cascade of dialogs.
            Current?.Shutdown(1);
        }
    }
}
