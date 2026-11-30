// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VoltTune.Models;
using VoltTune.Services;

namespace VoltTune;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<OptimizationItem> _powerItems = [];
    private readonly ObservableCollection<ServiceAuditItem> _serviceItems = [];
    private readonly ObservableCollection<ScheduledTaskAuditItem> _taskItems = [];
    private readonly ObservableCollection<StartupAppItem> _startupItems = [];
    private readonly ObservableCollection<InstalledAppItem> _filteredApps = [];
    private List<InstalledAppItem> _allApps = [];
    private string _currentAppFilter = "Bloat";

    private SystemTelemetry _telemetry = new();
    private readonly DispatcherTimer _liveTimer;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();

        GridPower.ItemsSource = _powerItems;
        GridServices.ItemsSource = _serviceItems;
        GridTasks.ItemsSource = _taskItems;
        GridStartup.ItemsSource = _startupItems;
        GridApps.ItemsSource = _filteredApps;

        var isAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        TxtAdminBadge.Text = isAdmin ? "● Administrator Mode" : "⚠ Standard User (Limited)";
        TxtAdminBadge.Foreground = (Brush)FindResource(isAdmin ? "SuccessBrush" : "WarningBrush");

        _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _liveTimer.Tick += async (_, _) => await RefreshLiveTelemetryOnlyAsync();

        Loaded += async (_, _) =>
        {
            await RunFullScanAsync();
            _liveTimer.Start();
        };
    }

    private void Log(string message)
    {
        Dispatcher.Invoke(() =>
        {
            var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            TxtLog.AppendText(line + Environment.NewLine);
            TxtLog.ScrollToEnd();
        });
    }

    private void SetBusy(bool busy, string status = "Ready")
    {
        _isBusy = busy;
        Dispatcher.Invoke(() =>
        {
            TxtBusyStatus.Text = status;
            BtnRescan.IsEnabled = !busy;
            BtnQuickFixAll.IsEnabled = !busy;
        });
    }

    private async Task RunFullScanAsync()
    {
        if (_isBusy) return;
        SetBusy(true, "Scanning hardware, power, services, startup & apps...");
        Log("Starting full system scan...");

        try
        {
            var telemetryTask = Task.Run(() => HardwareMonitorService.ReadTelemetry(true));
            var powerTask = Task.Run(PowerOptimizationEngine.BuildCatalog);
            var servicesTask = Task.Run(ServiceAndTaskEngine.ScanServices);
            var tasksTask = Task.Run(ServiceAndTaskEngine.ScanTelemetryTasks);
            var startupTask = Task.Run(StartupManagerEngine.ScanStartupApps);
            var appsTask = Task.Run(BloatwareEngine.ScanAllApps);

            await Task.WhenAll(telemetryTask, powerTask, servicesTask, tasksTask, startupTask, appsTask);

            _telemetry = telemetryTask.Result;

            _powerItems.Clear();
            foreach (var item in powerTask.Result) _powerItems.Add(item);

            _serviceItems.Clear();
            foreach (var item in servicesTask.Result) _serviceItems.Add(item);

            _taskItems.Clear();
            foreach (var item in tasksTask.Result) _taskItems.Add(item);

            _startupItems.Clear();
            foreach (var item in startupTask.Result) _startupItems.Add(item);

            _allApps = appsTask.Result;
            ApplyAppFilter();
            UpdateDashboardUi();

            Log($"Scan complete: {_powerItems.Count} power checks, {_serviceItems.Count} audited services, {_taskItems.Count} telemetry tasks, {_startupItems.Count} startup items, {_allApps.Count} installed apps ({_allApps.Count(a => a.IsBloat)} bloat).");
        }
        catch (Exception ex)
        {
            Log($"Scan error: {ex.Message}");
        }
        finally
        {
            SetBusy(false, "Ready");
        }
    }

    private async Task RefreshLiveTelemetryOnlyAsync()
    {
        if (_isBusy) return;
        try
        {
            _telemetry = await Task.Run(() => HardwareMonitorService.ReadTelemetry(false, _telemetry));
            UpdateDashboardUi();
        }
        catch { }
    }

    private void UpdateDashboardUi()
    {
        TxtModel.Text = $"Device: {_telemetry.DeviceModel}";
        TxtOs.Text = $"OS: {_telemetry.OsVersion}";
        TxtCpu.Text = $"CPU: {_telemetry.CpuName}";
        TxtRam.Text = $"RAM: {_telemetry.RamInfo}";
        TxtGpu.Text = $"GPU: {_telemetry.GpuSummary}";
        TxtDisplay.Text = $"Display: {_telemetry.DisplaySummary}" + (_telemetry.RefreshRateHz > 60 && !_telemetry.IsOnAc ? "  (Tip: switch to 60Hz on battery!)" : "");
        TxtScheme.Text = $"Active Power Plan: {_telemetry.ActivePowerScheme}";

        TxtNvidia.Text = $"NVIDIA dGPU: {_telemetry.NvidiaGpuState}";
        TxtNvidia.Foreground = (Brush)FindResource(_telemetry.NvidiaAwake && !_telemetry.IsOnAc ? "WarningBrush" : "SuccessBrush");

        if (_telemetry.HasBattery)
        {
            TxtBatteryPct.Text = $"{_telemetry.BatteryPercent}%";
            TxtLiveWatts.Text = _telemetry.LiveWatts > 0 ? $"{_telemetry.LiveWatts:F2} W" : (_telemetry.IsOnAc ? "Plugged In" : "0.00 W");
            TxtLiveWatts.Foreground = (Brush)FindResource(
                _telemetry.IsOnAc ? "AccentBrush" :
                _telemetry.LiveWatts <= 12 ? "SuccessBrush" :
                _telemetry.LiveWatts <= 22 ? "WarningBrush" : "DangerBrush");

            TxtPowerSource.Text = _telemetry.IsOnAc
                ? $"Charging / On AC ({_telemetry.RemainingCapacityWh:F1} Wh)"
                : (_telemetry.EstimatedHoursFromFull > 0
                    ? $"Discharging · Est. ~{_telemetry.EstimatedHoursFromFull:F1}h from 100%"
                    : "Running on Battery");

            TxtBatteryHealth.Text = _telemetry.DesignCapacityWh > 0
                ? $"Health: {_telemetry.BatteryHealthPercent:F1}% ({_telemetry.FullChargeCapacityWh:F1} / {_telemetry.DesignCapacityWh:F1} Wh)"
                : "Battery detected";
        }
        else
        {
            TxtBatteryPct.Text = "AC";
            TxtLiveWatts.Text = "Desktop";
            TxtPowerSource.Text = "No battery detected (Desktop PC)";
            TxtBatteryHealth.Text = "Performance & Debloat mode active";
        }

        int optDone = _powerItems.Count(p => p.IsOptimized);
        int optTotal = _powerItems.Count;
        TxtOptScore.Text = $"{optDone} / {optTotal}";
        TxtOptScore.Foreground = (Brush)FindResource(optDone == optTotal ? "SuccessBrush" : "WarningBrush");
        TxtOptSummary.Text = optDone == optTotal ? "All power & perf checks tuned!" : $"{optTotal - optDone} optimizations ready to apply";

        int bloatApps = _allApps.Count(a => a.IsBloat);
        int unoptServices = _serviceItems.Count(s => !s.IsOptimized);
        int activeTasks = _taskItems.Count(t => !t.State.Equals("Disabled", StringComparison.OrdinalIgnoreCase));
        int totalFindings = bloatApps + unoptServices + activeTasks;
        TxtBloatCount.Text = totalFindings.ToString();
        TxtBloatCount.Foreground = (Brush)FindResource(totalFindings == 0 ? "SuccessBrush" : "DangerBrush");
        TxtBloatSummary.Text = $"{bloatApps} bloat apps · {unoptServices} services · {activeTasks} tasks";
    }

    // NAVIGATION
    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (ViewDashboard == null) return;
        ViewDashboard.Visibility = NavDashboard.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ViewPower.Visibility = NavPower.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ViewServices.Visibility = NavServices.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ViewStartup.Visibility = NavStartup.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ViewBloatware.Visibility = NavBloatware.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        (TxtPageTitle.Text, TxtPageSubtitle.Text) = sender switch
        {
            _ when NavDashboard.IsChecked == true => ("Dashboard & Live Telemetry", "Real-time hardware diagnostics, live wattage, and system health"),
            _ when NavPower.IsChecked == true => ("Power & Performance Optimizations", "Fine-tuned CPU boost/EPP, standby drain fixes, GPU power, and Windows speed"),
            _ when NavServices.IsChecked == true => ("Background Services & Telemetry", "Disable unneeded telemetry, OEM bloat services, and background scheduled tasks"),
            _ when NavStartup.IsChecked == true => ("Startup Apps Manager", "Reversibly disable heavy background apps that launch at login"),
            _ => ("Bloatware Finder & Universal Uninstaller", "Detect & remove Windows Store bloatware, OEM bloatware, or any installed app")
        };
    }

    // TOP BAR ACTIONS
    private async void BtnRescan_Click(object sender, RoutedEventArgs e) => await RunFullScanAsync();

    private async void BtnQuickFixAll_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            "Apply all recommended Power, Performance, Telemetry Policy, Service, and Scheduled Task optimizations?\n\n" +
            "(Installed apps / bloatware are NOT uninstalled automatically — review those in the Bloatware tab.)",
            "Apply Recommended Fixes", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Applying all recommended optimizations...");
        await Task.Run(() =>
        {
            foreach (var p in _powerItems.Where(x => !x.IsOptimized))
                p.Apply?.Invoke(Log);
            PowerOptimizationEngine.RefreshStates(_powerItems);

            foreach (var s in _serviceItems.Where(x => !x.IsOptimized))
                ServiceAndTaskEngine.ApplyServiceChange(s, false, Log);

            foreach (var t in _taskItems.Where(x => !x.State.Equals("Disabled", StringComparison.OrdinalIgnoreCase)))
                ServiceAndTaskEngine.SetTaskEnabled(t, false, Log);
        });

        UpdateDashboardUi();
        SetBusy(false, "Ready");
        Log("All recommended fixes applied! A reboot is recommended for stopped services.");
    }

    // DASHBOARD UTILITIES
    private async void BtnRestorePoint_Click(object sender, RoutedEventArgs e)
    {
        SetBusy(true, "Creating Windows System Restore Point...");
        Log("Creating System Restore Point...");
        var (ok, msg) = await Task.Run(PowerOptimizationEngine.CreateRestorePoint);
        Log(msg);
        SetBusy(false, "Ready");
        MessageBox.Show(msg, ok ? "Restore Point Created" : "Restore Point Info", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private async void BtnBatteryReport_Click(object sender, RoutedEventArgs e)
    {
        Log("Generating Windows Battery Report...");
        var path = await Task.Run(PowerOptimizationEngine.GenerateBatteryReport);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private async void BtnSleepStudy_Click(object sender, RoutedEventArgs e)
    {
        Log("Generating 7-Day Modern Standby Sleep Study...");
        var path = await Task.Run(PowerOptimizationEngine.GenerateSleepStudy);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void BtnWinPowerSettings_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("ms-settings:powersleep") { UseShellExecute = true });
        Log("Opened Windows Power & Battery settings (set On Battery Power Mode to 'Best power efficiency').");
    }

    private async void BtnShutdownWsl_Click(object sender, RoutedEventArgs e)
    {
        Log("Shutting down WSL2 VMs...");
        var (code, outStr, err) = await Task.Run(() => ProcessRunner.Run("wsl.exe", "--shutdown", 10000));
        Log(code == 0 ? "WSL2 stopped cleanly (vmmemWSL freed)." : $"wsl --shutdown: {outStr} {err}");
    }

    // POWER TAB
    private async void BtnApplyPower_Click(object sender, RoutedEventArgs e)
    {
        var selected = _powerItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) { Log("No power optimizations selected."); return; }

        SetBusy(true, "Applying selected power fixes...");
        await Task.Run(() =>
        {
            foreach (var item in selected) item.Apply?.Invoke(Log);
            PowerOptimizationEngine.RefreshStates(_powerItems);
        });
        UpdateDashboardUi();
        SetBusy(false, "Ready");
    }

    private async void BtnRevertPower_Click(object sender, RoutedEventArgs e)
    {
        var selected = _powerItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) { Log("No power optimizations selected to revert."); return; }

        SetBusy(true, "Reverting selected power fixes...");
        await Task.Run(() =>
        {
            foreach (var item in selected) item.Revert?.Invoke(Log);
            PowerOptimizationEngine.RefreshStates(_powerItems);
        });
        UpdateDashboardUi();
        SetBusy(false, "Ready");
    }

    private void BtnSelectNeededPower_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _powerItems) item.IsSelected = !item.IsOptimized;
    }

    // SERVICES & TASKS TAB
    private async void BtnApplyServices_Click(object sender, RoutedEventArgs e)
    {
        var selected = _serviceItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        SetBusy(true, "Updating selected services...");
        await Task.Run(() =>
        {
            foreach (var svc in selected) ServiceAndTaskEngine.ApplyServiceChange(svc, false, Log);
        });
        UpdateDashboardUi();
        SetBusy(false, "Ready");
    }

    private async void BtnRestoreServices_Click(object sender, RoutedEventArgs e)
    {
        var selected = _serviceItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        SetBusy(true, "Restoring selected services...");
        await Task.Run(() =>
        {
            foreach (var svc in selected) ServiceAndTaskEngine.ApplyServiceChange(svc, true, Log);
        });
        UpdateDashboardUi();
        SetBusy(false, "Ready");
    }

    private async void BtnDisableTasks_Click(object sender, RoutedEventArgs e)
    {
        var selected = _taskItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        SetBusy(true, "Disabling telemetry tasks...");
        await Task.Run(() =>
        {
            foreach (var t in selected) ServiceAndTaskEngine.SetTaskEnabled(t, false, Log);
        });
        UpdateDashboardUi();
        SetBusy(false, "Ready");
    }

    private async void BtnEnableTasks_Click(object sender, RoutedEventArgs e)
    {
        var selected = _taskItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        SetBusy(true, "Re-enabling scheduled tasks...");
        await Task.Run(() =>
        {
            foreach (var t in selected) ServiceAndTaskEngine.SetTaskEnabled(t, true, Log);
        });
        UpdateDashboardUi();
        SetBusy(false, "Ready");
    }

    // STARTUP TAB
    private async void BtnDisableStartup_Click(object sender, RoutedEventArgs e)
    {
        var selected = _startupItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        SetBusy(true, "Disabling startup items...");
        await Task.Run(() =>
        {
            foreach (var s in selected) StartupManagerEngine.SetStartupEnabled(s, false, Log);
        });
        SetBusy(false, "Ready");
    }

    private async void BtnEnableStartup_Click(object sender, RoutedEventArgs e)
    {
        var selected = _startupItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        SetBusy(true, "Enabling startup items...");
        await Task.Run(() =>
        {
            foreach (var s in selected) StartupManagerEngine.SetStartupEnabled(s, true, Log);
        });
        SetBusy(false, "Ready");
    }

    private void BtnSelectHeavyStartup_Click(object sender, RoutedEventArgs e)
    {
        foreach (var s in _startupItems)
            s.IsSelected = s.ImpactNote == "High Battery Impact" && s.IsEnabled;
    }

    // BLOATWARE & UNINSTALLER TAB
    private void BtnFilterApps_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag)
        {
            _currentAppFilter = tag;
            BtnFilterBloat.Style = (Style)FindResource(tag == "Bloat" ? "PrimaryButton" : "SecondaryButton");
            BtnFilterUwp.Style = (Style)FindResource(tag == "UWP" ? "PrimaryButton" : "SecondaryButton");
            BtnFilterWin32.Style = (Style)FindResource(tag == "Win32" ? "PrimaryButton" : "SecondaryButton");
            BtnFilterAll.Style = (Style)FindResource(tag == "All" ? "PrimaryButton" : "SecondaryButton");
            ApplyAppFilter();
        }
    }

    private void TxtAppSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyAppFilter();

    private void ApplyAppFilter()
    {
        var q = TxtAppSearch?.Text?.Trim() ?? "";
        var filtered = _allApps.Where(a =>
        {
            bool matchTab = _currentAppFilter switch
            {
                "Bloat" => a.IsBloat,
                "UWP" => a.AppType == "UWP",
                "Win32" => a.AppType == "Win32",
                _ => true
            };
            if (!matchTab) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return a.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                   a.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                   a.Reason.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                   a.Classification.Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        _filteredApps.Clear();
        foreach (var app in filtered) _filteredApps.Add(app);
        if (TxtAppsShowing != null)
            TxtAppsShowing.Text = $"Showing {_filteredApps.Count} of {_allApps.Count} installed apps";
    }

    private void BtnSelectSafeBloat_Click(object sender, RoutedEventArgs e)
    {
        foreach (var a in _filteredApps)
            a.IsSelected = a.Classification is "Safe Bloat" or "OEM Bloat";
    }

    private async void BtnUninstallApps_Click(object sender, RoutedEventArgs e)
    {
        var selected = _allApps.Where(a => a.IsSelected).ToList();
        if (selected.Count == 0) { Log("No apps selected to uninstall."); return; }

        var names = string.Join("\n• ", selected.Take(12).Select(a => $"{a.Name} [{a.AppType}]"));
        if (selected.Count > 12) names += $"\n...and {selected.Count - 12} more";

        var confirm = MessageBox.Show(
            $"Uninstall {selected.Count} selected application(s)?\n\n• {names}",
            "Confirm Uninstall", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        bool removeProvisioned = ChkRemoveProvisioned.IsChecked == true;
        SetBusy(true, $"Uninstalling {selected.Count} app(s)...");

        await Task.Run(() =>
        {
            foreach (var app in selected)
            {
                var ok = BloatwareEngine.UninstallApp(app, removeProvisioned, Log);
                if (ok) app.IsSelected = false;
            }
            _allApps = BloatwareEngine.ScanAllApps();
        });

        ApplyAppFilter();
        UpdateDashboardUi();
        SetBusy(false, "Ready");
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e) => TxtLog.Clear();
}
