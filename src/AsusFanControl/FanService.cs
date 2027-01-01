using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;

namespace AsusFanControl
{
    /// <summary>
    /// Native, lightweight LocalSystem Windows Service replacing PsExec.exe.
    /// - Zero ADMIN$, zero SMB, zero C:\Windows\PSEXESVC.exe, zero Wi-Fi dependency.
    /// - Persistent multi-request Named Pipe loop (sub-millisecond IPC latency).
    /// - Hot-reloads AsusWinIO64.dll automatically if dropped in later (no manual restart needed).
    /// - Keeps Armoury Crate running untouched.
    /// </summary>
    public class KuroKazeService : ServiceBase
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        private readonly object _ctlLock = new object();
        private AsusControl _control;
        private volatile bool _stopping;
        private volatile bool _initializing = true;
        private DateTime _lastWinIoCheck = DateTime.MinValue;
        private Thread _listenThread;
        private Thread _initThread;

        public KuroKazeService()
        {
            ServiceName = FanIpc.ServiceName;
            CanStop = true;
            CanShutdown = true;
        }

        public static int RunService()
        {
            ServiceBase.Run(new ServiceBase[] { new KuroKazeService() });
            return 0;
        }

        protected override void OnStart(string[] args)
        {
            _stopping = false;
            _initializing = true;

            _initThread = new Thread(InitializeBackendWithRetry);
            _initThread.IsBackground = true;
            _initThread.Start();

            _listenThread = new Thread(PipeServerLoop);
            _listenThread.IsBackground = true;
            _listenThread.Start();
        }

        protected override void OnStop()
        {
            StopInternal(true);
        }

        protected override void OnShutdown()
        {
            StopInternal(true);
        }

        private void StopInternal(bool resetFans)
        {
            _stopping = true;

            // Wake blocking WaitForConnection cleanly
            try
            {
                using (NamedPipeClientStream wake = new NamedPipeClientStream(".", FanIpc.PipeName, PipeDirection.InOut))
                {
                    wake.Connect(150);
                }
            }
            catch { }

            if (_listenThread != null && _listenThread.IsAlive)
            {
                try { _listenThread.Join(1500); } catch { }
            }

            lock (_ctlLock)
            {
                if (_control != null)
                {
                    if (resetFans && _control.IsAvailable)
                    {
                        try { _control.SetFanSpeeds(0); } catch { }
                    }
                    try { _control.Dispose(); } catch { }
                    _control = null;
                }
            }
        }

        private static bool HasWinIoDll()
        {
            return !string.IsNullOrEmpty(AsusSystemAnalysis.AsusWinIO64.FindAvailableDllPath());
        }

        private void InitializeBackendWithRetry()
        {
            try
            {
                // Prefer WinIO as SYSTEM so fan control works without stopping Armoury Crate.
                // Skip useless WinIO retries if AsusWinIO64.dll is not present yet.
                if (HasWinIoDll())
                {
                    for (int attempt = 0; attempt < 4 && !_stopping; attempt++)
                    {
                        AsusControl ctl = new AsusControl(true, true);
                        if (ctl.IsAvailable)
                        {
                            lock (_ctlLock) { _control = ctl; }
                            return;
                        }
                        ctl.Dispose();
                        if (attempt < 3) Thread.Sleep(1200);
                    }
                }

                // Fallback to native ATKACPI if WinIO is absent or unsupported
                if (!_stopping)
                {
                    AsusControl fallback = new AsusControl(false, true);
                    lock (_ctlLock) { _control = fallback; }
                }
            }
            catch { }
            finally
            {
                _initializing = false;
                try
                {
                    GC.Collect(2, GCCollectionMode.Optimized);
                    SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1));
                }
                catch { }
            }
        }

        private bool TryHotReloadWinIoLocked()
        {
            if (!HasWinIoDll()) return false;
            if (_control != null && _control.IsAvailable && _control.BackendName == "WinIO") return true;

            AsusControl candidate = new AsusControl(true, true);
            if (candidate.IsAvailable)
            {
                if (_control != null)
                {
                    try { _control.Dispose(); } catch { }
                }
                _control = candidate;
                return true;
            }
            candidate.Dispose();
            return false;
        }

        private void PipeServerLoop()
        {
            PipeSecurity security = null;
            try { security = FanIpc.CreateServerPipeSecurity(); } catch { }

            while (!_stopping)
            {
                NamedPipeServerStream server = null;
                try
                {
                    server = new NamedPipeServerStream(
                        FanIpc.PipeName,
                        PipeDirection.InOut,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.None,
                        4096,
                        4096,
                        security);

                    server.WaitForConnection();
                    if (_stopping)
                    {
                        try { server.Dispose(); } catch { }
                        break;
                    }

                    // Keep connection open for persistent multi-request pipelining (sub-ms IPC)
                    NamedPipeServerStream accepted = server;
                    server = null;
                    ThreadPool.QueueUserWorkItem(delegate { HandleClient(accepted); });
                }
                catch
                {
                    if (server != null)
                    {
                        try { server.Dispose(); } catch { }
                    }
                    if (!_stopping) Thread.Sleep(120);
                }
            }
        }

        private void HandleClient(NamedPipeServerStream server)
        {
            try
            {
                using (server)
                using (StreamReader reader = new StreamReader(server, FanIpc.Utf8NoBom, false, 512, true))
                using (StreamWriter writer = new StreamWriter(server, FanIpc.Utf8NoBom, 512, true))
                {
                    writer.AutoFlush = true;
                    while (!_stopping && server.IsConnected)
                    {
                        string line = reader.ReadLine();
                        if (line == null) break;
                        if (line.Length > 128)
                        {
                            writer.WriteLine("ERR TOO_LONG");
                            continue;
                        }
                        string reply = ProcessCommand(line.Trim());
                        writer.WriteLine(reply);
                    }
                }
            }
            catch { }
        }

        private string ProcessCommand(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return "ERR EMPTY";

            string[] parts = cmd.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "ERR EMPTY";

            string op = parts[0].ToUpperInvariant();

            if (_initializing)
                return "ERR INITIALIZING";

            lock (_ctlLock)
            {
                if (op == "RELOAD")
                {
                    TryHotReloadWinIoLocked();
                    if (_control == null || !_control.IsAvailable)
                    {
                        _control = new AsusControl(false, true);
                    }
                    if (_control == null || !_control.IsAvailable) return "ERR UNAVAILABLE";
                    return string.Format(CultureInfo.InvariantCulture, "OK RELOADED {0} {1}",
                        _control.BackendName, _control.HealthyTable_FanCounts());
                }

                // Auto-upgrade from ATKACPI to WinIO if user dropped AsusWinIO64.dll into folder
                if (op == "PING" && (_control == null || _control.BackendName != "WinIO"))
                {
                    if ((DateTime.UtcNow - _lastWinIoCheck).TotalSeconds > 2.0)
                    {
                        _lastWinIoCheck = DateTime.UtcNow;
                        if (HasWinIoDll()) TryHotReloadWinIoLocked();
                    }
                }

                if (_control == null || !_control.IsAvailable)
                    return "ERR UNAVAILABLE";

                if (op == "PING")
                {
                    int fc = _control.HealthyTable_FanCounts();
                    int ac = AsusControl.DetectArmouryCrate() ? 1 : 0;
                    return string.Format(CultureInfo.InvariantCulture, "OK PONG {0} {1} {2}",
                        _control.BackendName, fc, ac);
                }

                if (op == "STATUS")
                {
                    int cpu = (int)_control.Thermal_Read_Cpu_Temperature();
                    int? gpu = _control.ReadGpuTemperatureSafe();
                    int? board = _control.ReadBoardTemperatureSafe();
                    int? vram = _control.ReadGpuVramTemperatureSafe();
                    List<int> rpms = _control.GetFanSpeeds();
                    int fc = rpms.Count > 0 ? rpms.Count : _control.HealthyTable_FanCounts();
                    string rpmCsv = rpms.Count > 0 ? string.Join(",", rpms) : "-";
                    return string.Format(CultureInfo.InvariantCulture, "OK {0} {1} {2} {3} {4} {5}",
                        cpu,
                        gpu.HasValue ? gpu.Value : -1,
                        board.HasValue ? board.Value : -1,
                        vram.HasValue ? vram.Value : -1,
                        fc,
                        rpmCsv);
                }

                if (op == "SET" && parts.Length == 3)
                {
                    int idx, pct;
                    if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) ||
                        !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out pct))
                        return "ERR BAD_ARGS";
                    if (idx < 0 || idx > 15) return "ERR BAD_FAN";
                    pct = pct <= 0 ? 0 : Math.Max(1, Math.Min(100, pct));
                    _control.SetFanSpeed(pct, (byte)idx);
                    return "OK " + (_control.LastWriteStatus ?? "WinIO OK");
                }

                if (op == "SETALL" && parts.Length == 2)
                {
                    int pct;
                    if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out pct))
                        return "ERR BAD_ARGS";
                    pct = pct <= 0 ? 0 : Math.Max(1, Math.Min(100, pct));
                    _control.SetFanSpeeds(pct);
                    return "OK " + (_control.LastWriteStatus ?? "WinIO OK");
                }

                if (op == "SETDUTY" && parts.Length == 3)
                {
                    int idx, duty;
                    if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) ||
                        !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out duty))
                        return "ERR BAD_ARGS";
                    if (idx < 0 || idx > 15) return "ERR BAD_FAN";
                    duty = Math.Max(0, Math.Min(255, duty));
                    _control.SetFanSpeed((byte)duty, (byte)idx);
                    return "OK " + (_control.LastWriteStatus ?? "WinIO OK");
                }

                if (op == "SETALLDUTY" && parts.Length == 2)
                {
                    int duty;
                    if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out duty))
                        return "ERR BAD_ARGS";
                    duty = Math.Max(0, Math.Min(255, duty));
                    _control.SetFanSpeeds((byte)duty);
                    return "OK " + (_control.LastWriteStatus ?? "WinIO OK");
                }

                return "ERR UNKNOWN_CMD";
            }
        }
    }
}
