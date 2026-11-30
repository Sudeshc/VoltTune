// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using Microsoft.Win32;
using System.IO;
using System.Text.RegularExpressions;
using VoltTune.Models;

namespace VoltTune.Services;

public static class PowerOptimizationEngine
{
    private const string SubVideo = "7516b95f-f776-4464-8c53-06167f40cc99";
    private const string VideoIdle = "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e";

    private const string SubSleep = "238c9fa8-0aad-41ed-83f4-97be242c8f20";
    private const string StandbyIdle = "29f6c1db-86da-48c5-9fdb-f2b67b1f44da";
    private const string HibernateIdle = "9d7815a6-7ee4-497e-8888-515a05f02364";

    private const string SubNone = "fea3413e-7e05-4911-9a71-700331f1c294";
    private const string StandbyNetwork = "f15576e8-98b7-4186-b944-eafa664402d9";

    private const string SubWireless = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1";
    private const string WirelessMode = "12bbebe6-58d6-4636-95bb-3217ef867c1a";

    private const string SubEnergySaver = "de830923-a562-41af-a086-e3a2c6bad2da";
    private const string EnergySaverThreshold = "e69653ca-cf7f-4f05-aa73-cb833fa90ad4";

    private const string SubProcessor = "54533251-82be-4824-96c1-47b60b740d00";
    private const string PerfBoostMode = "be337238-0d82-4146-a960-4f3749d470c7";
    private static readonly string[] EppGuids =
    [
        "36687f9e-e3a5-4dbf-b1dc-15eb381c6863",
        "36687f9e-e3a5-4dbf-b1dc-15eb381c6864",
        "36687f9e-e3a5-4dbf-b1dc-15eb381c6865"
    ];

    private const string SubIntelGfx = "44f3beca-a7c0-460e-9df2-bb8b99e0cba6";
    private const string IntelGfxPlan = "3619c3f2-afb2-4afc-b0e9-e7fef372de36";

    private const string SubDisk = "0012ee47-9041-4b5d-9b77-535fba8b1442";
    private const string AhciLpm = "0b2d69d7-a2a1-449c-9680-f91c70521c60";

    public static List<string> GetAllPowerSchemeGuids()
    {
        var guids = new List<string>();
        var (_, output, _) = ProcessRunner.Run("powercfg.exe", "/list", 5000);
        foreach (Match m in Regex.Matches(output, @"GUID:\s*([0-9a-fA-F\-]{36})"))
            guids.Add(m.Groups[1].Value);
        if (guids.Count == 0) guids.Add("SCHEME_CURRENT");
        return guids;
    }

    private static (int? Ac, int? Dc) QueryPowerSetting(string subgroup, string setting)
    {
        var (code, output, _) = ProcessRunner.Run("powercfg.exe", $"/qh SCHEME_CURRENT {subgroup} {setting}", 5000);
        if (code != 0) return (null, null);

        int? ac = null, dc = null;
        var acMatch = Regex.Match(output, @"Current AC Power Setting Index:\s*0x([0-9a-fA-F]+)");
        var dcMatch = Regex.Match(output, @"Current DC Power Setting Index:\s*0x([0-9a-fA-F]+)");
        if (acMatch.Success) ac = Convert.ToInt32(acMatch.Groups[1].Value, 16);
        if (dcMatch.Success) dc = Convert.ToInt32(dcMatch.Groups[1].Value, 16);
        return (ac, dc);
    }

    private static void SetAllSchemesDc(string subgroup, string setting, int value)
    {
        foreach (var g in GetAllPowerSchemeGuids())
            ProcessRunner.Run("powercfg.exe", $"/setdcvalueindex {g} {subgroup} {setting} {value}", 5000);
        ProcessRunner.Run("powercfg.exe", "/setactive SCHEME_CURRENT", 5000);
    }

    private static void SetAllSchemesAcDc(string subgroup, string setting, int acVal, int dcVal)
    {
        foreach (var g in GetAllPowerSchemeGuids())
        {
            ProcessRunner.Run("powercfg.exe", $"/setacvalueindex {g} {subgroup} {setting} {acVal}", 5000);
            ProcessRunner.Run("powercfg.exe", $"/setdcvalueindex {g} {subgroup} {setting} {dcVal}", 5000);
        }
        ProcessRunner.Run("powercfg.exe", "/setactive SCHEME_CURRENT", 5000);
    }

    private static int? ReadRegDword(RegistryKey root, string subKey, string name)
    {
        try
        {
            using var k = root.OpenSubKey(subKey, false);
            var v = k?.GetValue(name);
            return v != null ? Convert.ToInt32(v) : null;
        }
        catch { return null; }
    }

    private static void WriteRegDword(RegistryKey root, string subKey, string name, int value)
    {
        using var k = root.CreateSubKey(subKey, true);
        k?.SetValue(name, value, RegistryValueKind.DWord);
    }

    public static List<OptimizationItem> BuildCatalog()
    {
        var items = new List<OptimizationItem>
        {
            new()
            {
                Id = "battery_timeouts",
                Category = "Battery & Standby",
                Name = "Battery Display, Sleep & Hibernate Timeouts",
                Description = "Sets battery timeouts to Display 5m, Sleep 10m, Hibernate 45m across all power plans (prevents overnight/bag drain).",
                Impact = "High",
                TargetState = "5m / 10m / 45m (DC)",
                ReadState = () =>
                {
                    var (_, v) = QueryPowerSetting(SubVideo, VideoIdle);
                    var (_, s) = QueryPowerSetting(SubSleep, StandbyIdle);
                    var (_, h) = QueryPowerSetting(SubSleep, HibernateIdle);
                    string Fmt(int? sec) => sec is null or 0 or >= 0x7fffffff ? "Never" : $"{sec.Value / 60}m";
                    return $"Display {Fmt(v)}, Sleep {Fmt(s)}, Hib {Fmt(h)}";
                },
                CheckOptimized = () =>
                {
                    var (_, v) = QueryPowerSetting(SubVideo, VideoIdle);
                    var (_, s) = QueryPowerSetting(SubSleep, StandbyIdle);
                    var (_, h) = QueryPowerSetting(SubSleep, HibernateIdle);
                    return v is > 0 and <= 300 && s is > 0 and <= 600 && h is > 0 and <= 3600;
                },
                Apply = log =>
                {
                    SetAllSchemesDc(SubVideo, VideoIdle, 300);
                    SetAllSchemesDc(SubSleep, StandbyIdle, 600);
                    SetAllSchemesDc(SubSleep, HibernateIdle, 2700);
                    log("Set DC timeouts to Display 5m, Sleep 10m, Hibernate 45m across all plans.");
                },
                Revert = log =>
                {
                    SetAllSchemesDc(SubVideo, VideoIdle, 600);
                    SetAllSchemesDc(SubSleep, StandbyIdle, 1500);
                    SetAllSchemesDc(SubSleep, HibernateIdle, 0);
                    log("Reverted DC timeouts to defaults (Display 10m, Sleep 25m, Hibernate Never).");
                }
            },
            new()
            {
                Id = "standby_network",
                Category = "Battery & Standby",
                Name = "Disable Network in Modern Standby (On Battery)",
                Description = "Stops Windows from waking Wi-Fi during sleep to download updates/sync, slashing standby battery drain.",
                Impact = "High",
                TargetState = "Disconnected on DC",
                ReadState = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubNone, StandbyNetwork);
                    return dc switch { 0 => "Disabled (Disconnected)", 1 => "Enabled", 2 => "Managed by Windows", _ => "Default" };
                },
                CheckOptimized = () => QueryPowerSetting(SubNone, StandbyNetwork).Dc == 0,
                Apply = log =>
                {
                    SetAllSchemesDc(SubNone, StandbyNetwork, 0);
                    log("Disabled Modern Standby network connectivity on battery.");
                },
                Revert = log =>
                {
                    SetAllSchemesDc(SubNone, StandbyNetwork, 2);
                    log("Reverted Modern Standby network connectivity to Managed by Windows.");
                }
            },
            new()
            {
                Id = "cpu_boost_mode",
                Category = "CPU Performance + Battery",
                Name = "CPU Boost Mode: Efficient on Battery / Aggressive on AC",
                Description = "Prevents wasteful 40–55W turbo spikes on tiny background tasks while unplugged, keeping full boost on AC.",
                Impact = "High",
                TargetState = "AC: Aggressive, DC: Efficient Enabled",
                ReadState = () =>
                {
                    var (ac, dc) = QueryPowerSetting(SubProcessor, PerfBoostMode);
                    string Name(int? v) => v switch { 0 => "Disabled", 1 => "Enabled", 2 => "Aggressive", 3 => "Efficient Enabled", 4 => "Efficient Aggressive", _ => v?.ToString() ?? "N/A" };
                    return $"AC: {Name(ac)} | DC: {Name(dc)}";
                },
                CheckOptimized = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubProcessor, PerfBoostMode);
                    return dc is 0 or 3;
                },
                Apply = log =>
                {
                    SetAllSchemesAcDc(SubProcessor, PerfBoostMode, 2, 3);
                    log("Set CPU Boost Mode to AC=Aggressive (2), DC=Efficient Enabled (3).");
                },
                Revert = log =>
                {
                    SetAllSchemesAcDc(SubProcessor, PerfBoostMode, 2, 2);
                    log("Reverted CPU Boost Mode to AC/DC=Aggressive (2).");
                }
            },
            new()
            {
                Id = "cpu_epp",
                Category = "CPU Performance + Battery",
                Name = "CPU Energy Performance Preference (EPP 25% AC / 70% DC)",
                Description = "Balances snappy P/E-core responsiveness on AC (25%) with strong battery efficiency on DC (70%).",
                Impact = "High",
                TargetState = "AC: 25%, DC: 70%",
                ReadState = () =>
                {
                    var (ac, dc) = QueryPowerSetting(SubProcessor, EppGuids[0]);
                    return ac.HasValue || dc.HasValue ? $"AC: {ac}% | DC: {dc}%" : "Not exposed on CPU";
                },
                CheckOptimized = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubProcessor, EppGuids[0]);
                    return !dc.HasValue || dc.Value >= 65;
                },
                Apply = log =>
                {
                    foreach (var guid in EppGuids)
                        SetAllSchemesAcDc(SubProcessor, guid, 25, 70);
                    log("Tuned CPU EPP across all core tiers to AC=25%, DC=70%.");
                },
                Revert = log =>
                {
                    foreach (var guid in EppGuids)
                        SetAllSchemesAcDc(SubProcessor, guid, 25, 50);
                    log("Reverted CPU EPP to AC=25%, DC=50%.");
                }
            },
            new()
            {
                Id = "intel_igpu_power",
                Category = "GPU & Hardware",
                Name = "Intel Integrated GPU Power Plan",
                Description = "Sets Intel iGPU to Maximum Battery Life on DC and Maximum Performance on AC (auto-skipped if non-Intel).",
                Impact = "Medium",
                TargetState = "AC: Max Perf, DC: Max Battery",
                ReadState = () =>
                {
                    var (ac, dc) = QueryPowerSetting(SubIntelGfx, IntelGfxPlan);
                    if (!dc.HasValue) return "N/A (Non-Intel GPU)";
                    string Name(int? v) => v switch { 0 => "Max Battery", 1 => "Balanced", 2 => "Max Perf", _ => "?" };
                    return $"AC: {Name(ac)} | DC: {Name(dc)}";
                },
                CheckOptimized = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubIntelGfx, IntelGfxPlan);
                    return !dc.HasValue || dc.Value == 0;
                },
                Apply = log =>
                {
                    if (QueryPowerSetting(SubIntelGfx, IntelGfxPlan).Dc.HasValue)
                    {
                        SetAllSchemesAcDc(SubIntelGfx, IntelGfxPlan, 2, 0);
                        log("Set Intel Graphics Power Plan to AC=Max Perf, DC=Max Battery Life.");
                    }
                    else log("Skipped Intel Graphics Power Plan (not present on this hardware).");
                },
                Revert = log =>
                {
                    if (QueryPowerSetting(SubIntelGfx, IntelGfxPlan).Dc.HasValue)
                    {
                        SetAllSchemesAcDc(SubIntelGfx, IntelGfxPlan, 1, 1);
                        log("Reverted Intel Graphics Power Plan to Balanced.");
                    }
                }
            },
            new()
            {
                Id = "wireless_power",
                Category = "GPU & Hardware",
                Name = "Wi-Fi Adapter Maximum Power Saving (On Battery)",
                Description = "Switches Wireless Adapter power saving on battery to Maximum while preserving Max Performance on AC.",
                Impact = "Medium",
                TargetState = "AC: Max Perf, DC: Max Saving",
                ReadState = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubWireless, WirelessMode);
                    return dc switch { 0 => "Max Performance", 1 => "Low Saving", 2 => "Medium Saving", 3 => "Max Power Saving", _ => "N/A" };
                },
                CheckOptimized = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubWireless, WirelessMode);
                    return !dc.HasValue || dc.Value == 3;
                },
                Apply = log =>
                {
                    SetAllSchemesAcDc(SubWireless, WirelessMode, 0, 3);
                    log("Set Wireless Adapter Power Saving to AC=Max Perf, DC=Max Power Saving.");
                },
                Revert = log =>
                {
                    SetAllSchemesAcDc(SubWireless, WirelessMode, 0, 2);
                    log("Reverted Wireless Adapter Power Saving to Medium on DC.");
                }
            },
            new()
            {
                Id = "energy_saver_40",
                Category = "Battery & Standby",
                Name = "Windows Energy Saver Auto-Enable at 40%",
                Description = "Automatically activates Windows Energy Saver throttling below 40% battery.",
                Impact = "Medium",
                TargetState = "40% threshold",
                ReadState = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubEnergySaver, EnergySaverThreshold);
                    return dc.HasValue ? $"{dc}%" : "Default";
                },
                CheckOptimized = () => (QueryPowerSetting(SubEnergySaver, EnergySaverThreshold).Dc ?? 0) >= 35,
                Apply = log =>
                {
                    SetAllSchemesDc(SubEnergySaver, EnergySaverThreshold, 40);
                    log("Set Energy Saver auto-threshold on battery to 40%.");
                },
                Revert = log =>
                {
                    SetAllSchemesDc(SubEnergySaver, EnergySaverThreshold, 20);
                    log("Reverted Energy Saver threshold to 20%.");
                }
            },
            new()
            {
                Id = "ahci_hipm_dipm",
                Category = "GPU & Hardware",
                Name = "Storage Link Power Management (HIPM+DIPM)",
                Description = "Enables Host + Device Initiated Link Power Management on battery for lower storage idle watts.",
                Impact = "Low",
                TargetState = "HIPM+DIPM (DC)",
                ReadState = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubDisk, AhciLpm);
                    return dc switch { 0 => "Active", 1 => "HIPM", 2 => "HIPM+DIPM", 3 => "DIPM", 4 => "Lowest", _ => "N/A" };
                },
                CheckOptimized = () =>
                {
                    var (_, dc) = QueryPowerSetting(SubDisk, AhciLpm);
                    return !dc.HasValue || dc.Value >= 2;
                },
                Apply = log =>
                {
                    SetAllSchemesDc(SubDisk, AhciLpm, 2);
                    log("Set AHCI Link Power Management on DC to HIPM+DIPM.");
                },
                Revert = log =>
                {
                    SetAllSchemesDc(SubDisk, AhciLpm, 1);
                    log("Reverted AHCI Link Power Management on DC to HIPM.");
                }
            },
            new()
            {
                Id = "game_dvr_off",
                Category = "Windows Performance",
                Name = "Disable Game DVR Background Recording",
                Description = "Removes background DirectX GPU capture hooks — improves gaming FPS and prevents GPU wakeups.",
                Impact = "High",
                TargetState = "Disabled",
                ReadState = () =>
                {
                    var v1 = ReadRegDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled");
                    var v2 = ReadRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled");
                    return (v1 == 0 && (v2 == 0 || v2 == null)) ? "Disabled" : "Enabled";
                },
                CheckOptimized = () =>
                    ReadRegDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled") == 0,
                Apply = log =>
                {
                    WriteRegDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0);
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);
                    log("Disabled Game DVR background recording.");
                },
                Revert = log =>
                {
                    WriteRegDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 1);
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1);
                    log("Re-enabled Game DVR.");
                }
            },
            new()
            {
                Id = "uwp_background_off",
                Category = "Windows Performance",
                Name = "Disable Idle UWP Store Background Apps",
                Description = "Prevents Microsoft Store apps from waking up silently in the background and burning battery.",
                Impact = "Medium",
                TargetState = "Disabled",
                ReadState = () => ReadRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled") == 1 ? "Disabled" : "Allowed",
                CheckOptimized = () => ReadRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled") == 1,
                Apply = log =>
                {
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1);
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0);
                    log("Disabled background execution for UWP Store apps.");
                },
                Revert = log =>
                {
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 0);
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 1);
                    log("Re-enabled background execution for UWP Store apps.");
                }
            },
            new()
            {
                Id = "search_ads_off",
                Category = "Windows Performance",
                Name = "Disable Start Bing Web Search, Tips & Suggestions",
                Description = "Makes Start Menu search instant (local only) and stops Windows tip/ad push notifications.",
                Impact = "Medium",
                TargetState = "Disabled",
                ReadState = () =>
                {
                    var bing = ReadRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled");
                    var web = ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch");
                    return (bing == 0 && web == 1) ? "Disabled" : "Enabled";
                },
                CheckOptimized = () =>
                    ReadRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled") == 0 &&
                    ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch") == 1,
                Apply = log =>
                {
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0);
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "CortanaConsent", 0);
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "ConnectedSearchUseWeb", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableSoftLanding", 1);
                    foreach (var n in new[] { "SoftLandingEnabled", "SystemPaneSuggestionsEnabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled", "SubscribedContent-310093Enabled" })
                        WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", n, 0);
                    log("Disabled Start Bing web search, ads, and Windows tips/suggestions.");
                },
                Revert = log =>
                {
                    WriteRegDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableSoftLanding", 0);
                    log("Reverted Start web search and suggestions.");
                }
            },
            new()
            {
                Id = "telemetry_policies",
                Category = "Privacy & Telemetry",
                Name = "Windows Telemetry, CEIP, WER & Delivery Optimization P2P Off",
                Description = "Sets official Windows Group Policies to minimum telemetry, disables CEIP/Activity Feed/Advertising ID/WER/P2P update uploads.",
                Impact = "High",
                TargetState = "Locked to Minimum",
                ReadState = () =>
                {
                    var t = ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry");
                    var d = ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode");
                    var a = ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed");
                    return (t == 0 && d == 0 && a == 0) ? "Minimum / Locked" : "Default Telemetry";
                },
                CheckOptimized = () =>
                    ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry") == 0 &&
                    ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode") == 0 &&
                    ReadRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed") == 0,
                Apply = log =>
                {
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableInventory", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\SQMClient\Windows", "CEIPEnable", 0);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "Disabled", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0);
                    log("Applied all Windows Telemetry, Privacy, and Delivery Optimization P2P policies.");
                },
                Revert = log =>
                {
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 1);
                    WriteRegDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 1);
                    log("Reverted Windows Telemetry & Delivery Optimization policies to defaults.");
                }
            }
        };

        RefreshStates(items);
        return items;
    }

    public static void RefreshStates(IEnumerable<OptimizationItem> items)
    {
        foreach (var item in items)
        {
            item.CurrentState = item.ReadState?.Invoke() ?? "Unknown";
            item.IsOptimized = item.CheckOptimized?.Invoke() ?? false;
            item.IsSelected = !item.IsOptimized;
        }
    }

    public static string GenerateBatteryReport()
    {
        var path = Path.Combine(Path.GetTempPath(), "VoltTune-battery-report.html");
        ProcessRunner.Run("powercfg.exe", $"/batteryreport /output \"{path}\"", 15000);
        return path;
    }

    public static string GenerateSleepStudy()
    {
        var path = Path.Combine(Path.GetTempPath(), "VoltTune-sleepstudy.html");
        ProcessRunner.Run("powercfg.exe", $"/sleepstudy /output \"{path}\" /duration 7", 25000);
        return path;
    }

    public static (bool Ok, string Message) CreateRestorePoint()
    {
        var (code, _, err) = ProcessRunner.RunPowerShell(
            "Enable-ComputerRestore -Drive \"$env:SystemDrive\\\" -ErrorAction SilentlyContinue; Checkpoint-Computer -Description 'VoltTune Pre-Optimization Snapshot' -RestorePointType 'MODIFY_SETTINGS'",
            45000);
        return code == 0
            ? (true, "System Restore Point created successfully.")
            : (false, string.IsNullOrWhiteSpace(err) ? "Restore point skipped (Windows limits 1 per 24h)." : err);
    }
}
