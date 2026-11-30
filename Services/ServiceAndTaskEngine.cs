// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using System.Management;
using System.ServiceProcess;
using VoltTune.Models;

namespace VoltTune.Services;

public static class ServiceAndTaskEngine
{
    private record ServiceRule(string Name, string Category, string RecommendedStart, string Reason);

    private static readonly ServiceRule[] Rules =
    [
        // Windows Telemetry & Diagnostics
        new("DiagTrack", "Windows Telemetry", "Disabled", "Connected User Experiences & Telemetry uploader"),
        new("dmwappushservice", "Windows Telemetry", "Disabled", "WAP Push diagnostic message routing"),
        new("WerSvc", "Windows Telemetry", "Disabled", "Windows Error Reporting uploader"),
        new("DPS", "Windows Diagnostics", "Disabled", "Background Diagnostic Policy Service"),
        new("WdiSystemHost", "Windows Diagnostics", "Disabled", "Diagnostic System Host"),
        new("WdiServiceHost", "Windows Diagnostics", "Disabled", "Diagnostic Service Host"),
        new("PcaSvc", "Windows Diagnostics", "Manual", "Program Compatibility Assistant background logger"),
        new("TrkWks", "Windows Unneeded", "Disabled", "Distributed Link Tracking (only for AD corporate networks)"),
        new("MapsBroker", "Windows Unneeded", "Disabled", "Offline Maps background downloader"),
        new("RetailDemo", "Windows Unneeded", "Disabled", "Retail store demo mode service"),
        new("lfsvc", "Windows Privacy", "Disabled", "Geolocation background tracking service"),
        new("RemoteRegistry", "Windows Security", "Disabled", "Remote registry editing (security & background overhead)"),
        new("Fax", "Windows Unneeded", "Disabled", "Legacy Windows Fax service"),
        new("PhoneSvc", "Phone / Cross-Device", "Disabled", "Windows Phone Link / telephony background service"),

        // Heavy On-Demand Services (Better as Manual so they don't run idle at boot)
        new("SysMain", "Heavy On-Demand", "Manual", "Superfetch preloader — unnecessary disk/RAM churn on NVMe SSDs"),
        new("WSLService", "Heavy On-Demand", "Manual", "WSL2 service — still starts automatically when you run WSL/Docker"),
        new("vmms", "Heavy On-Demand", "Manual", "Hyper-V VM Management — start on demand instead of at boot"),
        new("SQLWriter", "Heavy On-Demand", "Manual", "SQL Server VSS Writer — only needed during SQL backups"),
        new("sshd", "Heavy On-Demand", "Manual", "OpenSSH Server listening on port 22 (not needed for outbound ssh/git)"),

        // Third-Party Updaters
        new("FoxitReaderUpdateService", "3rd-Party Updater", "Disabled", "Always-running Foxit PDF background updater"),
        new("AdobeARMservice", "3rd-Party Updater", "Manual", "Adobe Acrobat always-running updater"),
        new("gupdate", "3rd-Party Updater", "Manual", "Google background update service"),
        new("edgeupdate", "3rd-Party Updater", "Manual", "Microsoft Edge background updater"),

        // ASUS OEM Bloat & Telemetry
        new("LightingService", "OEM Bloat (ASUS)", "Disabled", "ASUS Aura Sync RGB service — high CPU drain on battery"),
        new("GlideXService", "OEM Bloat (ASUS)", "Disabled", "ASUS GlideX phone screen-mirroring bloat"),
        new("GlideXServiceExt", "OEM Bloat (ASUS)", "Disabled", "ASUS GlideX extension service"),
        new("GlideXNearService", "OEM Bloat (ASUS)", "Disabled", "ASUS GlideX nearby discovery"),
        new("GlideXRemoteService", "OEM Bloat (ASUS)", "Disabled", "ASUS GlideX remote service"),
        new("ASUSSystemAnalysis", "OEM Bloat (ASUS)", "Disabled", "ASUS background telemetry/system analysis"),
        new("ASUSSystemDiagnosis", "OEM Bloat (ASUS)", "Disabled", "ASUS background hardware diagnosis polling"),
        new("ASUSSwitch", "OEM Bloat (ASUS)", "Disabled", "ASUS old-PC data migration utility"),
        new("ASUSSoftwareManager", "OEM Bloat (ASUS)", "Disabled", "ASUS background software manager"),

        // HP / Dell / Lenovo / MSI / McAfee OEM Bloat (for other Windows PCs!)
        new("HpTouchpointAnalyticsService", "OEM Bloat (HP)", "Disabled", "HP Touchpoint Analytics telemetry"),
        new("HPAppHelperCap", "OEM Bloat (HP)", "Disabled", "HP App Helper telemetry"),
        new("HPDiagsCap", "OEM Bloat (HP)", "Disabled", "HP Diagnostics telemetry"),
        new("HPNetworkCap", "OEM Bloat (HP)", "Disabled", "HP Network telemetry"),
        new("HPSysInfoCap", "OEM Bloat (HP)", "Disabled", "HP System Info telemetry"),
        new("DellClientManagementService", "OEM Bloat (Dell)", "Manual", "Dell background management agent"),
        new("SupportAssistAgent", "OEM Bloat (Dell)", "Disabled", "Dell SupportAssist telemetry & background scans"),
        new("DellDataVault", "OEM Bloat (Dell)", "Disabled", "Dell Data Vault telemetry collector"),
        new("LenovoVantageService", "OEM Bloat (Lenovo)", "Manual", "Lenovo Vantage background service"),
        new("ImControllerService", "OEM Bloat (Lenovo)", "Manual", "Lenovo System Interface Foundation background service"),
        new("MSI_Central_Service", "OEM Bloat (MSI)", "Manual", "MSI Center background service"),
        new("McAPExe", "OEM Bloat (AV Trial)", "Disabled", "McAfee preinstalled trial background service")
    ];

    private static readonly (string Path, string Name, string Category)[] TelemetryTasks =
    [
        (@"\Microsoft\Windows\Application Experience\", "Microsoft Compatibility Appraiser", "Windows Telemetry"),
        (@"\Microsoft\Windows\Application Experience\", "Microsoft Compatibility Appraiser Exp", "Windows Telemetry"),
        (@"\Microsoft\Windows\Application Experience\", "MareBackup", "Windows Telemetry"),
        (@"\Microsoft\Windows\Application Experience\", "PcaPatchDbTask", "Windows Telemetry"),
        (@"\Microsoft\Windows\Application Experience\", "StartupAppTask", "Windows Telemetry"),
        (@"\Microsoft\Windows\Customer Experience Improvement Program\", "Consolidator", "Windows CEIP"),
        (@"\Microsoft\Windows\Customer Experience Improvement Program\", "UsbCeip", "Windows CEIP"),
        (@"\Microsoft\Windows\Customer Experience Improvement Program\", "KernelCeipTask", "Windows CEIP"),
        (@"\Microsoft\Windows\Feedback\Siuf\", "DmClient", "Windows Feedback"),
        (@"\Microsoft\Windows\Feedback\Siuf\", "DmClientOnScenarioDownload", "Windows Feedback"),
        (@"\Microsoft\Windows\Autochk\", "Proxy", "Windows Telemetry"),
        (@"\Microsoft\Windows\DiskDiagnostic\", "Microsoft-Windows-DiskDiagnosticDataCollector", "Windows Diagnostics"),
        (@"\Microsoft\Windows\Maps\", "MapsToastTask", "Windows Maps"),
        (@"\Microsoft\Windows\Maps\", "MapsUpdateTask", "Windows Maps"),
        (@"\Microsoft\Windows\Windows Error Reporting\", "QueueReporting", "Windows Error Reporting"),
        (@"\Microsoft\Windows\Diagnosis\", "RecommendedTroubleshootingScanner", "Windows Diagnostics"),
        (@"\Microsoft\Windows\Diagnosis\", "Scheduled", "Windows Diagnostics"),
        (@"\Microsoft\Windows\Diagnosis\", "UnexpectedCodepath", "Windows Diagnostics"),
        (@"\Microsoft\Windows\PI\", "Sqm-Tasks", "Windows Telemetry"),
        (@"\Microsoft\Windows\Power Efficiency Diagnostics\", "AnalyzeSystem", "Windows Diagnostics"),
        (@"\Microsoft\Windows\Shell\", "FamilySafetyMonitor", "Windows Family Safety"),
        (@"\Microsoft\Windows\Shell\", "FamilySafetyRefreshTask", "Windows Family Safety"),
        (@"\Microsoft\Windows\Device Information\", "Device", "Windows Telemetry"),
        (@"\Microsoft\Windows\Device Information\", "Device User", "Windows Telemetry"),
        (@"\Microsoft\Windows\Flighting\FeatureConfig\", "UsageDataFlushing", "Windows Telemetry"),
        (@"\Microsoft\Windows\Flighting\FeatureConfig\", "UsageDataReceiver", "Windows Telemetry"),
        (@"\Microsoft\Windows\Flighting\FeatureConfig\", "UsageDataReporting", "Windows Telemetry"),
        (@"\Microsoft\Windows\Flighting\FeatureConfig\", "GovernedFeatureUsageProcessing", "Windows Telemetry"),
        (@"\Microsoft\Windows\PushToInstall\", "LoginCheck", "Store Push Install"),
        (@"\Microsoft\Office\", "Office Performance Monitor", "Office Telemetry"),
        (@"\Microsoft\Office\", "Office Background Push Maintenance", "Office Telemetry"),
        (@"\ASUS\", "ASUSUpdateTaskMachineCore", "ASUS Updater"),
        (@"\ASUS\", "ASUSUpdateTaskMachineUA", "ASUS Updater"),
        (@"\", "ASUS Update Checker 2.0", "ASUS Updater"),
        (@"\", "AsusSystemDiagnosis_DriverQuality", "ASUS Telemetry")
    ];

    public static List<ServiceAuditItem> ScanServices()
    {
        var installed = new Dictionary<string, (string DisplayName, string State, string StartMode)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, DisplayName, State, StartMode FROM Win32_Service");
            foreach (ManagementObject obj in searcher.Get())
            {
                var name = obj["Name"]?.ToString();
                if (string.IsNullOrEmpty(name)) continue;
                installed[name] = (
                    obj["DisplayName"]?.ToString() ?? name,
                    obj["State"]?.ToString() ?? "Unknown",
                    obj["StartMode"]?.ToString() ?? "Unknown"
                );
            }
        }
        catch { }

        var results = new List<ServiceAuditItem>();
        foreach (var rule in Rules)
        {
            if (!installed.TryGetValue(rule.Name, out var info)) continue;
            var item = new ServiceAuditItem
            {
                ServiceName = rule.Name,
                DisplayName = info.DisplayName,
                Category = rule.Category,
                RecommendedStartType = rule.RecommendedStart,
                OriginalStartType = info.StartMode,
                Status = info.State,
                StartType = info.StartMode,
                Reason = rule.Reason
            };
            item.IsSelected = !item.IsOptimized;
            results.Add(item);
        }
        return results;
    }

    public static void ApplyServiceChange(ServiceAuditItem item, bool restore, Action<string> log)
    {
        var targetStart = restore ? "demand" : (item.RecommendedStartType.Equals("Disabled", StringComparison.OrdinalIgnoreCase) ? "disabled" : "demand");
        if (!restore && item.RecommendedStartType.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var sc = new ServiceController(item.ServiceName);
                if (sc.Status == ServiceControllerStatus.Running && sc.CanStop)
                {
                    sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(8));
                }
            }
            catch { }
        }

        var (code, _, err) = ProcessRunner.Run("sc.exe", $"config \"{item.ServiceName}\" start= {targetStart}", 8000);
        if (code == 0)
        {
            item.StartType = targetStart == "disabled" ? "Disabled" : "Manual";
            try
            {
                using var sc = new ServiceController(item.ServiceName);
                item.Status = sc.Status.ToString();
            }
            catch { }
            item.IsSelected = !item.IsOptimized;
            log($"Service '{item.ServiceName}' set to {item.StartType} ({item.Status}).");
        }
        else
        {
            log($"Failed updating '{item.ServiceName}': {err}");
        }
    }

    public static List<ScheduledTaskAuditItem> ScanTelemetryTasks()
    {
        var ps = @"
$tasks = Get-ScheduledTask -ErrorAction SilentlyContinue
$tasks | ForEach-Object { ""$($_.TaskPath)|$($_.TaskName)|$($_.State)"" }
";
        var (_, output, _) = ProcessRunner.RunPowerShell(ps, 20000);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var extraDynamic = new List<ScheduledTaskAuditItem>();

        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Trim().Split('|');
            if (parts.Length < 3) continue;
            var key = $"{parts[0]}{parts[1]}";
            map[key] = parts[2];

            // Dynamic patterns (GUID-suffixed telemetry/ad tasks)
            if (parts[0].StartsWith(@"\SoftLanding\", StringComparison.OrdinalIgnoreCase) ||
                parts[1].StartsWith("OneDrive Reporting Task", StringComparison.OrdinalIgnoreCase) ||
                parts[1].StartsWith("NvDriverUpdateCheckDaily_", StringComparison.OrdinalIgnoreCase) ||
                parts[1].StartsWith("AsusSystemAnalysis_", StringComparison.OrdinalIgnoreCase))
            {
                extraDynamic.Add(new ScheduledTaskAuditItem
                {
                    TaskPath = parts[0],
                    TaskName = parts[1],
                    Category = parts[0].Contains("SoftLanding") ? "Windows Ads/Tips" : "App Telemetry",
                    State = parts[2],
                    IsSelected = !parts[2].Equals("Disabled", StringComparison.OrdinalIgnoreCase)
                });
            }
        }

        var results = new List<ScheduledTaskAuditItem>();
        foreach (var t in TelemetryTasks)
        {
            var key = $"{t.Path}{t.Name}";
            if (!map.TryGetValue(key, out var state)) continue;
            results.Add(new ScheduledTaskAuditItem
            {
                TaskPath = t.Path,
                TaskName = t.Name,
                Category = t.Category,
                State = state,
                IsSelected = !state.Equals("Disabled", StringComparison.OrdinalIgnoreCase)
            });
        }
        results.AddRange(extraDynamic);
        return results;
    }

    public static void SetTaskEnabled(ScheduledTaskAuditItem task, bool enable, Action<string> log)
    {
        var cmd = enable ? "Enable-ScheduledTask" : "Disable-ScheduledTask";
        var safePath = task.TaskPath.Replace("'", "''");
        var safeName = task.TaskName.Replace("'", "''");
        var (code, _, err) = ProcessRunner.RunPowerShell($"{cmd} -TaskPath '{safePath}' -TaskName '{safeName}' -ErrorAction Stop | Out-Null", 10000);
        if (code == 0)
        {
            task.State = enable ? "Ready" : "Disabled";
            task.IsSelected = enable;
            log($"{(enable ? "Enabled" : "Disabled")} scheduled task: {task.TaskPath}{task.TaskName}");
        }
        else
        {
            log($"Skipped task '{task.TaskName}': {err}");
        }
    }
}
