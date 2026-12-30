using System;
using System.IO;
using System.Windows;

namespace AsusFanControlInstaller
{
    public static class InstallerProgram
    {
        [STAThread]
        public static int Main(string[] args)
        {
            InstallOptions opts = new InstallOptions();
            bool uninstallMode = false;
            bool autoInstall = false;
            bool silent = false;
            string renderDir = null;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--uninstall") uninstallMode = true;
                else if (a == "--auto-install" || a == "--auto-uninstall") autoInstall = true;
                else if (a == "--silent") silent = true;
                else if (a == "--desktop") opts.CreateDesktopShortcut = true;
                else if (a == "--startmenu") opts.CreateStartMenuShortcut = true;
                else if (a == "--startup") opts.RunAtStartup = true;
                else if (a == "--register") opts.RegisterUninstall = true;
                else if (a == "--no-shortcuts") { opts.CreateDesktopShortcut = false; opts.CreateStartMenuShortcut = false; opts.RunAtStartup = false; opts.RegisterUninstall = false; }
                else if (a == "--delete-settings") opts.DeleteSettingsOnUninstall = true;
                else if (a.StartsWith("--dir=")) opts.InstallDir = a.Substring(6).Trim('"');
                else if (a.StartsWith("--render-check=")) renderDir = a.Substring("--render-check=".Length).Trim('"');
            }

            // If launched directly as Uninstall.exe without explicit --uninstall, default to uninstall mode
            string exeName = Path.GetFileName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            if (!uninstallMode && string.Equals(exeName, "Uninstall.exe", StringComparison.OrdinalIgnoreCase))
            {
                uninstallMode = true;
                opts.InstallDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            }

            if (silent)
            {
                try
                {
                    if (uninstallMode)
                        InstallerEngine.PerformUninstall(opts.InstallDir, opts.DeleteSettingsOnUninstall, delegate(int p, string m) { });
                    else
                        InstallerEngine.PerformInstall(opts, delegate(int p, string m) { });
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.Message);
                    return 1;
                }
            }

            if (renderDir != null)
            {
                Application appR = new Application();
                InstallerWindow winR = new InstallerWindow(opts, false, false);
                winR.RenderAllPagesToPng(renderDir);
                return 0;
            }

            // When relaunched elevated with --auto-install, respect exact passed flags
            if (autoInstall && !uninstallMode)
            {
                bool d = false, sm = false, st = false, reg = false;
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--desktop") d = true;
                    if (args[i] == "--startmenu") sm = true;
                    if (args[i] == "--startup") st = true;
                    if (args[i] == "--register") reg = true;
                }
                opts.CreateDesktopShortcut = d;
                opts.CreateStartMenuShortcut = sm;
                opts.RunAtStartup = st;
                opts.RegisterUninstall = reg;
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            InstallerWindow win = new InstallerWindow(opts, uninstallMode, autoInstall);
            app.Run(win);
            return 0;
        }
    }
}
