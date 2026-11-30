# ⚡ VoltTune

**Windows 10/11 Battery, Performance, Telemetry & Bloatware Optimizer**

VoltTune is a lightweight, standalone native Windows WPF utility designed to diagnose high battery drain, fine-tune Windows power and processor efficiency without sacrificing plugged-in performance, disable unneeded telemetry/background services, manage startup apps, and find/uninstall Windows Store (UWP) and Desktop (Win32) bloatware on **any Windows 10 or Windows 11 PC**.

---

## Key Features

### 1. Dashboard & Live Hardware Telemetry
* Real-time **battery discharge/charge wattage (`W`)**, **battery health %** (full charge vs. design capacity), and **projected runtime**.
* Auto-detects CPU, RAM, GPUs, **NVIDIA dGPU awake/powered-off state** (`nvidia-smi`), display refresh rate, and active power scheme.
* Built-in safety and diagnostic tools: **Create System Restore Point**, **Windows Battery Report**, **7-Day Modern Standby Sleep Study**, **Windows Power Mode Settings**, and one-click **WSL2 shutdown (`wsl --shutdown`)**.

### 2. Power & Performance Tuning (AC = Max Performance · DC = Max Battery)
Automatically detects current state and applies (or reverts) optimizations across **all installed power plans**:
* **Battery & Modern Standby:** Display off (5m), Sleep (10m), Hibernate (45m), disable Network connectivity during Modern Standby on battery, and Energy Saver threshold (40%).
* **Hybrid CPU Tuning:** Sets Processor Boost Mode to `Efficient Enabled` on battery (`Aggressive` on AC) and tunes Energy Performance Preference (EPP) to `70%` DC / `25%` AC across all hybrid core tiers (LPE / E / P-cores).
* **Hardware & Windows Speed:** Intel iGPU Power Plan (`Max Battery Life` DC / `Max Performance` AC), Wireless Max Power Saving (DC), AHCI HIPM+DIPM, Game DVR background recording off, UWP background apps off, Start Menu Bing web search/ads off, and Windows Telemetry/Privacy Group Policies.

### 3. Background Services & Telemetry Audit
* Dynamically scans only the services present on the target machine — covering Windows telemetry/diagnostics (`DiagTrack`, `DPS`, `WerSvc`, `TrkWks`, `MapsBroker`, `PhoneSvc`, etc.), OEM bloat (**ASUS, HP, Dell, Lenovo, MSI, McAfee**), and heavy on-demand services (`WSLService`, `vmms`, `SysMain`, `SQLWriter`, `sshd` → `Manual`).
* Audits and disables **35+ telemetry, CEIP, feedback, diagnostics, and updater scheduled tasks** with one-click restore support.

### 4. Startup Apps Manager
* Scans `HKCU\...\Run`, `HKLM\...\Run`, `Run32`, and Startup folders, flagging high battery-impact apps (Docker, Ollama, cloud sync, game launchers, scanner utilities).
* Enables/disables entries cleanly via Windows `StartupApproved` (fully reversible and synchronized with Task Manager).

### 5. Universal Bloatware Finder & Uninstaller
* Scans **all Microsoft Store (UWP) apps** and **all Desktop (Win32) programs** with instant search and category filters (`Detected Bloatware`, `All Store / UWP`, `All Desktop Apps`, `Show Everything`).
* Classifies `Safe Bloat`, `OEM Bloat`, `Optional Bloat`, and `User App`.
* Optional checkbox to **clear provisioned UWP packages** so future Windows Updates won't reinstall removed Store bloatware.

---

## Build & Publish (Windows 10/11)

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or newer) on Windows.

```powershell
# Build Release
dotnet build VoltTune.csproj -c Release

# Publish standalone single-file portable EXE (runs on any Windows 10/11 x64 PC)
dotnet publish VoltTune.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o publish
```

> **Note:** `VoltTune.exe` includes an application manifest (`requireAdministrator`) and automatically requests UAC elevation so it can query and modify system power schemes, services, scheduled tasks, and policies.

---

## License & Copyright

Copyright (c) 2026 **Sudeshc**.

Licensed under the [MIT License](LICENSE).
