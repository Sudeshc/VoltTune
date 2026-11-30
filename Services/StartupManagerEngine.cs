// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using Microsoft.Win32;
using System.IO;
using VoltTune.Models;

namespace VoltTune.Services;

public static class StartupManagerEngine
{
    private static readonly string[] HeavyKeywords =
    [
        "docker", "ollama", "steam", "epic", "discord", "onedrive", "googledrive",
        "dropbox", "scanner", "mfnetwork", "adobe", "spotify", "teams", "skype",
        "cortana", "glidex", "armoury", "aura", "nvidia", "epicgames", "battle.net"
    ];

    public static List<StartupAppItem> ScanStartupApps()
    {
        var items = new List<StartupAppItem>();

        ScanRunKey(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", "HKCU Run", items);

        ScanRunKey(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", "HKLM Run", items);

        ScanRunKey(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32", "HKLM Run32", items);

        ScanStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",
            "User Startup Folder", items);

        ScanStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
            Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",
            "Common Startup Folder", items);

        return items.OrderByDescending(i => i.ImpactNote == "High Battery Impact").ThenBy(i => i.Name).ToList();
    }

    private static void ScanRunKey(RegistryKey root, string runSubKey, string approvedSubKey, string scope, List<StartupAppItem> list)
    {
        try
        {
            using var runKey = root.OpenSubKey(runSubKey, false);
            if (runKey == null) return;
            using var approvedKey = root.OpenSubKey(approvedSubKey, false);

            foreach (var name in runKey.GetValueNames())
            {
                var cmd = runKey.GetValue(name)?.ToString() ?? "";
                if (string.IsNullOrWhiteSpace(cmd)) continue;

                bool enabled = true;
                if (approvedKey?.GetValue(name) is byte[] bytes && bytes.Length > 0)
                    enabled = bytes[0] is 2 or 6;

                list.Add(new StartupAppItem
                {
                    Name = name,
                    Command = cmd,
                    Scope = scope,
                    RegistryValueName = name,
                    IsEnabled = enabled,
                    ImpactNote = ClassifyImpact(name, cmd)
                });
            }
        }
        catch { }
    }

    private static void ScanStartupFolder(string folder, RegistryKey root, string approvedSubKey, string scope, List<StartupAppItem> list)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return;
        try
        {
            using var approvedKey = root.OpenSubKey(approvedSubKey, false);
            foreach (var file in Directory.GetFiles(folder))
            {
                var fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                bool enabled = true;
                if (approvedKey?.GetValue(fileName) is byte[] bytes && bytes.Length > 0)
                    enabled = bytes[0] is 2 or 6;

                list.Add(new StartupAppItem
                {
                    Name = Path.GetFileNameWithoutExtension(fileName),
                    Command = file,
                    Scope = scope,
                    RegistryValueName = fileName,
                    IsEnabled = enabled,
                    ImpactNote = ClassifyImpact(fileName, file)
                });
            }
        }
        catch { }
    }

    private static string ClassifyImpact(string name, string cmd)
    {
        var combined = $"{name} {cmd}".ToLowerInvariant();
        if (combined.Contains("securityhealth") || combined.Contains("defender")) return "Essential Security";
        return HeavyKeywords.Any(k => combined.Contains(k)) ? "High Battery Impact" : "Normal";
    }

    public static void SetStartupEnabled(StartupAppItem item, bool enable, Action<string> log)
    {
        var (root, subKey) = item.Scope switch
        {
            "HKCU Run" => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
            "HKLM Run" => (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
            "HKLM Run32" => (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32"),
            "User Startup Folder" => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"),
            "Common Startup Folder" => (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"),
            _ => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run")
        };

        try
        {
            using var key = root.CreateSubKey(subKey, true);
            byte[] data = enable
                ? [2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                : [3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
            key?.SetValue(item.RegistryValueName, data, RegistryValueKind.Binary);
            item.IsEnabled = enable;
            log($"{(enable ? "Enabled" : "Disabled")} startup item '{item.Name}' ({item.Scope}).");
        }
        catch (Exception ex)
        {
            log($"Could not change startup '{item.Name}': {ex.Message}");
        }
    }
}
