// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using System.Management;
using System.Text.RegularExpressions;
using VoltTune.Models;

namespace VoltTune.Services;

public static class HardwareMonitorService
{
    public static SystemTelemetry ReadTelemetry(bool includeStaticInfo = true, SystemTelemetry? previous = null)
    {
        var info = previous ?? new SystemTelemetry();

        if (includeStaticInfo)
        {
            try
            {
                using var cs = new ManagementObjectSearcher("SELECT Manufacturer, Model, TotalPhysicalMemory FROM Win32_ComputerSystem");
                foreach (ManagementObject obj in cs.Get())
                {
                    info.DeviceModel = $"{obj["Manufacturer"]} {obj["Model"]}".Trim();
                    if (ulong.TryParse(obj["TotalPhysicalMemory"]?.ToString(), out var mem))
                        info.RamInfo = $"{Math.Round(mem / (1024.0 * 1024 * 1024), 1)} GB";
                }
            }
            catch { }

            try
            {
                using var os = new ManagementObjectSearcher("SELECT Caption, BuildNumber FROM Win32_OperatingSystem");
                foreach (ManagementObject obj in os.Get())
                    info.OsVersion = $"{obj["Caption"]} (Build {obj["BuildNumber"]})";
            }
            catch { }

            try
            {
                using var cpu = new ManagementObjectSearcher("SELECT Name, NumberOfCores FROM Win32_Processor");
                foreach (ManagementObject obj in cpu.Get())
                    info.CpuName = $"{obj["Name"]?.ToString()?.Trim()} ({obj["NumberOfCores"]} cores)";
            }
            catch { }
        }

        // Video controllers & current refresh rate
        try
        {
            var gpus = new List<string>();
            using var vc = new ManagementObjectSearcher("SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController");
            foreach (ManagementObject obj in vc.Get())
            {
                var name = obj["Name"]?.ToString() ?? "";
                if (!string.IsNullOrWhiteSpace(name)) gpus.Add(name);

                if (int.TryParse(obj["CurrentRefreshRate"]?.ToString(), out var hz) && hz > 0)
                {
                    info.RefreshRateHz = hz;
                    info.DisplaySummary = $"{obj["CurrentHorizontalResolution"]}x{obj["CurrentVerticalResolution"]} @ {hz}Hz";
                }
            }
            info.GpuSummary = string.Join(" + ", gpus);
        }
        catch { }

        // Active power scheme
        var (_, schemeOut, _) = ProcessRunner.Run("powercfg.exe", "/getactivescheme", 5000);
        var match = Regex.Match(schemeOut, @"\((.+?)\)");
        if (match.Success) info.ActivePowerScheme = match.Groups[1].Value;

        // Battery telemetry
        ReadBatteryInfo(info);

        // NVIDIA GPU live state (if installed)
        if (info.GpuSummary.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
        {
            var (code, nvOut, nvErr) = ProcessRunner.Run(
                "nvidia-smi.exe",
                "--query-gpu=pstate,power.draw,temperature.gpu,utilization.gpu --format=csv,noheader",
                4000);
            if (code == 0 && !string.IsNullOrWhiteSpace(nvOut))
            {
                info.NvidiaAwake = true;
                info.NvidiaGpuState = $"Awake ({nvOut.Split('\n')[0].Trim()})";
            }
            else if (nvErr.Contains("Not Found", StringComparison.OrdinalIgnoreCase) || nvOut.Contains("Not Found", StringComparison.OrdinalIgnoreCase))
            {
                info.NvidiaAwake = false;
                info.NvidiaGpuState = "Powered Off (0 W - Eco/Optimized)";
            }
            else
            {
                info.NvidiaAwake = false;
                info.NvidiaGpuState = "Sleeping / Inactive";
            }
        }
        else
        {
            info.NvidiaAwake = false;
            info.NvidiaGpuState = "No NVIDIA dGPU detected";
        }

        return info;
    }

    private static void ReadBatteryInfo(SystemTelemetry info)
    {
        try
        {
            using var bat = new ManagementObjectSearcher("SELECT EstimatedChargeRemaining FROM Win32_Battery");
            var bats = bat.Get();
            if (bats.Count == 0)
            {
                info.HasBattery = false;
                return;
            }
            info.HasBattery = true;
            foreach (ManagementObject obj in bats)
            {
                if (int.TryParse(obj["EstimatedChargeRemaining"]?.ToString(), out var pct))
                    info.BatteryPercent = pct;
            }
        }
        catch
        {
            info.HasBattery = false;
            return;
        }

        try
        {
            using var status = new ManagementObjectSearcher(@"root\wmi", "SELECT PowerOnline, DischargeRate, ChargeRate, RemainingCapacity FROM BatteryStatus");
            foreach (ManagementObject obj in status.Get())
            {
                info.IsOnAc = obj["PowerOnline"] is true;
                if (uint.TryParse(obj["DischargeRate"]?.ToString(), out var dr) && dr < 500000)
                {
                    if (!info.IsOnAc) info.LiveWatts = Math.Round(dr / 1000.0, 2);
                }
                if (uint.TryParse(obj["ChargeRate"]?.ToString(), out var cr) && cr < 500000)
                {
                    if (info.IsOnAc) info.LiveWatts = Math.Round(cr / 1000.0, 2);
                }
                if (uint.TryParse(obj["RemainingCapacity"]?.ToString(), out var rem))
                    info.RemainingCapacityWh = Math.Round(rem / 1000.0, 2);
            }
        }
        catch { }

        try
        {
            using var stat = new ManagementObjectSearcher(@"root\wmi", "SELECT DesignedCapacity FROM BatteryStaticData");
            foreach (ManagementObject obj in stat.Get())
                if (uint.TryParse(obj["DesignedCapacity"]?.ToString(), out var dc) && dc > 0)
                    info.DesignCapacityWh = Math.Round(dc / 1000.0, 2);
        }
        catch { }

        try
        {
            using var full = new ManagementObjectSearcher(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity");
            foreach (ManagementObject obj in full.Get())
                if (uint.TryParse(obj["FullChargedCapacity"]?.ToString(), out var fc) && fc > 0)
                    info.FullChargeCapacityWh = Math.Round(fc / 1000.0, 2);
        }
        catch { }
    }
}
