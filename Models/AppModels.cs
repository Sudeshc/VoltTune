// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VoltTune.Models;

public abstract class NotifyBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

public class SystemTelemetry
{
    public string DeviceModel { get; set; } = "Detecting...";
    public string OsVersion { get; set; } = "";
    public string CpuName { get; set; } = "";
    public string RamInfo { get; set; } = "";
    public string GpuSummary { get; set; } = "";
    public string DisplaySummary { get; set; } = "";
    public int RefreshRateHz { get; set; }
    public string ActivePowerScheme { get; set; } = "";

    public bool HasBattery { get; set; }
    public int BatteryPercent { get; set; }
    public bool IsOnAc { get; set; }
    public double LiveWatts { get; set; }
    public double DesignCapacityWh { get; set; }
    public double FullChargeCapacityWh { get; set; }
    public double RemainingCapacityWh { get; set; }
    public double BatteryHealthPercent => DesignCapacityWh > 0 ? Math.Round(FullChargeCapacityWh / DesignCapacityWh * 100.0, 1) : 0;
    public double EstimatedHoursFromFull => (!IsOnAc && LiveWatts > 0.5 && FullChargeCapacityWh > 0)
        ? Math.Round(FullChargeCapacityWh / LiveWatts, 1) : 0;
    public string NvidiaGpuState { get; set; } = "N/A";
    public bool NvidiaAwake { get; set; }
}

public class OptimizationItem : NotifyBase
{
    private bool _isSelected;
    private string _currentState = "Scanning...";
    private bool _isOptimized;

    public string Id { get; set; } = "";
    public string Category { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Impact { get; set; } = "Medium"; // High, Medium, Low
    public string TargetState { get; set; } = "";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public string CurrentState
    {
        get => _currentState;
        set => SetField(ref _currentState, value);
    }

    public bool IsOptimized
    {
        get => _isOptimized;
        set
        {
            if (SetField(ref _isOptimized, value))
                OnPropertyChanged(nameof(StatusLabel));
        }
    }

    public string StatusLabel => IsOptimized ? "Optimized" : "Needs Fix";

    public Func<bool>? CheckOptimized { get; set; }
    public Func<string>? ReadState { get; set; }
    public Action<Action<string>>? Apply { get; set; }
    public Action<Action<string>>? Revert { get; set; }
}

public class ServiceAuditItem : NotifyBase
{
    private bool _isSelected;
    private string _status = "";
    private string _startType = "";

    public string ServiceName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Category { get; set; } = ""; // Telemetry, OEM Bloat, Heavy On-Demand, Phone/Sync
    public string RecommendedStartType { get; set; } = "Disabled"; // Disabled or Manual
    public string OriginalStartType { get; set; } = "Auto";
    public string Reason { get; set; } = "";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public string Status
    {
        get => _status;
        set
        {
            if (SetField(ref _status, value))
                OnPropertyChanged(nameof(IsOptimized));
        }
    }

    public string StartType
    {
        get => _startType;
        set
        {
            if (SetField(ref _startType, value))
                OnPropertyChanged(nameof(IsOptimized));
        }
    }

    public bool IsOptimized =>
        (RecommendedStartType.Equals("Disabled", StringComparison.OrdinalIgnoreCase) &&
         StartType.Equals("Disabled", StringComparison.OrdinalIgnoreCase) &&
         Status.Equals("Stopped", StringComparison.OrdinalIgnoreCase)) ||
        (RecommendedStartType.Equals("Manual", StringComparison.OrdinalIgnoreCase) &&
         StartType.Equals("Manual", StringComparison.OrdinalIgnoreCase));
}

public class ScheduledTaskAuditItem : NotifyBase
{
    private bool _isSelected;
    private string _state = "";

    public string TaskPath { get; set; } = "";
    public string TaskName { get; set; } = "";
    public string Category { get; set; } = "Telemetry";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public string State
    {
        get => _state;
        set => SetField(ref _state, value);
    }
}

public class StartupAppItem : NotifyBase
{
    private bool _isEnabled;
    private bool _isSelected;

    public string Name { get; set; } = "";
    public string Command { get; set; } = "";
    public string Scope { get; set; } = ""; // HKCU Run, HKLM Run, Startup Folder
    public string RegistryValueName { get; set; } = "";
    public string ImpactNote { get; set; } = "Normal";

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetField(ref _isEnabled, value))
                OnPropertyChanged(nameof(StatusText));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public string StatusText => IsEnabled ? "Enabled" : "Disabled";
}

public class InstalledAppItem : NotifyBase
{
    private bool _isSelected;

    public string Name { get; set; } = "";
    public string PackageOrId { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Version { get; set; } = "";
    public string AppType { get; set; } = "UWP"; // UWP or Win32
    public string Classification { get; set; } = "User App"; // Safe Bloat, Optional Bloat, OEM Bloat, User App
    public string Reason { get; set; } = "";
    public string UninstallCommand { get; set; } = "";
    public string QuietUninstallCommand { get; set; } = "";

    public bool IsBloat => Classification is "Safe Bloat" or "Optional Bloat" or "OEM Bloat";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }
}
