// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using Microsoft.Win32;
using System.Diagnostics;
using System.Text.RegularExpressions;
using VoltTune.Models;

namespace VoltTune.Services;

public static class BloatwareEngine
{
    private static readonly Dictionary<string, (string Class, string Reason)> UwpRules = new(StringComparer.OrdinalIgnoreCase)
    {
        // Safe Windows Bloat
        ["Clipchamp.Clipchamp"] = ("Safe Bloat", "Preinstalled video editor bloat"),
        ["Microsoft.BingSearch"] = ("Safe Bloat", "Bing Start Menu web search integration"),
        ["Microsoft.BingNews"] = ("Safe Bloat", "Preinstalled Microsoft News app"),
        ["Microsoft.BingWeather"] = ("Safe Bloat", "Preinstalled Weather feed app"),
        ["Microsoft.BingFinance"] = ("Safe Bloat", "Preinstalled Money/Finance app"),
        ["Microsoft.BingSports"] = ("Safe Bloat", "Preinstalled Sports app"),
        ["Microsoft.GetHelp"] = ("Safe Bloat", "Windows Get Help support launcher"),
        ["Microsoft.Getstarted"] = ("Safe Bloat", "Windows Tips / Get Started bloat"),
        ["Microsoft.MicrosoftOfficeHub"] = ("Safe Bloat", "Microsoft 365 web hub launcher"),
        ["Microsoft.MicrosoftSolitaireCollection"] = ("Safe Bloat", "Preinstalled Solitaire ad-supported games"),
        ["Microsoft.PowerAutomateDesktop"] = ("Safe Bloat", "Preinstalled Power Automate RPA bloat"),
        ["Microsoft.Todos"] = ("Safe Bloat", "Preinstalled Microsoft To Do"),
        ["Microsoft.Windows.DevHome"] = ("Safe Bloat", "Deprecated Microsoft Dev Home app"),
        ["Microsoft.WindowsFeedbackHub"] = ("Safe Bloat", "Windows Feedback & telemetry hub"),
        ["Microsoft.XboxSpeechToTextOverlay"] = ("Safe Bloat", "Xbox speech-to-text overlay"),
        ["MicrosoftCorporationII.QuickAssist"] = ("Safe Bloat", "Windows Quick Assist remote helper"),
        ["Microsoft.StartExperiencesApp"] = ("Safe Bloat", "Start Menu promotional feed/experiences"),
        ["MicrosoftWindows.Client.WebExperience"] = ("Safe Bloat", "Windows Widgets WebView2 background engine"),
        ["Microsoft.People"] = ("Safe Bloat", "Legacy Windows People app"),
        ["Microsoft.MixedReality.Portal"] = ("Safe Bloat", "Mixed Reality Portal bloat"),
        ["Microsoft.Microsoft3DViewer"] = ("Safe Bloat", "Preinstalled 3D Viewer"),
        ["Microsoft.SkypeApp"] = ("Safe Bloat", "Legacy Skype preinstall"),
        ["Microsoft.549981C3F5F10"] = ("Safe Bloat", "Legacy Cortana app"),
        ["Microsoft.ZuneVideo"] = ("Safe Bloat", "Legacy Movies & TV app"),

        // Optional Bloat (confirm before removing)
        ["Microsoft.YourPhone"] = ("Optional Bloat", "Phone Link — runs PhoneExperienceHost in background"),
        ["MicrosoftWindows.CrossDevice"] = ("Optional Bloat", "Cross-Device Resume background service"),
        ["Microsoft.Copilot"] = ("Optional Bloat", "Microsoft Copilot app"),
        ["Microsoft.XboxGamingOverlay"] = ("Optional Bloat", "Xbox Game Bar overlay (keep if you use Game Bar)"),
        ["Microsoft.GamingApp"] = ("Optional Bloat", "Xbox PC App (keep if you use Game Pass)"),
        ["Microsoft.OutlookForWindows"] = ("Optional Bloat", "New web-based Outlook for Windows"),
        ["MSTeams"] = ("Optional Bloat", "Preinstalled Microsoft Teams"),

        // OEM UWP Bloat
        ["ASUSAmbientHAL64"] = ("OEM Bloat", "ASUS Aura Ambient LED strip HAL"),
        ["B9ECED6F.ASUSPCAssistant"] = ("OEM Bloat", "MyASUS companion app"),
        ["B9ECED6F.ArmouryCrate"] = ("OEM Bloat", "ASUS Armoury Crate (consider replacing with G-Helper)"),
        ["AD2F1837.HPJumpStarts"] = ("OEM Bloat", "HP JumpStarts promo app"),
        ["AD2F1837.HPPrinterControl"] = ("OEM Bloat", "HP Smart bloat"),
        ["E046963F.LenovoCompanion"] = ("OEM Bloat", "Lenovo Vantage companion"),
        ["DellInc.DellSupportAssistforPCs"] = ("OEM Bloat", "Dell SupportAssist bloat"),
        ["SpotifyAB.SpotifyMusic"] = ("Optional Bloat", "Preinstalled Spotify Store app"),
        ["Disney.37853FC22B2CE"] = ("Safe Bloat", "Preinstalled Disney+ promo"),
        ["BytedancePte.Ltd.TikTok"] = ("Safe Bloat", "Preinstalled TikTok promo")
    };

    private static readonly (string Pattern, string Class, string Reason)[] Win32BloatPatterns =
    [
        (@"GlideX", "OEM Bloat", "ASUS GlideX phone-mirroring services (4 background services)"),
        (@"Virtual Assistant", "OEM Bloat", "ASUS desktop virtual pet assistant"),
        (@"Aura Wallpaper", "OEM Bloat", "ASUS animated HTML wallpaper engine"),
        (@"AniMeVisionFont", "OEM Bloat", "ASUS AniMe Matrix font package"),
        (@"ASUS Ambient HAL", "OEM Bloat", "ASUS external Aura ambient LED strip HAL"),
        (@"McAfee", "OEM Bloat", "Preinstalled McAfee antivirus trial bloat"),
        (@"Norton 360|NortonLifeLock", "OEM Bloat", "Preinstalled Norton trial bloat"),
        (@"WildTangent", "OEM Bloat", "Preinstalled WildTangent games bloat"),
        (@"ExpressVPN", "OEM Bloat", "Preinstalled VPN promo"),
        (@"Dell SupportAssist|Dell Customer Connect|Dell Digital Delivery", "OEM Bloat", "Dell OEM bloatware"),
        (@"HP Wolf|HP JumpStart|HP Documentation|HP Connection Optimizer", "OEM Bloat", "HP OEM bloatware"),
        (@"^Copilot$", "Optional Bloat", "Microsoft Copilot desktop app"),
        (@"Bonjour", "Optional Bloat", "Apple Bonjour mDNS background service"),
        (@"Dropbox Promotion", "Safe Bloat", "OEM Dropbox promotional shortcut")
    ];

    private static readonly Regex NoiseWin32Filter = new(
        @"Windows SDK|WinRT Intellisense|Visual C\+\+.*Minimum|Visual C\+\+.*Additional|vs_|Microsoft\.Net|DotNet|Targeting Pack|AppHost Pack|Shared Framework|Microsoft\.Android|Microsoft\.iOS|Microsoft\.MacCatalyst|Microsoft\.Maui|Universal CRT|WPT |Kits Configuration|Application Verifier|Windows App Certification|Windows Desktop Extension|WinAppDeploy|windows_toolscorepkg|Icecap|IntelliTrace|DiagnosticsHub|Roslyn|ClickOnce|Entity Framework|Workflow Manager|vcpp_|Python 3\.\d+ (Core|Development|Documentation|Executables|Libraries|Pip|Standard|Tcl|Test|Utility)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<InstalledAppItem> ScanAllApps()
    {
        var results = new List<InstalledAppItem>();
        results.AddRange(ScanUwpApps());
        results.AddRange(ScanWin32Apps());

        return results
            .OrderBy(a => a.Classification switch
            {
                "Safe Bloat" => 0,
                "OEM Bloat" => 1,
                "Optional Bloat" => 2,
                _ => 3
            })
            .ThenBy(a => a.Name)
            .ToList();
    }

    private static List<InstalledAppItem> ScanUwpApps()
    {
        var list = new List<InstalledAppItem>();
        var ps = @"
Get-AppxPackage | Where-Object { -not $_.IsFramework -and $_.SignatureKind -ne 'System' -and $_.NonRemovable -ne $true } |
  ForEach-Object { ""$($_.Name)|$($_.PackageFullName)|$($_.Publisher)|$($_.Version)"" }
";
        var (_, output, _) = ProcessRunner.RunPowerShell(ps, 25000);
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = line.Trim().Split('|');
            if (p.Length < 4) continue;
            var name = p[0];
            if (name.StartsWith("Microsoft.WinAppRuntime", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("MicrosoftCorporationII.WinAppRuntime", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("Extension", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("Extensions", StringComparison.OrdinalIgnoreCase))
                continue;

            string cls = "User App";
            string reason = "Installed Microsoft Store app";
            if (UwpRules.TryGetValue(name, out var rule))
            {
                cls = rule.Class;
                reason = rule.Reason;
            }
            else if (name.Contains("CandyCrush", StringComparison.OrdinalIgnoreCase) ||
                     name.Contains("Solitaire", StringComparison.OrdinalIgnoreCase) ||
                     name.Contains("LinkedIn", StringComparison.OrdinalIgnoreCase) ||
                     name.Contains("Bing", StringComparison.OrdinalIgnoreCase))
            {
                cls = "Safe Bloat";
                reason = "Preinstalled promotional / feed app";
            }

            list.Add(new InstalledAppItem
            {
                Name = CleanUwpDisplayName(name),
                PackageOrId = name,
                Publisher = CleanPublisher(p[2]),
                Version = p[3],
                AppType = "UWP",
                Classification = cls,
                Reason = reason,
                UninstallCommand = p[1],
                IsSelected = cls == "Safe Bloat"
            });
        }
        return list;
    }

    private static List<InstalledAppItem> ScanWin32Apps()
    {
        var list = new List<InstalledAppItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void ReadRoot(RegistryKey root, string path)
        {
            try
            {
                using var key = root.OpenSubKey(path, false);
                if (key == null) return;
                foreach (var sub in key.GetSubKeyNames())
                {
                    using var app = key.OpenSubKey(sub, false);
                    if (app == null) continue;
                    var name = app.GetValue("DisplayName")?.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (Convert.ToInt32(app.GetValue("SystemComponent") ?? 0) == 1) continue;
                    if (NoiseWin32Filter.IsMatch(name)) continue;

                    var uninst = app.GetValue("UninstallString")?.ToString()?.Trim() ?? "";
                    var quiet = app.GetValue("QuietUninstallString")?.ToString()?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(uninst) && string.IsNullOrWhiteSpace(quiet)) continue;
                    if (!seen.Add(name)) continue;

                    var pub = app.GetValue("Publisher")?.ToString()?.Trim() ?? "";
                    var ver = app.GetValue("DisplayVersion")?.ToString()?.Trim() ?? "";

                    string cls = "User App";
                    string reason = "Installed desktop application";
                    foreach (var (pat, c, r) in Win32BloatPatterns)
                    {
                        if (Regex.IsMatch(name, pat, RegexOptions.IgnoreCase))
                        {
                            cls = c;
                            reason = r;
                            break;
                        }
                    }

                    list.Add(new InstalledAppItem
                    {
                        Name = name,
                        PackageOrId = sub,
                        Publisher = pub,
                        Version = ver,
                        AppType = "Win32",
                        Classification = cls,
                        Reason = reason,
                        UninstallCommand = uninst,
                        QuietUninstallCommand = quiet,
                        IsSelected = cls is "Safe Bloat" or "OEM Bloat"
                    });
                }
            }
            catch { }
        }

        ReadRoot(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
        ReadRoot(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
        ReadRoot(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall");

        return list;
    }

    public static bool UninstallApp(InstalledAppItem app, bool removeProvisioned, Action<string> log)
    {
        if (app.AppType == "UWP")
        {
            var safeName = app.PackageOrId.Replace("'", "''");
            var script = $@"
$ErrorActionPreference = 'Stop'
Get-AppxPackage -Name '{safeName}' -AllUsers -ErrorAction SilentlyContinue | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue
Get-AppxPackage -Name '{safeName}' -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction Stop
{(removeProvisioned ? $"Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq '{safeName}' | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null" : "")}
";
            var (code, _, err) = ProcessRunner.RunPowerShell(script, 45000);
            if (code == 0)
            {
                log($"Uninstalled UWP app: {app.Name}{(removeProvisioned ? " (+ cleared provisioned package)" : "")}");
                return true;
            }
            log($"Failed uninstalling '{app.Name}': {err}");
            return false;
        }
        else
        {
            // Win32 Uninstall
            var msiMatch = Regex.Match(app.UninstallCommand, @"(\{[0-9A-Fa-f\-]{36}\})");
            if (app.UninstallCommand.Contains("msiexec", StringComparison.OrdinalIgnoreCase) && msiMatch.Success)
            {
                var (code, _, err) = ProcessRunner.Run("msiexec.exe", $"/x {msiMatch.Groups[1].Value} /qn /norestart", 120000);
                if (code is 0 or 3010)
                {
                    log($"Silently uninstalled MSI app: {app.Name}");
                    return true;
                }
                log($"MSI uninstall '{app.Name}' returned code {code}: {err}");
                return false;
            }

            if (!string.IsNullOrWhiteSpace(app.QuietUninstallCommand))
            {
                var (code, _, err) = ProcessRunner.Run("cmd.exe", $"/c {app.QuietUninstallCommand}", 120000);
                if (code is 0 or 3010)
                {
                    log($"Silently uninstalled: {app.Name}");
                    return true;
                }
                log($"Quiet uninstall '{app.Name}' returned code {code}: {err}");
            }

            // Fallback: launch native interactive uninstaller
            try
            {
                log($"Launching native uninstaller for: {app.Name}...");
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c {app.UninstallCommand}",
                    UseShellExecute = true
                });
                proc?.WaitForExit(180000);
                log($"Uninstaller completed for: {app.Name}");
                return true;
            }
            catch (Exception ex)
            {
                log($"Could not launch uninstaller for '{app.Name}': {ex.Message}");
                return false;
            }
        }
    }

    private static string CleanUwpDisplayName(string pkgName)
    {
        var idx = pkgName.IndexOf('.');
        return idx > 0 && idx < pkgName.Length - 1 ? $"{pkgName[(idx + 1)..]} ({pkgName[..idx]})" : pkgName;
    }

    private static string CleanPublisher(string raw)
    {
        var m = Regex.Match(raw, @"CN=([^,]+)");
        return m.Success ? m.Groups[1].Value : raw;
    }
}
