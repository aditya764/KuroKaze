using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace AsusFanControl
{
    public class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                Console.WriteLine("Usage: AsusFanControl <args>");
                Console.WriteLine("\t--get-fan-speeds");
                Console.WriteLine("\t--set-fan-speeds=0-100 (percent value, 0 for turning off test mode)");
                Console.WriteLine("\t--get-fan-count");
                Console.WriteLine("\t--get-fan-speed=fanId (comma separated)");
                Console.WriteLine("\t--set-fan-speed=fanId:0-100 (comma separated, percent value, 0 for turning off test mode)");
                Console.WriteLine("\t--get-cpu-temp");
                Console.WriteLine("\t--diag");
                Console.WriteLine("\t--service (internal LocalSystem helper service)");
                return 1;
            }

            if (args.Length >= 1 && args[0] == "--service")
            {
                return KuroKazeService.RunService();
            }

            if (args.Length >= 1 && args[0] == "--diag")
            {
                return RunDiag();
            }

            using (AsusControl control = new AsusControl())
            {
                if (!control.IsAvailable)
                {
                    Console.Error.WriteLine("Error: " + (control.InitError ?? "Unable to initialize AsusWinIO64.dll."));
                    return 2;
                }

                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i];

                    if (arg.StartsWith("--get-fan-speeds"))
                    {
                        List<int> speeds = control.GetFanSpeeds();
                        Console.WriteLine("Current fan speeds: " + string.Join(" ", speeds) + " RPM");
                    }
                    else if (arg.StartsWith("--set-fan-speeds="))
                    {
                        string valStr = arg.Split('=')[1];
                        int percent = int.Parse(valStr);
                        control.SetFanSpeeds(percent);
                        if (percent == 0)
                        {
                            Console.WriteLine("Test mode turned off");
                        }
                        else
                        {
                            Console.WriteLine("New fan speeds: {0}%", percent);
                        }
                    }
                    else if (arg.StartsWith("--get-fan-speed="))
                    {
                        string[] ids = arg.Split('=')[1].Split(',');
                        for (int j = 0; j < ids.Length; j++)
                        {
                            int fanId = int.Parse(ids[j]);
                            int rpm = control.GetFanSpeed((byte)fanId);
                            Console.WriteLine("Current fan speed for fan {0}: {1} RPM", fanId, rpm);
                        }
                    }
                    else if (arg.StartsWith("--get-fan-count"))
                    {
                        int count = control.HealthyTable_FanCounts();
                        Console.WriteLine("Fan count: {0}", count);
                    }
                    else if (arg.StartsWith("--set-fan-speed="))
                    {
                        string[] pairs = arg.Split('=')[1].Split(',');
                        for (int j = 0; j < pairs.Length; j++)
                        {
                            string[] parts = pairs[j].Split(':');
                            int fanId = int.Parse(parts[0]);
                            int percent = int.Parse(parts[1]);
                            control.SetFanSpeed(percent, (byte)fanId);
                            if (percent == 0)
                            {
                                Console.WriteLine("Test mode turned off for fan {0}", fanId);
                            }
                            else
                            {
                                Console.WriteLine("New fan speed for fan {0}: {1}%", fanId, percent);
                            }
                        }
                    }
                    else if (arg.StartsWith("--get-cpu-temp"))
                    {
                        ulong temp = control.Thermal_Read_Cpu_Temperature();
                        Console.WriteLine("Current CPU temp: {0}", temp);
                    }
                }
            }

            return 0;
        }

        private static int RunDiag()
        {
            WindowsIdentity id = WindowsIdentity.GetCurrent();
            WindowsPrincipal pr = new WindowsPrincipal(id);
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            Console.WriteLine("User        : " + id.Name);
            Console.WriteLine("IsSystem    : " + id.IsSystem);
            Console.WriteLine("IsAdmin     : " + pr.IsInRole(WindowsBuiltInRole.Administrator));
            Console.WriteLine("SessionId   : " + Process.GetCurrentProcess().SessionId);
            Console.WriteLine("BaseDir     : " + baseDir);
            string winIoPath = AsusSystemAnalysis.AsusWinIO64.FindAvailableDllPath();
            string winIoInfo = string.IsNullOrEmpty(winIoPath)
                ? "MISSING"
                : (winIoPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) ? "Local" : ("DriverStore (" + winIoPath + ")"));
            Console.WriteLine("WinIO DLL   : " + winIoInfo);
            Console.WriteLine("PsExec.exe  : " + (File.Exists(Path.Combine(baseDir, "PsExec.exe")) ? "Found" : "MISSING"));
            using (AsusControl control = new AsusControl())
            {
                Console.WriteLine("Backend     : " + control.BackendName + (control.IsServiceBacked ? " (KuroKazeSvc)" : ""));
                Console.WriteLine("Live Access : " + control.IsAvailable);
                Console.WriteLine("Info        : " + (control.InitError ?? "OK"));
                if (control.IsAvailable)
                {
                    Console.WriteLine("Fan Count   : " + control.HealthyTable_FanCounts());
                    Console.WriteLine("CPU Temp    : " + control.Thermal_Read_Cpu_Temperature() + " C");
                    int? gpu = control.ReadGpuTemperatureSafe();
                    Console.WriteLine("GPU Temp    : " + (gpu.HasValue ? gpu.Value + " C" : "Idle / N/A"));
                    Console.WriteLine("Fan RPMs    : " + string.Join(" ", control.GetFanSpeeds()));
                    if (control.SupportsPerfModes)
                        Console.WriteLine("Perf Mode   : " + control.GetPerfMode());
                }
                return control.IsAvailable ? 0 : 2;
            }
        }
    }
}
