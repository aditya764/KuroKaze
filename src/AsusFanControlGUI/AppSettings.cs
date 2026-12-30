using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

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

        public static AppSettings Load()
        {
            try
            {
                string path = SettingsPath;
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppSettings loaded = ser.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        if (loaded.CurvePoints == null || loaded.CurvePoints.Count < 2)
                            loaded.CurvePoints = GetPresetCurve("Balanced");
                        if (loaded.PerFanSpeeds == null || loaded.PerFanSpeeds.Count == 0)
                            loaded.PerFanSpeeds = new List<int> { loaded.FanSpeed, loaded.FanSpeed };
                        if (loaded.RefreshIntervalMs < 500)
                            loaded.RefreshIntervalMs = 2000;
                        if (loaded.Mode != "Auto" && loaded.Mode != "Manual" && loaded.Mode != "Curve")
                            loaded.Mode = "Auto";
                        return loaded;
                    }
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
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(this);
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // Ignore read-only folder errors silently
            }
        }
    }
}
