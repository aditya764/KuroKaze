using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace AsusSystemAnalysis
{
    public static class AsusWinIO64
    {
        private const string DllName = "AsusWinIO64.dll";
        private const uint LOAD_WITH_ALTERED_SEARCH_PATH = 0x00000008;

        private static readonly object _loadLock = new object();
        private static IntPtr _moduleHandle = IntPtr.Zero;
        private static string _resolvedPath;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryExW(string lpFileName, IntPtr hFile, uint dwFlags);

        public static string LoadedPath { get { return _resolvedPath; } }

        /// <summary>
        /// Finds AsusWinIO64.dll without requiring redistribution:
        /// 1. Local app folder (if user placed a copy beside the EXE).
        /// 2. Official signed copy already installed by ASUS in Windows DriverStore (asussci2.inf).
        /// </summary>
        public static string FindAvailableDllPath()
        {
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, DllName);
            if (File.Exists(local)) return local;

            try
            {
                string repo = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "DriverStore", "FileRepository");
                if (!Directory.Exists(repo)) return null;

                string[] dirs = Directory.GetDirectories(repo, "asussci2.inf_*");
                string bestPath = null;
                Version bestVer = new Version(0, 0, 0, 0);
                DateTime bestTime = DateTime.MinValue;

                for (int i = 0; i < dirs.Length; i++)
                {
                    string candidate = Path.Combine(dirs[i], "ASUSSystemAnalysis", DllName);
                    if (!File.Exists(candidate)) continue;

                    Version ver = new Version(0, 0, 0, 0);
                    try
                    {
                        FileVersionInfo vi = FileVersionInfo.GetVersionInfo(candidate);
                        ver = new Version(vi.FileMajorPart, vi.FileMinorPart, vi.FileBuildPart, vi.FilePrivatePart);
                    }
                    catch { }

                    DateTime wt = DateTime.MinValue;
                    try { wt = File.GetLastWriteTimeUtc(candidate); } catch { }

                    int cmp = ver.CompareTo(bestVer);
                    if (bestPath == null || cmp > 0 || (cmp == 0 && wt > bestTime))
                    {
                        bestPath = candidate;
                        bestVer = ver;
                        bestTime = wt;
                    }
                }
                return bestPath;
            }
            catch
            {
                return null;
            }
        }

        public static bool TryPreload(out string error)
        {
            error = null;
            lock (_loadLock)
            {
                if (_moduleHandle != IntPtr.Zero) return true;

                string path = FindAvailableDllPath();
                if (string.IsNullOrEmpty(path))
                {
                    error = "AsusWinIO64.dll not found locally or in ASUS DriverStore.";
                    return false;
                }

                IntPtr h = LoadLibraryExW(path, IntPtr.Zero, LOAD_WITH_ALTERED_SEARCH_PATH);
                if (h == IntPtr.Zero)
                {
                    error = "LoadLibraryExW failed (Win32 error " + Marshal.GetLastWin32Error() + ") for " + path;
                    return false;
                }

                _moduleHandle = h;
                _resolvedPath = path;
                return true;
            }
        }

        [DllImport(DllName, EntryPoint = "InitializeWinIo", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern void InitializeWinIo();

        [DllImport(DllName, EntryPoint = "ShutdownWinIo", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern void ShutdownWinIo();

        [DllImport(DllName, EntryPoint = "HealthyTable_FanCounts", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern int HealthyTable_FanCounts();

        [DllImport(DllName, EntryPoint = "HealthyTable_SetFanIndex", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern void HealthyTable_SetFanIndex(byte index);

        [DllImport(DllName, EntryPoint = "HealthyTable_FanRPM", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern int HealthyTable_FanRPM();

        [DllImport(DllName, EntryPoint = "HealthyTable_SetFanTestMode", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern void HealthyTable_SetFanTestMode(char mode);

        [DllImport(DllName, EntryPoint = "HealthyTable_SetFanPwmDuty", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern void HealthyTable_SetFanPwmDuty(short duty);

        [DllImport(DllName, EntryPoint = "Thermal_Read_Cpu_Temperature", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern ulong Thermal_Read_Cpu_Temperature();

        // Optional read-only telemetry exports (probed safely at runtime)
        [DllImport(DllName, EntryPoint = "Thermal_Read_BoardTS0L_Temperature", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern ulong Thermal_Read_BoardTS0L_Temperature();

        [DllImport(DllName, EntryPoint = "Thermal_Read_GpuVram_Temperature", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern ulong Thermal_Read_GpuVram_Temperature();

        [DllImport(DllName, EntryPoint = "Thermal_Read_CpuPackagePower", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi)]
        public static extern double Thermal_Read_CpuPackagePower();
    }
}
