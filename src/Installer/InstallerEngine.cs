using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

namespace AsusFanControlInstaller
{
    public class InstallOptions
    {
        public string InstallDir { get; set; }
        public bool CreateDesktopShortcut { get; set; }
        public bool CreateStartMenuShortcut { get; set; }
        public bool RunAtStartup { get; set; }
        public bool RegisterUninstall { get; set; }
        public bool DeleteSettingsOnUninstall { get; set; }

        public InstallOptions()
        {
            InstallDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "KuroKaze");
            CreateDesktopShortcut = true;
            CreateStartMenuShortcut = true;
            RunAtStartup = false;
            RegisterUninstall = true;
            DeleteSettingsOnUninstall = false;
        }
    }

    public class PayloadItem
    {
        public string ResourceName { get; set; }
        public string RelativePath { get; set; }
        public string DisplayName { get; set; }
        public bool Optional { get; set; }

        public PayloadItem(string res, string rel, string disp, bool optional = false)
        {
            ResourceName = res;
            RelativePath = rel;
            DisplayName = disp;
            Optional = optional;
        }
    }

    public static class InstallerEngine
    {
        public const string AppName = "KuroKaze";
        public const string AppVersion = "2.1.0";
        public const string Publisher = "KuroKaze";
        public const string UninstallKeyName = "KuroKaze_Thermal";
        public const string ShortcutName = "KuroKaze.lnk";
        public const string FanIpcServiceName = "KuroKazeSvc";

        // Delete NTFS Zone.Identifier stream so extracted files never trigger SmartScreen/MOTW prompts
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool DeleteFileW(string lpFileName);

        public static readonly PayloadItem[] Payloads = new PayloadItem[]
        {
            new PayloadItem("AsusFanControl.exe", "AsusFanControl.exe", "CLI utility"),
            new PayloadItem("AsusFanControl.exe.config", "AsusFanControl.exe.config", "CLI offline config"),
            new PayloadItem("AsusFanControlGUI.exe", "AsusFanControlGUI.exe", "Control dashboard UI"),
            new PayloadItem("AsusFanControlGUI.exe.config", "AsusFanControlGUI.exe.config", "GUI offline config"),
            new PayloadItem("AsusWinIO64.dll", "AsusWinIO64.dll", "ASUS WinIO driver library", true),
            new PayloadItem("PsExec.exe", "PsExec.exe", "Sysinternals SYSTEM launcher", true),
            new PayloadItem("run.bat", "run.bat", "Elevation launcher script"),
            new PayloadItem("app.ico", "assets\\app.ico", "Application icon"),
            new PayloadItem("icon_256.png", "assets\\icon_256.png", "High-DPI brand icon"),
            new PayloadItem("README.md", "README.md", "Offline documentation")
        };

        public static bool IsAdministrator()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static bool NeedsElevationForPath(string dir, bool registerSystemWide)
        {
            if (IsAdministrator()) return false;
            if (registerSystemWide) return true;
            try
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                if (!string.IsNullOrEmpty(pf) && dir.StartsWith(pf, StringComparison.OrdinalIgnoreCase)) return true;
                if (!string.IsNullOrEmpty(pf86) && dir.StartsWith(pf86, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        public static string BuildArgs(InstallOptions opt)
        {
            List<string> args = new List<string>();
            args.Add("--auto-install");
            args.Add("--dir=\"" + opt.InstallDir.TrimEnd('\\') + "\"");
            if (opt.CreateDesktopShortcut) args.Add("--desktop");
            if (opt.CreateStartMenuShortcut) args.Add("--startmenu");
            if (opt.RunAtStartup) args.Add("--startup");
            if (opt.RegisterUninstall) args.Add("--register");
            return string.Join(" ", args);
        }

        public static bool RelaunchElevated(string arguments)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Assembly.GetExecutingAssembly().Location;
                psi.Arguments = arguments;
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void PerformInstall(InstallOptions opt, Action<int, string> progress)
        {
            if (string.IsNullOrWhiteSpace(opt.InstallDir))
                throw new InvalidOperationException("Install directory cannot be empty.");

            string targetDir = Path.GetFullPath(opt.InstallDir.Trim());
            Directory.CreateDirectory(targetDir);
            Directory.CreateDirectory(Path.Combine(targetDir, "assets"));

            // Stop any running instance and helper service cleanly before overwriting EXEs
            progress(6, "Stopping existing instances & service...");
            TryStopExistingInstances();
            StopAndWaitService(FanIpcServiceName, 3000);

            Assembly asm = Assembly.GetExecutingAssembly();
            int total = Payloads.Length;
            for (int i = 0; i < total; i++)
            {
                PayloadItem p = Payloads[i];
                int pct = 10 + (int)(((i + 1) / (double)total) * 62.0);
                progress(pct, "Extracting " + p.RelativePath + "...");

                string outPath = Path.Combine(targetDir, p.RelativePath);
                string parent = Path.GetDirectoryName(outPath);
                if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);

                using (Stream src = asm.GetManifestResourceStream(p.ResourceName))
                {
                    if (src == null)
                    {
                        if (p.Optional)
                        {
                            progress(pct, "Skipping optional " + p.RelativePath + " (not bundled)...");
                            continue;
                        }
                        throw new InvalidOperationException("Embedded payload missing: " + p.ResourceName);
                    }
                    using (FileStream dst = File.Create(outPath))
                    {
                        src.CopyTo(dst);
                    }
                }
                TryUnblockFile(outPath);
            }

            // Copy installer itself as Uninstall.exe
            progress(78, "Installing uninstaller...");
            string selfExe = asm.Location;
            string uninstExe = Path.Combine(targetDir, "Uninstall.exe");
            if (!string.Equals(Path.GetFullPath(selfExe), Path.GetFullPath(uninstExe), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfExe, uninstExe, true);
                TryUnblockFile(uninstExe);
            }

            string runBat = Path.Combine(targetDir, "run.bat");
            string guiExe = Path.Combine(targetDir, "AsusFanControlGUI.exe");
            string iconPath = Path.Combine(targetDir, "assets", "app.ico");

            // Install & start local SYSTEM helper service (replaces PsExec completely)
            bool svcInstalled = false;
            if (IsAdministrator())
            {
                progress(80, "Installing KuroKazeSvc helper service...");
                svcInstalled = InstallAndStartHelperService(Path.Combine(targetDir, "AsusFanControl.exe"));
            }

            // When KuroKazeSvc is installed, launch GUI directly (ZERO cmd.exe flash, ZERO PsExec!)
            string shortcutTarget = svcInstalled ? guiExe : runBat;
            string shortcutArgs = svcInstalled ? "--winio" : "";
            int shortcutStyle = svcInstalled ? 1 : 7;

            if (opt.CreateDesktopShortcut)
            {
                progress(84, "Creating Desktop shortcut...");
                string deskDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(deskDir, ShortcutName), shortcutTarget, targetDir, iconPath, "Launch KuroKaze (Offline WinIO — works with Armoury Crate)", shortcutStyle, shortcutArgs);
            }

            if (opt.CreateStartMenuShortcut)
            {
                progress(89, "Creating Start Menu shortcuts...");
                string progDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "KuroKaze");
                Directory.CreateDirectory(progDir);
                CreateShortcut(Path.Combine(progDir, ShortcutName), shortcutTarget, targetDir, iconPath, "Launch KuroKaze (Offline WinIO)", shortcutStyle, shortcutArgs);
                CreateShortcut(Path.Combine(progDir, "Uninstall KuroKaze.lnk"), uninstExe, targetDir, iconPath, "Uninstall KuroKaze", 1, "--uninstall");
            }

            if (opt.RunAtStartup)
            {
                progress(93, "Configuring startup shortcut...");
                string startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                CreateShortcut(Path.Combine(startupDir, ShortcutName), shortcutTarget, targetDir, iconPath, "Launch KuroKaze at sign-in", shortcutStyle, shortcutArgs);
            }

            if (opt.RegisterUninstall)
            {
                progress(96, "Registering in Windows Installed Apps...");
                RegisterUninstallEntry(targetDir, uninstExe, iconPath);
            }

            progress(100, "Installation complete.");
        }

        public static void PerformUninstall(string targetDir, bool deleteSettings, Action<int, string> progress)
        {
            progress(12, "Stopping running instances & service...");
            TryStopExistingInstances();
            RemoveHelperService();

            // Remove shortcuts
            progress(28, "Removing shortcuts...");
            TryDeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutName));
            TryDeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), ShortcutName));
            string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "KuroKaze");
            if (Directory.Exists(startDir))
            {
                try { Directory.Delete(startDir, true); } catch { }
            }
            string oldStartDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Asus Fan Control");
            if (Directory.Exists(oldStartDir))
            {
                try { Directory.Delete(oldStartDir, true); } catch { }
            }

            // Remove uninstall registry key (check both HKLM and HKCU)
            progress(45, "Removing registry entry...");
            TryDeleteUninstallKey(Registry.LocalMachine);
            TryDeleteUninstallKey(Registry.CurrentUser);

            // Delete installed files
            progress(65, "Removing application files...");
            if (!string.IsNullOrEmpty(targetDir) && Directory.Exists(targetDir))
            {
                for (int i = 0; i < Payloads.Length; i++)
                {
                    TryDeleteFile(Path.Combine(targetDir, Payloads[i].RelativePath));
                }
                if (deleteSettings)
                {
                    TryDeleteFile(Path.Combine(targetDir, "settings.json"));
                }

                string assetsDir = Path.Combine(targetDir, "assets");
                if (Directory.Exists(assetsDir))
                {
                    try { Directory.Delete(assetsDir, true); } catch { }
                }

                // Schedule self-deletion of Uninstall.exe & empty folder after exit
                progress(90, "Scheduling cleanup...");
                string selfExe = Assembly.GetExecutingAssembly().Location;
                if (selfExe.StartsWith(targetDir, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        string cmd = string.Format("/c ping 127.0.0.1 -n 4 >nul & del /f /q \"{0}\" & rmdir \"{1}\"", selfExe, targetDir.TrimEnd('\\'));
                        ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmd);
                        psi.CreateNoWindow = true;
                        psi.UseShellExecute = false;
                        psi.WindowStyle = ProcessWindowStyle.Hidden;
                        Process.Start(psi);
                    }
                    catch { }
                }
                else
                {
                    TryDeleteFile(Path.Combine(targetDir, "Uninstall.exe"));
                    try { Directory.Delete(targetDir, false); } catch { }
                }
            }

            progress(100, "Uninstall complete.");
        }

        public static string GetAvailableDiskSpaceLabel(string path)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(path));
                if (string.IsNullOrEmpty(root)) return "Unknown";
                DriveInfo di = new DriveInfo(root);
                if (!di.IsReady) return "Unknown";
                double gb = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                if (gb >= 1.0) return gb.ToString("0.0") + " GB";
                double mb = di.AvailableFreeSpace / (1024.0 * 1024.0);
                return mb.ToString("0") + " MB";
            }
            catch
            {
                return "Unknown";
            }
        }

        private static void RegisterUninstallEntry(string targetDir, string uninstExe, string iconPath)
        {
            RegistryKey root = IsAdministrator() ? Registry.LocalMachine : Registry.CurrentUser;
            string subPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + UninstallKeyName;
            using (RegistryKey key = root.CreateSubKey(subPath))
            {
                if (key == null) return;
                key.SetValue("DisplayName", AppName);
                key.SetValue("DisplayVersion", AppVersion);
                key.SetValue("Publisher", Publisher);
                key.SetValue("DisplayIcon", iconPath);
                key.SetValue("InstallLocation", targetDir);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                key.SetValue("UninstallString", "\"" + uninstExe + "\" --uninstall --dir=\"" + targetDir.TrimEnd('\\') + "\"");
                key.SetValue("QuietUninstallString", "\"" + uninstExe + "\" --uninstall --silent --dir=\"" + targetDir.TrimEnd('\\') + "\"");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", 2200, RegistryValueKind.DWord);
            }
        }

        private static void TryDeleteUninstallKey(RegistryKey root)
        {
            try
            {
                string subPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + UninstallKeyName;
                root.DeleteSubKeyTree(subPath, false);
            }
            catch { }
        }

        private static void CreateShortcut(string lnkPath, string targetPath, string workDir, string iconPath, string desc, int windowStyle, string args = "")
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { desc });
                scType.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, shortcut, new object[] { windowStyle });
                if (!string.IsNullOrEmpty(args))
                    scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { args });
                if (File.Exists(iconPath))
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconPath + ",0" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch { }
        }

        public static void LaunchInstalledApp(string targetDir)
        {
            try
            {
                string runBat = Path.Combine(targetDir, "run.bat");
                if (File.Exists(runBat))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = runBat;
                    psi.WorkingDirectory = targetDir;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
            }
            catch { }
        }

        private static void TryStopExistingInstances()
        {
            string[] names = new string[] { "AsusFanControlGUI", "AsusFanControl" };
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(names[i]);
                    for (int j = 0; j < procs.Length; j++)
                    {
                        try
                        {
                            procs[j].CloseMainWindow();
                            if (!procs[j].WaitForExit(1200)) procs[j].Kill();
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }

        private static int RunSc(string args, int timeoutMs)
        {
            string ignored;
            return RunSc(args, timeoutMs, out ignored);
        }

        private static int RunSc(string args, int timeoutMs, out string stdOut)
        {
            stdOut = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("sc.exe", args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return -1;
                    }
                    try { stdOut = p.StandardOutput.ReadToEnd(); } catch { }
                    return p.ExitCode;
                }
            }
            catch
            {
                return -1;
            }
        }

        private static void StopAndWaitService(string name, int waitMs)
        {
            try
            {
                string outText;
                int q = RunSc("query " + name, 1500, out outText);
                if (q != 0) return; // Not installed
                if (outText != null && outText.IndexOf("STOPPED", StringComparison.OrdinalIgnoreCase) >= 0) return;

                RunSc("stop " + name, 4000);
                int waited = 0;
                while (waited < waitMs)
                {
                    if (RunSc("query " + name, 1500, out outText) != 0) break;
                    if (outText != null && outText.IndexOf("STOPPED", StringComparison.OrdinalIgnoreCase) >= 0) break;
                    System.Threading.Thread.Sleep(250);
                    waited += 250;
                }
            }
            catch { }
        }

        private static bool InstallAndStartHelperService(string cliExePath)
        {
            try
            {
                if (!File.Exists(cliExePath)) return false;
                string binPathArg = "\\\"" + cliExePath + "\\\" --service";
                int exists = RunSc("query " + FanIpcServiceName, 3000);
                int cfgRc;
                if (exists == 0)
                {
                    cfgRc = RunSc("config " + FanIpcServiceName + " binPath= \"" + binPathArg + "\" start= auto DisplayName= \"KuroKaze Thermal Helper\"", 5000);
                }
                else
                {
                    cfgRc = RunSc("create " + FanIpcServiceName + " binPath= \"" + binPathArg + "\" start= auto DisplayName= \"KuroKaze Thermal Helper\"", 5000);
                }
                RunSc("description " + FanIpcServiceName + " \"Native local ASUS thermal service replacing PsExec (offline, works alongside Armoury Crate).\"", 4000);
                RunSc("failure " + FanIpcServiceName + " reset= 60 actions= restart/2000/restart/5000/none/0", 4000);
                RunSc("start " + FanIpcServiceName, 6000);
                return cfgRc == 0;
            }
            catch
            {
                return false;
            }
        }

        private static void RemoveHelperService()
        {
            try
            {
                if (!IsAdministrator()) return;
                StopAndWaitService(FanIpcServiceName, 2500);
                RunSc("delete " + FanIpcServiceName, 4000);
            }
            catch { }
        }

        private static void TryUnblockFile(string path)
        {
            try { DeleteFileW(path + ":Zone.Identifier"); } catch { }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }
}
