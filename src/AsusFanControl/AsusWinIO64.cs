using System;
using System.Runtime.InteropServices;

namespace AsusSystemAnalysis
{
    public static class AsusWinIO64
    {
        private const string DllName = "AsusWinIO64.dll";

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
