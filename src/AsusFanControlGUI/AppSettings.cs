using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AsusFanControlGUI
{
    public class CurvePoint
    {
        public double Temp { get; set; }
        public double Duty { get; set; }

        public CurvePoint() { }

        public CurvePoint(double temp, double duty)
        {
            Temp = temp;
            Duty = duty;
        }
    }

    /// <summary>
    /// Portable settings with a tiny zero-dependency JSON serializer/parser
    /// (drops System.Web.Extensions.dll / ASP.NET JavaScriptSerializer to save RAM).
    /// </summary>
    public class AppSettings
    {
        public const int SafeMin = 40;
        public const int SafeMax = 99;

        public int FanSpeed { get; set; }
        public List<int> PerFanSpeeds { get; set; }
        public bool SyncAllFans { get; set; }
        public string Mode { get; set; } // "Auto", "Manual", "Curve"
        public bool TurnOffControlOnExit { get; set; }
        public bool ForbidUnsafeSettings { get; set; }
        public bool MinimizeToTrayOnClose { get; set; }
        public bool AutoRefreshStats { get; set; }
        public int RefreshIntervalMs { get; set; }
        public int CurveHysteresisC { get; set; }
        public List<CurvePoint> CurvePoints { get; set; }

        public AppSettings()
        {
            ResetToDefaults();
        }

        public void ResetToDefaults()
        {
            FanSpeed = 65;
            PerFanSpeeds = new List<int> { 65, 65 };
            SyncAllFans = true;
            Mode = "Auto";
            TurnOffControlOnExit = true;
            ForbidUnsafeSettings = true;
            MinimizeToTrayOnClose = false;
            AutoRefreshStats = true;
            RefreshIntervalMs = 2000;
            CurveHysteresisC = 3;
            CurvePoints = GetPresetCurve("Balanced");
        }

        public static List<CurvePoint> GetPresetCurve(string name)
        {
            if (name == "Silent")
            {
                return new List<CurvePoint>
                {
                    new CurvePoint(40, 40),
                    new CurvePoint(58, 45),
                    new CurvePoint(72, 58),
                    new CurvePoint(84, 78),
                    new CurvePoint(94, 99)
                };
            }
            if (name == "Aggressive")
            {
                return new List<CurvePoint>
                {
                    new CurvePoint(38, 48),
                    new CurvePoint(50, 62),
                    new CurvePoint(62, 78),
                    new CurvePoint(74, 92),
                    new CurvePoint(82, 99)
                };
            }
            if (name == "Cool & Quiet")
            {
                return new List<CurvePoint>
                {
                    new CurvePoint(40, 40),
                    new CurvePoint(52, 48),
                    new CurvePoint(65, 60),
                    new CurvePoint(78, 76),
                    new CurvePoint(88, 95)
                };
            }
            // Balanced
            return new List<CurvePoint>
            {
                new CurvePoint(40, 40),
                new CurvePoint(55, 52),
                new CurvePoint(68, 68),
                new CurvePoint(78, 84),
                new CurvePoint(88, 99)
            };
        }

        public int ClampDuty(int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            if (ForbidUnsafeSettings)
            {
                if (percent < SafeMin) percent = SafeMin;
                if (percent > SafeMax) percent = SafeMax;
            }
            return percent;
        }

        public int EvaluateCurve(double tempC)
        {
            if (CurvePoints == null || CurvePoints.Count == 0)
                return ClampDuty(65);

            List<CurvePoint> sorted = new List<CurvePoint>(CurvePoints);
            sorted.Sort(delegate(CurvePoint a, CurvePoint b) { return a.Temp.CompareTo(b.Temp); });

            double duty;
            if (tempC <= sorted[0].Temp)
            {
                duty = sorted[0].Duty;
            }
            else if (tempC >= sorted[sorted.Count - 1].Temp)
            {
                duty = sorted[sorted.Count - 1].Duty;
            }
            else
            {
                duty = sorted[0].Duty;
                for (int i = 0; i < sorted.Count - 1; i++)
                {
                    CurvePoint p0 = sorted[i];
                    CurvePoint p1 = sorted[i + 1];
                    if (tempC >= p0.Temp && tempC <= p1.Temp)
                    {
                        double span = p1.Temp - p0.Temp;
                        double t = span > 0.001 ? (tempC - p0.Temp) / span : 0.0;
                        duty = p0.Duty + (p1.Duty - p0.Duty) * t;
                        break;
                    }
                }
            }

            return ClampDuty((int)Math.Round(duty));
        }

        public static string SettingsPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json"); }
        }

        private static int ParseInt(string json, string key, int fallback)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+)");
            int val;
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
                return val;
            return fallback;
        }

        private static bool ParseBool(string json, string key, bool fallback)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
            if (m.Success) return string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
            return fallback;
        }

        private static string ParseString(string json, string key, string fallback)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]*)\"");
            if (m.Success) return m.Groups[1].Value;
            return fallback;
        }

        private static List<int> ParseIntList(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (!m.Success) return null;
            List<int> list = new List<int>();
            MatchCollection nums = Regex.Matches(m.Groups[1].Value, "-?\\d+");
            for (int i = 0; i < nums.Count; i++)
            {
                int v;
                if (int.TryParse(nums[i].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                    list.Add(v);
            }
            return list.Count > 0 ? list : null;
        }

        private static List<CurvePoint> ParseCurvePoints(string json)
        {
            Match m = Regex.Match(json, "\"CurvePoints\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (!m.Success) return null;
            List<CurvePoint> pts = new List<CurvePoint>();
            MatchCollection objs = Regex.Matches(m.Groups[1].Value, "\\{([^\\}]*)\\}");
            for (int i = 0; i < objs.Count; i++)
            {
                string obj = objs[i].Groups[1].Value;
                Match mt = Regex.Match(obj, "\"Temp\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
                Match md = Regex.Match(obj, "\"Duty\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
                double t, d;
                if (mt.Success && md.Success &&
                    double.TryParse(mt.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out t) &&
                    double.TryParse(md.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                {
                    pts.Add(new CurvePoint(t, d));
                }
            }
            return pts.Count >= 2 ? pts : null;
        }

        public static AppSettings Load()
        {
            try
            {
                string path = SettingsPath;
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    AppSettings s = new AppSettings();
                    s.FanSpeed = ParseInt(json, "FanSpeed", s.FanSpeed);
                    s.SyncAllFans = ParseBool(json, "SyncAllFans", s.SyncAllFans);
                    s.Mode = ParseString(json, "Mode", s.Mode);
                    s.TurnOffControlOnExit = ParseBool(json, "TurnOffControlOnExit", s.TurnOffControlOnExit);
                    s.ForbidUnsafeSettings = ParseBool(json, "ForbidUnsafeSettings", s.ForbidUnsafeSettings);
                    s.MinimizeToTrayOnClose = ParseBool(json, "MinimizeToTrayOnClose", s.MinimizeToTrayOnClose);
                    s.AutoRefreshStats = ParseBool(json, "AutoRefreshStats", s.AutoRefreshStats);
                    s.RefreshIntervalMs = ParseInt(json, "RefreshIntervalMs", s.RefreshIntervalMs);
                    s.CurveHysteresisC = ParseInt(json, "CurveHysteresisC", s.CurveHysteresisC);

                    List<int> pfs = ParseIntList(json, "PerFanSpeeds");
                    if (pfs != null) s.PerFanSpeeds = pfs;
                    else s.PerFanSpeeds = new List<int> { s.FanSpeed, s.FanSpeed };

                    List<CurvePoint> cps = ParseCurvePoints(json);
                    if (cps != null) s.CurvePoints = cps;

                    if (s.RefreshIntervalMs < 500) s.RefreshIntervalMs = 2000;
                    if (s.Mode != "Auto" && s.Mode != "Manual" && s.Mode != "Curve") s.Mode = "Auto";
                    return s;
                }
            }
            catch
            {
                // Fall back to defaults on corrupt settings file
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder(320);
                sb.Append('{');
                sb.Append("\"FanSpeed\":").Append(FanSpeed.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"PerFanSpeeds\":[");
                if (PerFanSpeeds != null)
                {
                    for (int i = 0; i < PerFanSpeeds.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(PerFanSpeeds[i].ToString(CultureInfo.InvariantCulture));
                    }
                }
                sb.Append(']');
                sb.Append(",\"SyncAllFans\":").Append(SyncAllFans ? "true" : "false");
                sb.Append(",\"Mode\":\"").Append(Mode == "Manual" || Mode == "Curve" ? Mode : "Auto").Append('"');
                sb.Append(",\"TurnOffControlOnExit\":").Append(TurnOffControlOnExit ? "true" : "false");
                sb.Append(",\"ForbidUnsafeSettings\":").Append(ForbidUnsafeSettings ? "true" : "false");
                sb.Append(",\"MinimizeToTrayOnClose\":").Append(MinimizeToTrayOnClose ? "true" : "false");
                sb.Append(",\"AutoRefreshStats\":").Append(AutoRefreshStats ? "true" : "false");
                sb.Append(",\"RefreshIntervalMs\":").Append(RefreshIntervalMs.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"CurveHysteresisC\":").Append(CurveHysteresisC.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"CurvePoints\":[");
                if (CurvePoints != null)
                {
                    for (int i = 0; i < CurvePoints.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append("{\"Temp\":")
                          .Append(CurvePoints[i].Temp.ToString("0.#", CultureInfo.InvariantCulture))
                          .Append(",\"Duty\":")
                          .Append(CurvePoints[i].Duty.ToString("0.#", CultureInfo.InvariantCulture))
                          .Append('}');
                    }
                }
                sb.Append("]}");
                File.WriteAllText(SettingsPath, sb.ToString());
            }
            catch
            {
                // Ignore read-only folder errors silently
            }
        }
    }
}
