using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace AsusFanControl
{
    /// <summary>
    /// Strictly local, whitelisted Named Pipe protocol between the non-elevated KuroKaze GUI
    /// and the LocalSystem KuroKazeSvc helper service. Zero network, zero PsExec, zero shell execution.
    /// </summary>
    public static class FanIpc
    {
        public const string PipeName = "KuroKazeFanControl";
        public const string ServiceName = "KuroKazeSvc";
        public static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        public static PipeSecurity CreateServerPipeSecurity()
        {
            PipeSecurity ps = new PipeSecurity();

            SecurityIdentifier systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            SecurityIdentifier adminSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            SecurityIdentifier interactiveSid = new SecurityIdentifier(WellKnownSidType.InteractiveSid, null);
            SecurityIdentifier networkSid = new SecurityIdentifier(WellKnownSidType.NetworkSid, null);

            ps.AddAccessRule(new PipeAccessRule(systemSid, PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(adminSid, PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(interactiveSid, PipeAccessRights.ReadWrite, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(networkSid, PipeAccessRights.FullControl, AccessControlType.Deny));

            return ps;
        }

        public static string SendRequest(string command, int timeoutMs = 600)
        {
            if (string.IsNullOrEmpty(command)) return null;
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(
                    ".", PipeName, PipeDirection.InOut, PipeOptions.None))
                {
                    client.Connect(timeoutMs);
                    using (StreamWriter writer = new StreamWriter(client, Utf8NoBom, 512, true))
                    using (StreamReader reader = new StreamReader(client, Utf8NoBom, false, 512, true))
                    {
                        writer.AutoFlush = true;
                        writer.WriteLine(command);
                        return reader.ReadLine();
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }

    public class FanIpcStatus
    {
        public int CpuTemp;
        public int? GpuTemp;
        public int? BoardTemp;
        public int? GpuVramTemp;
        public int FanCount;
        public List<int> Rpms = new List<int>();
    }

    public class FanIpcClient
    {
        public bool IsConnected { get; private set; }
        public string BackendName { get; private set; }
        public int FanCount { get; private set; }
        public bool ArmouryCrateDetected { get; private set; }
        public string LastWriteStatus { get; private set; }

        public bool TryPing(int timeoutMs = 300)
        {
            string resp = FanIpc.SendRequest("PING", timeoutMs);
            if (string.IsNullOrEmpty(resp) || !resp.StartsWith("OK PONG ", StringComparison.Ordinal))
            {
                IsConnected = false;
                return false;
            }

            string[] parts = resp.Split(' ');
            if (parts.Length >= 5)
            {
                BackendName = parts[2];
                int fc;
                if (int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out fc))
                    FanCount = fc;
                ArmouryCrateDetected = (parts[4] == "1");
                IsConnected = true;
                return true;
            }

            IsConnected = false;
            return false;
        }

        public FanIpcStatus GetStatus()
        {
            string resp = FanIpc.SendRequest("STATUS", 900);
            if (string.IsNullOrEmpty(resp) || !resp.StartsWith("OK ", StringComparison.Ordinal))
                return null;

            string[] parts = resp.Split(' ');
            if (parts.Length < 6) return null;

            FanIpcStatus st = new FanIpcStatus();
            int v;
            if (int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                st.CpuTemp = v;
            if (int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0)
                st.GpuTemp = v;
            if (int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0)
                st.BoardTemp = v;
            if (int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0)
                st.GpuVramTemp = v;
            if (int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0 && v <= 16)
                st.FanCount = v;

            if (parts.Length >= 7 && !string.IsNullOrEmpty(parts[6]) && parts[6] != "-")
            {
                string[] rpmParts = parts[6].Split(',');
                for (int i = 0; i < rpmParts.Length; i++)
                {
                    int rpm;
                    if (int.TryParse(rpmParts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out rpm))
                        st.Rpms.Add(rpm);
                }
            }

            if (st.FanCount > 0) FanCount = st.FanCount;
            return st;
        }

        public bool SetFanPercent(int fanIndex, int percent)
        {
            int idx = Math.Max(0, Math.Min(15, fanIndex));
            int pct = percent <= 0 ? 0 : Math.Max(1, Math.Min(100, percent));
            string resp = FanIpc.SendRequest("SET " + idx + " " + pct, 1200);
            if (!string.IsNullOrEmpty(resp) && resp.StartsWith("OK", StringComparison.Ordinal))
            {
                LastWriteStatus = resp.Length > 3 ? resp.Substring(3) : "WinIO OK";
                return true;
            }
            LastWriteStatus = string.IsNullOrEmpty(resp) ? "Service offline" : resp;
            return false;
        }

        public bool SetAllFansPercent(int percent)
        {
            int pct = percent <= 0 ? 0 : Math.Max(1, Math.Min(100, percent));
            string resp = FanIpc.SendRequest("SETALL " + pct, 1200);
            if (!string.IsNullOrEmpty(resp) && resp.StartsWith("OK", StringComparison.Ordinal))
            {
                LastWriteStatus = resp.Length > 3 ? resp.Substring(3) : "WinIO OK";
                return true;
            }
            LastWriteStatus = string.IsNullOrEmpty(resp) ? "Service offline" : resp;
            return false;
        }

        public bool SetFanDutyByte(int fanIndex, byte duty)
        {
            int idx = Math.Max(0, Math.Min(15, fanIndex));
            string resp = FanIpc.SendRequest("SETDUTY " + idx + " " + duty, 1200);
            if (!string.IsNullOrEmpty(resp) && resp.StartsWith("OK", StringComparison.Ordinal))
            {
                LastWriteStatus = resp.Length > 3 ? resp.Substring(3) : "WinIO OK";
                return true;
            }
            LastWriteStatus = string.IsNullOrEmpty(resp) ? "Service offline" : resp;
            return false;
        }

        public bool SetAllFansDutyByte(byte duty)
        {
            string resp = FanIpc.SendRequest("SETALLDUTY " + duty, 1200);
            if (!string.IsNullOrEmpty(resp) && resp.StartsWith("OK", StringComparison.Ordinal))
            {
                LastWriteStatus = resp.Length > 3 ? resp.Substring(3) : "WinIO OK";
                return true;
            }
            LastWriteStatus = string.IsNullOrEmpty(resp) ? "Service offline" : resp;
            return false;
        }
    }
}
