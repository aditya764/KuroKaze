using System;
using System.Runtime.InteropServices;

namespace AsusFanControl
{
    /// <summary>
    /// Native offline backend using ASUS System Control Interface v3 (\\.\ATKACPI).
    /// Zero PsExec, zero AsusWinIO64.dll, zero SYSTEM token, zero network dependencies.
    /// </summary>
    public class AsusAtkAcpi : IDisposable
    {
        private const string DevicePath = @"\\.\ATKACPI";
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;
        private const uint IOCTL_ATKACPI = 0x0022240C;

        private const uint METHOD_DSTS = 0x53545344; // "DSTS"
        private const uint METHOD_DEVS = 0x53564544; // "DEVS"

        // Well-known ASUS TUF / ROG ATKACPI Device IDs
        public const uint DEV_CPU_FAN_RPM = 0x00110013;
        public const uint DEV_GPU_FAN_RPM = 0x00110014;
        public const uint DEV_CPU_TEMP = 0x00120094;
        public const uint DEV_GPU_TEMP = 0x00120097;
        public const uint DEV_PERF_MODE = 0x00120075; // 0=Balanced, 1=Turbo, 2=Silent
        public const uint DEV_CPU_FAN_CURVE = 0x00110024;
        public const uint DEV_GPU_FAN_CURVE = 0x00110025;
        public const uint DEV_BATT_LIMIT = 0x00120057;

        private static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(
            IntPtr hDevice,
            uint dwIoControlCode,
            byte[] lpInBuffer,
            int nInBufferSize,
            byte[] lpOutBuffer,
            int nOutBufferSize,
            out int lpBytesReturned,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private readonly object _lock = new object();
        private IntPtr _handle = INVALID_HANDLE;
        private bool _disposed;

        public bool IsAvailable { get; private set; }
        public string InitError { get; private set; }
        public string LastWriteStatus { get; private set; }
        public bool SupportsHardwareCurves { get; private set; }
        public int FanCount { get; private set; }

        public AsusAtkAcpi()
        {
            TryOpen();
        }

        private void TryOpen()
        {
            lock (_lock)
            {
                try
                {
                    _handle = CreateFileW(
                        DevicePath,
                        GENERIC_READ | GENERIC_WRITE,
                        FILE_SHARE_READ | FILE_SHARE_WRITE,
                        IntPtr.Zero,
                        OPEN_EXISTING,
                        0,
                        IntPtr.Zero);

                    if (_handle == INVALID_HANDLE)
                    {
                        IsAvailable = false;
                        InitError = "ATKACPI unavailable (Win32 error " + Marshal.GetLastWin32Error() + ")";
                        return;
                    }

                    // Probe sensors to verify live ASUS EC response
                    int cpuTemp = ReadTemp(DEV_CPU_TEMP);
                    int cpuFan = ReadDstsValue(DEV_CPU_FAN_RPM);
                    int gpuFan = ReadDstsValue(DEV_GPU_FAN_RPM);

                    if (cpuTemp <= 0 && cpuFan < 0 && gpuFan < 0)
                    {
                        CloseHandle(_handle);
                        _handle = INVALID_HANDLE;
                        IsAvailable = false;
                        InitError = "ATKACPI opened but returned no thermal sensors.";
                        return;
                    }

                    int fans = 0;
                    if (cpuFan >= 0) fans++;
                    if (gpuFan >= 0) fans++;
                    FanCount = fans > 0 ? fans : 2;

                    byte[] curveTest = ReadDstsBuffer(DEV_CPU_FAN_CURVE);
                    SupportsHardwareCurves = (curveTest != null && curveTest.Length >= 16);

                    IsAvailable = true;
                    InitError = null;
                }
                catch (Exception ex)
                {
                    IsAvailable = false;
                    InitError = ex.Message;
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            lock (_lock)
            {
                if (_handle != INVALID_HANDLE)
                {
                    try { CloseHandle(_handle); } catch { }
                    _handle = INVALID_HANDLE;
                }
            }
        }

        private byte[] CallIo(uint method, uint deviceId, byte[] argPayload)
        {
            if (_handle == INVALID_HANDLE) return null;
            int payloadLen = argPayload != null ? argPayload.Length : 4;
            int argLen = 4 + payloadLen;
            byte[] inBuf = new byte[8 + argLen];
            BitConverter.GetBytes(method).CopyTo(inBuf, 0);
            BitConverter.GetBytes((uint)argLen).CopyTo(inBuf, 4);
            BitConverter.GetBytes(deviceId).CopyTo(inBuf, 8);
            if (argPayload != null && argPayload.Length > 0)
            {
                Array.Copy(argPayload, 0, inBuf, 12, argPayload.Length);
            }

            byte[] outBuf = new byte[64];
            int returned;
            if (!DeviceIoControl(_handle, IOCTL_ATKACPI, inBuf, inBuf.Length, outBuf, outBuf.Length, out returned, IntPtr.Zero))
            {
                return null;
            }
            return outBuf;
        }

        private byte[] ReadDstsBuffer(uint deviceId)
        {
            lock (_lock)
            {
                return CallIo(METHOD_DSTS, deviceId, new byte[4]);
            }
        }

        public int ReadDstsValue(uint deviceId)
        {
            byte[] buf = ReadDstsBuffer(deviceId);
            if (buf == null) return -1;
            uint raw = BitConverter.ToUInt32(buf, 0);
            if (raw >= 65536) return (int)(raw - 65536);
            return -1;
        }

        public bool WriteDevs(uint deviceId, uint value)
        {
            lock (_lock)
            {
                byte[] res = CallIo(METHOD_DEVS, deviceId, BitConverter.GetBytes(value));
                if (res == null)
                {
                    LastWriteStatus = "IOCTL err " + Marshal.GetLastWin32Error();
                    return false;
                }
                uint code = BitConverter.ToUInt32(res, 0);
                LastWriteStatus = code == 1 ? "OK" : ("EC code " + code);
                return code == 1;
            }
        }

        public bool WriteDevsBuffer(uint deviceId, byte[] data)
        {
            lock (_lock)
            {
                byte[] res = CallIo(METHOD_DEVS, deviceId, data);
                if (res == null)
                {
                    LastWriteStatus = "IOCTL err " + Marshal.GetLastWin32Error();
                    return false;
                }
                uint code = BitConverter.ToUInt32(res, 0);
                LastWriteStatus = code == 1 ? "OK" : ("EC code " + code);
                return code == 1;
            }
        }

        public int ReadTemp(uint deviceId)
        {
            int v = ReadDstsValue(deviceId);
            if (v > 0 && v < 130) return v;
            return 0;
        }

        public int GetCpuTemp()
        {
            return ReadTemp(DEV_CPU_TEMP);
        }

        public int GetGpuTemp()
        {
            return ReadTemp(DEV_GPU_TEMP);
        }

        public int GetFanRpm(int fanIndex)
        {
            uint devId = fanIndex == 0 ? DEV_CPU_FAN_RPM : DEV_GPU_FAN_RPM;
            int raw = ReadDstsValue(devId);
            if (raw < 0) return 0;
            // ASUS ATKACPI returns RPM in hundreds (e.g. 36 -> 3600 RPM)
            if (raw < 200) return raw * 100;
            return raw;
        }

        public int GetPerfMode()
        {
            return ReadDstsValue(DEV_PERF_MODE);
        }

        public bool SetPerfMode(int mode)
        {
            // 0 = Balanced, 1 = Turbo, 2 = Silent
            return WriteDevs(DEV_PERF_MODE, (uint)mode);
        }

        public bool GetFanCurve(int fanIndex, out byte[] temps, out byte[] duties)
        {
            temps = null;
            duties = null;
            uint devId = fanIndex == 0 ? DEV_CPU_FAN_CURVE : DEV_GPU_FAN_CURVE;
            byte[] buf = ReadDstsBuffer(devId);
            if (buf == null || buf.Length < 16) return false;
            temps = new byte[8];
            duties = new byte[8];
            Array.Copy(buf, 0, temps, 0, 8);
            Array.Copy(buf, 8, duties, 0, 8);
            return true;
        }

        public bool SetFanCurve(int fanIndex, byte[] temps, byte[] duties)
        {
            if (temps == null || duties == null || temps.Length != 8 || duties.Length != 8)
                return false;
            byte[] payload = new byte[16];
            Array.Copy(temps, 0, payload, 0, 8);
            Array.Copy(duties, 0, payload, 8, 8);
            uint devId = fanIndex == 0 ? DEV_CPU_FAN_CURVE : DEV_GPU_FAN_CURVE;
            return WriteDevsBuffer(devId, payload);
        }

        public bool SetFixedFanPercent(int percent, int fanIndex)
        {
            if (percent <= 0)
            {
                // Restore native ASUS firmware fan table
                int cur = GetPerfMode();
                if (cur < 0 || cur > 2) cur = 0; // Switch out of Windows mode (3) into Balanced (0)
                return SetPerfMode(cur);
            }

            // On ASUS TUF FA506NCR, Windows Auto mode (3) ignores custom curves!
            // Ensure EC is in an active ASUS profile before applying custom fan curve.
            int activeMode = GetPerfMode();
            int desiredMode = percent >= 85 ? 1 : (percent <= 46 ? 2 : 0);
            if (activeMode < 0 || activeMode > 2 || activeMode == 3)
            {
                SetPerfMode(desiredMode);
                System.Threading.Thread.Sleep(55);
            }

            byte p = (byte)Math.Max(0, Math.Min(100, percent));
            byte[] temps = new byte[] { 30, 40, 50, 60, 70, 80, 90, 100 };
            byte[] duties = new byte[] { p, p, p, p, p, p, p, p };
            bool ok = SetFanCurve(fanIndex, temps, duties);
            if (!ok)
            {
                // Fallback: switch native ASUS firmware profile directly so fans respond
                return SetPerfMode(desiredMode);
            }
            return true;
        }
    }
}
