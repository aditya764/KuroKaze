using System;
using System.IO;
using System.Windows;

namespace AsusFanControlGUI
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool forceWinIo = false;
            // Headless visual check mode: renders all 3 tabs to PNG and exits
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--winio") forceWinIo = true;
                if (args[i].StartsWith("--render-check="))
                {
                    string outDir = args[i].Substring("--render-check=".Length);
                    Application appCheck = new Application();
                    MainWindow winCheck = new MainWindow(forceWinIo);
                    winCheck.RenderAllTabsToPng(outDir);
                    return 0;
                }
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                MessageBox.Show(
                    "Unexpected error:\n\n" + e.Exception.Message,
                    "KuroKaze",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                e.Handled = true;
            };

            MainWindow mainWindow = new MainWindow(forceWinIo);
            app.Run(mainWindow);
            return 0;
        }
    }
}
