using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using AsusSystemAnalysis;

namespace AsusFanControl
{
    public class AsusControl : IDisposable
    {
        private readonly object _ioLock = new object();
        private AsusAtkAcpi _atk;
        private FanIpcClient _ipc;
        private FanIpcStatus _lastIpcStatus;
        private DateTime _lastIpcTime = DateTime.MinValue;
        private bool _winIoInitialized;
        private bool _disposed;

        public bool IsAvailable { get; private set; }
        public bool IsServiceBacked { get; private set; }
        public string BackendName { get; private set; } // "ATKACPI", "WinIO", or "None"
        public string InitError { get; private set; }
        public string LastWriteStatus { get; private set; }
        public bool ArmouryCrateDetected { get; private set; }
        public bool SupportsPerfModes { get; private set; }
        public bool SupportsHardwareCurves { get; private set; }

        public AsusControl() : this(false, false) { }

        public AsusControl(bool forceWinIo) : this(forceWinIo, false) { }

        internal AsusControl(bool forceWinIo, bool skipIpc)
        {
            BackendName = "None";
            ArmouryCrateDetected = DetectArmouryCrate();
            TryInitialize(forceWinIo, skipIpc);
        }

        public static bool DetectArmouryCrate()
        {
            try
            {
                if (System.Diagnostics.Process.GetProcessesByName("ArmouryCrate.Service").Length > 0) return true;
                if (System.Diagnostics.Process.GetProcessesByName("ArmouryCrateControlInterface").Length > 0) return true;
            }
            catch { }
            return false;
        }

        private void TryInitialize(bool forceWinIo, bool skipIpc)
        {
            lock (_ioLock)
            {
                // 0. Preferred for installed apps: local SYSTEM helper service (KuroKazeSvc)
                // Zero PsExec, zero ADMIN$, zero SMB, zero UAC, works offline alongside Armoury Crate.
                if (!skipIpc)
                {
                    try
                    {
                        FanIpcClient client = new FanIpcClient();
                        if (client.TryPing(280))
                        {
                            _ipc = client;
                            IsAvailable = true;
                            IsServiceBacked = true;
                            BackendName = string.IsNullOrEmpty(client.BackendName) ? "WinIO" : client.BackendName;
                            SupportsPerfModes = false;
                            SupportsHardwareCurves = false;
                            ArmouryCrateDetected = client.ArmouryCrateDetected || ArmouryCrateDetected;
                            InitError = null;
                            return;
                        }
                    }
                    catch { }
                }

                // 1. Primary direct: Native ASUS System Control Interface v3 (\\.\ATKACPI)
                // Skipped only if caller explicitly passes --winio
                if (!forceWinIo)
                {
                    try
                    {
                        _atk = new AsusAtkAcpi();
                        if (_atk.IsAvailable)
                        {
                            IsAvailable = true;
                            BackendName = "ATKACPI";
                            SupportsPerfModes = true;
                            SupportsHardwareCurves = _atk.SupportsHardwareCurves;
                            InitError = null;
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        InitError = ex.Message;
                    }
                }

                // 2. Legacy Fallback: AsusWinIO64.dll (older non-ATKACPI ASUS laptops)
                try
                {
                    string dllPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AsusWinIO64.dll");
                    if (!File.Exists(dllPath))
                    {
                        IsAvailable = false;
                        BackendName = "None";
                        if (string.IsNullOrEmpty(InitError))
                            InitError = _atk != null ? _atk.InitError : "No ASUS thermal backend found.";
                        return;
                    }

                    AsusWinIO64.InitializeWinIo();
                    _winIoInitialized = true;

                    int fans = AsusWinIO64.HealthyTable_FanCounts();
                    ulong temp = AsusWinIO64.Thermal_Read_Cpu_Temperature();
                    if (fans > 0 || (temp > 5 && temp < 130))
                    {
                        IsAvailable = true;
                        BackendName = "WinIO";
                        SupportsPerfModes = false;
                        SupportsHardwareCurves = false;
                        InitError = null;
                    }
                    else
                    {
                        IsAvailable = false;
                        BackendName = "None";
                        InitError = string.Format("ATKACPI: {0} | WinIO: fans={1}, temp={2}",
                            _atk != null ? _atk.InitError : "n/a", fans, temp);
                    }
                }
                catch (Exception ex)
                {
                    IsAvailable = false;
                    BackendName = "None";
                    InitError = ex.Message;
                }
            }
        }

        ~AsusControl()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            _disposed = true;
            lock (_ioLock)
            {
                if (_atk != null)
                {
                    _atk.Dispose();
                    _atk = null;
                }
                if (_ipc != null)
                {
                    _ipc.Dispose();
                    _ipc = null;
                }
                if (_winIoInitialized)
                {
                    try { AsusWinIO64.ShutdownWinIo(); } catch { }
                    _winIoInitialized = false;
                }
            }
        }

        public static byte PercentToDuty(int percent)
        {
            if (percent <= 0) return 0;
            if (percent >= 100) return 255;
            return (byte)((percent / 100.0f) * 255.0f);
        }

        public void SetFanSpeed(byte value, byte fanIndex)
        {
            if (!IsAvailable) return;
            if (IsServiceBacked && _ipc != null)
            {
                _ipc.SetFanDutyByte(fanIndex, value);
                LastWriteStatus = _ipc.LastWriteStatus ?? "WinIO OK";
                return;
            }
            if (BackendName == "ATKACPI")
            {
                int pct = value <= 0 ? 0 : (int)Math.Round((value / 255.0) * 100.0);
                _atk.SetFixedFanPercent(pct, fanIndex);
                return;
            }
            lock (_ioLock)
            {
                AsusWinIO64.HealthyTable_SetFanIndex(fanIndex);
                char mode = value > 0 ? (char)1 : (char)0;
                AsusWinIO64.HealthyTable_SetFanTestMode(mode);
                AsusWinIO64.HealthyTable_SetFanPwmDuty(value);
            }
        }

        public void SetFanSpeed(int percent, byte fanIndex)
        {
            if (!IsAvailable) return;
            if (IsServiceBacked && _ipc != null)
            {
                _ipc.SetFanPercent(fanIndex, percent);
                LastWriteStatus = _ipc.LastWriteStatus ?? "WinIO OK";
                return;
            }
            if (BackendName == "ATKACPI")
            {
                bool ok = _atk.SetFixedFanPercent(percent, fanIndex);
                if (!ok)
                {
                    LastWriteStatus = "EC: " + (_atk.LastWriteStatus ?? "rejected");
                }
                else if (ArmouryCrateDetected)
                {
                    LastWriteStatus = "Blocked by Armoury Crate (mode " + _atk.GetPerfMode() + ")";
                }
                else
                {
                    LastWriteStatus = "EC OK";
                }
                return;
            }
            SetFanSpeed(PercentToDuty(percent), fanIndex);
            LastWriteStatus = "WinIO OK";
        }

        public void SetFanSpeeds(byte value)
        {
            if (!IsAvailable) return;
            if (IsServiceBacked && _ipc != null)
            {
                _ipc.SetAllFansDutyByte(value);
                LastWriteStatus = _ipc.LastWriteStatus ?? "WinIO OK";
                return;
            }
            int fanCount = HealthyTable_FanCounts();
            if (fanCount <= 0) return;

            for (byte fanIndex = 0; fanIndex < fanCount; fanIndex++)
            {
                SetFanSpeed(value, fanIndex);
                if (fanIndex + 1 < fanCount) Thread.Sleep(20);
            }
        }

        public void SetFanSpeeds(int percent)
        {
            if (!IsAvailable) return;
            if (IsServiceBacked && _ipc != null)
            {
                _ipc.SetAllFansPercent(percent);
                LastWriteStatus = _ipc.LastWriteStatus ?? "WinIO OK";
                return;
            }
            if (BackendName == "ATKACPI")
            {
                if (percent <= 0)
                {
                    int cur = _atk.GetPerfMode();
                    if (cur < 0 || cur > 2) cur = 0;
                    bool ok = _atk.SetPerfMode(cur);
                    LastWriteStatus = ok ? "EC Auto OK" : ("EC: " + (_atk.LastWriteStatus ?? "rejected"));
                    return;
                }
                int fc = _atk.FanCount;
                bool allOk = true;
                for (int i = 0; i < fc; i++)
                {
                    if (!_atk.SetFixedFanPercent(percent, i)) allOk = false;
                }
                LastWriteStatus = !allOk
                    ? ("EC: " + (_atk.LastWriteStatus ?? "rejected"))
                    : (ArmouryCrateDetected ? ("Blocked by Armoury Crate (mode " + _atk.GetPerfMode() + ")") : "EC OK");
                return;
            }
            SetFanSpeeds(PercentToDuty(percent));
            LastWriteStatus = "WinIO OK";
        }

        private FanIpcStatus GetIpcStatusCached()
        {
            lock (_ioLock)
            {
                if (_ipc == null) return null;
                if (_lastIpcStatus == null || (DateTime.UtcNow - _lastIpcTime).TotalMilliseconds > 400)
                {
                    FanIpcStatus st = _ipc.GetStatus();
                    if (st != null)
                    {
                        _lastIpcStatus = st;
                        _lastIpcTime = DateTime.UtcNow;
                    }
                }
                return _lastIpcStatus;
            }
        }

        public int GetFanSpeed(byte fanIndex)
        {
            if (!IsAvailable) return 0;
            if (IsServiceBacked)
            {
                FanIpcStatus st = GetIpcStatusCached();
                if (st != null && fanIndex < st.Rpms.Count) return st.Rpms[fanIndex];
                return 0;
            }
            if (BackendName == "ATKACPI")
            {
                return _atk.GetFanRpm(fanIndex);
            }
            lock (_ioLock)
            {
                AsusWinIO64.HealthyTable_SetFanIndex(fanIndex);
                return AsusWinIO64.HealthyTable_FanRPM();
            }
        }

        public List<int> GetFanSpeeds()
        {
            List<int> list = new List<int>();
            if (!IsAvailable) return list;
            if (IsServiceBacked)
            {
                FanIpcStatus st = GetIpcStatusCached();
                if (st != null) list.AddRange(st.Rpms);
                return list;
            }
            if (BackendName == "ATKACPI")
            {
                for (int i = 0; i < _atk.FanCount; i++) list.Add(_atk.GetFanRpm(i));
                return list;
            }
            lock (_ioLock)
            {
                int fanCount = AsusWinIO64.HealthyTable_FanCounts();
                if (fanCount < 0 || fanCount > 16) return list;
                for (byte fanIndex = 0; fanIndex < fanCount; fanIndex++)
                {
                    AsusWinIO64.HealthyTable_SetFanIndex(fanIndex);
                    list.Add(AsusWinIO64.HealthyTable_FanRPM());
                }
            }
            return list;
        }

        public int HealthyTable_FanCounts()
        {
            if (!IsAvailable) return 0;
            if (IsServiceBacked && _ipc != null) return _ipc.FanCount;
            if (BackendName == "ATKACPI") return _atk.FanCount;
            lock (_ioLock)
            {
                try
                {
                    int c = AsusWinIO64.HealthyTable_FanCounts();
                    return (c >= 0 && c <= 16) ? c : 0;
                }
                catch { return 0; }
            }
        }

        public ulong Thermal_Read_Cpu_Temperature()
        {
            if (!IsAvailable) return 0;
            if (IsServiceBacked)
            {
                FanIpcStatus st = GetIpcStatusCached();
                return st != null ? (ulong)Math.Max(0, st.CpuTemp) : 0;
            }
            if (BackendName == "ATKACPI") return (ulong)Math.Max(0, _atk.GetCpuTemp());
            lock (_ioLock)
            {
                try { return AsusWinIO64.Thermal_Read_Cpu_Temperature(); }
                catch { return 0; }
            }
        }

        public int? ReadGpuTemperatureSafe()
        {
            if (!IsAvailable) return null;
            if (IsServiceBacked)
            {
                FanIpcStatus st = GetIpcStatusCached();
                return st != null ? st.GpuTemp : null;
            }
            if (BackendName == "ATKACPI")
            {
                int g = _atk.GetGpuTemp();
                if (g >= 10 && g <= 125) return g;
                return null;
            }
            return ReadGpuVramTemperatureSafe();
        }

        public int GetPerfMode()
        {
            if (BackendName == "ATKACPI" && _atk != null) return _atk.GetPerfMode();
            return -1;
        }

        public bool TryReloadServiceBackend()
        {
            if (IsServiceBacked && _ipc != null)
            {
                bool ok = _ipc.ReloadBackend();
                if (ok && !string.IsNullOrEmpty(_ipc.BackendName))
                {
                    BackendName = _ipc.BackendName;
                    _lastIpcStatus = null;
                }
                return ok;
            }
            return false;
        }

        public bool SetPerfMode(int mode)
        {
            if (BackendName == "ATKACPI" && _atk != null) return _atk.SetPerfMode(mode);
            return false;
        }

        public bool ReadHardwareCurve(int fanIndex, out byte[] temps, out byte[] duties)
        {
            temps = null;
            duties = null;
            if (BackendName == "ATKACPI" && _atk != null)
                return _atk.GetFanCurve(fanIndex, out temps, out duties);
            return false;
        }

        public bool WriteHardwareCurve(int fanIndex, byte[] temps, byte[] duties)
        {
            if (BackendName == "ATKACPI" && _atk != null)
            {
                // Leave Windows Auto mode (3) before writing custom hardware curve
                int cur = _atk.GetPerfMode();
                if (cur < 0 || cur > 2)
                {
                    _atk.SetPerfMode(0);
                    Thread.Sleep(55);
                }
                bool ok = _atk.SetFanCurve(fanIndex, temps, duties);
                LastWriteStatus = ok ? "EC Curve OK" : ("EC: " + (_atk.LastWriteStatus ?? "rejected"));
                return ok;
            }
            return false;
        }

        public int? ReadBoardTemperatureSafe()
        {
            if (!IsAvailable || BackendName == "ATKACPI") return null;
            if (IsServiceBacked)
            {
                FanIpcStatus st = GetIpcStatusCached();
                return st != null ? st.BoardTemp : null;
            }
            lock (_ioLock)
            {
                try
                {
                    ulong t = AsusWinIO64.Thermal_Read_BoardTS0L_Temperature();
                    if (t >= 10 && t <= 125) return (int)t;
                }
                catch { }
                return null;
            }
        }

        public int? ReadGpuVramTemperatureSafe()
        {
            if (!IsAvailable || BackendName == "ATKACPI") return null;
            if (IsServiceBacked)
            {
                FanIpcStatus st = GetIpcStatusCached();
                return st != null ? st.GpuVramTemp : null;
            }
            lock (_ioLock)
            {
                try
                {
                    ulong t = AsusWinIO64.Thermal_Read_GpuVram_Temperature();
                    if (t >= 10 && t <= 125) return (int)t;
                }
                catch { }
                return null;
            }
        }
    }
}
