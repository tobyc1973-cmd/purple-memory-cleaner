# 🌌 Purple Memory Cleaner — Quantum Core Edition
**Version 1.0.4** • *High-Performance Windows Memory Optimization & Standby Reclamation Suite*  
Created by WPClearPath.com • [WPClearPath Software Solutions](https://wpclearpath.com)

---

## ⚡ Overview
**Purple Memory Cleaner** is a Windows memory optimizer built from the ground up to be **unlike any other application imaginable**. Rather than a bland utility box, it combines **low-level Windows NT kernel memory management** with an **audiovisual sci-fi workstation**:
- 🌀 **Real-Time Quantum Particle Singularity**: A dynamic particle simulation reacts to real-time RAM pressure with display-refresh-rate-independent physics (60Hz to 240Hz+). High memory loads cause turbulent chaotic orbits; triggering a purge causes a gravitational singularity collapse, outward shockwave, and nebula stabilization.
- 🔊 **Procedural 16-Bit PCM Audio Synthesizer**: In-memory mathematical audio synthesis delivers futuristic warp charges, crystalline arpeggio completion chimes, and surgical quench zaps without external audio files.
- 🔬 **5-Vector Industrial Reclamation Engine**: Cleans both process private working sets and Windows kernel standby/file cache lists.
- 🎯 **Surgical Process Matrix**: Live visual tracking of top RAM consumers with in-place differential synchronization and 1-click individual process working set compaction.
- 🛡️ **Kinetic Sentinel Autopilot**: Autonomous background monitor that triggers silent memory compaction when usage exceeds customizable thresholds (e.g., 75%, 80%, 85%, 90%) or time intervals.

---

## 🚀 Instant Executable
The standalone single-file executable is ready to run immediately with **zero installation** and **no runtime prerequisites**:
- **Location:** [`PurpleMemoryCleaner.exe`](file:///F:/WPClearPath%20Software/Software%20Zip/Purple%20Memory%20Cleaner/PurpleMemoryCleaner.exe)
- **Architecture:** `x64 Windows 10 / Windows 11`
- **File Version:** `1.0.4.0` (Product Version `1.0.4`)

---

## 📝 Release Notes & Changelog

### Version 1.0.4
- **Normalized Typography & Layout Scaling:** Increased and normalized all HUD, card, process matrix, and Sentinel font sizes (minimum `10.5`–`11` pt for micro labels, `12`–`13.5` pt for body/controls, `19`–`22` pt for metrics, `42` pt for core readout) and expanded default window dimensions (`1040x700`) for clean legibility.

### Version 1.0.3
- **LOH Compaction & Privilege Optimization:** Enabled `GCLargeObjectHeapCompactionMode.CompactOnce` during runtime heap compaction and eliminated redundant `AcquirePrivileges()` calls inside `ExecuteComprehensivePurge`.
- **Concurrency & Lifecycle Hardening:** Added an `Interlocked` in-flight guard to `RefreshProcessList()`, implemented `IDisposable` on `QuantumCleanerViewModel` to stop `_telemetryTimer` and detach event handlers on close, and made the system tray balloon message reflect live Sentinel state.
- **Idle CPU & Audio Caching:** Unsubscribed `CompositionTarget.Rendering` while `QuantumParticleHost.IsPaused` is active, and cached procedural WAV buffers in `QuantumAudioEngine` via `Lazy<byte[]>`.
- **Solution & Test Coverage:** Added root `PurpleMemoryCleaner.slnx` and expanded xUnit coverage for ViewModel graph generation, exclusion parsing, and particle state transitions.

### Version 1.0.2
- **Differential In-Place Process Sync:** Replaced brute-force `Clear()` + `Add()` collection rebuilds with in-place keyed differential updates (`ObservableCollection<ProcessItem>`). Preserves scroll position, eliminates row flickering, and stops 41 `CollectionChanged` events from firing every 3 seconds.
- **Display-Refresh-Rate-Independent Delta Time ($\Delta t$):** Refactored `QuantumParticleEngine` using high-resolution stopwatch delta-time calculations, ensuring identical natural physics speeds across 60Hz, 120Hz, 144Hz, and 240Hz+ monitors.
- **Zero-Allocation Frozen Brush Cache:** Pre-allocated and frozen 2D quantized brush lookup tables and pens. Cuts per-frame Gen-0 GC heap allocations down to zero.
- **Background Render Suspension:** Automatically pauses particle simulation calculations when the window is minimized or hidden in the notification tray, achieving true 0% idle CPU usage.
- **Win32 `SeDebugPrivilege` Token Acquisition:** Added token privilege adjustment (`AdjustTokenPrivileges`) to enable `SeDebugPrivilege` when running elevated as Administrator, unlocking memory trimming for protected services and background processes.
- **Single-Instance Enforcement:** Introduced a named global OS Mutex (`PurpleMemoryCleaner_SingleInstance_Mutex_2026`) in `App.xaml.cs` to prevent duplicate concurrent processes.

### Version 1.0.1
- **Fixed Button Binding (`Initiate Quantum Purge`):** Fixed an inverted `IsEnabled` binding expression where the purge button was initialized in a disabled state. Introduced `CanPurge` property with dynamic button text feedback (`"PURGING QUANTUM CORE..."`) and dimming state triggers.
- **Fixed Surgical Quench Buttons:** Corrected `CanQuench` property binding across all items in the Surgical Process Matrix.
- **Enhanced Process Access Routine:** Upgraded `OpenProcess` calls to dual-probe `PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION` (0x1100) and fallback to standard query access (0x0500), substantially expanding the count of trim-eligible background and user processes on modern Windows 10/11.
- **Self-Process Optimization:** Added instantaneous working set compaction for the host executable process itself upon purge initiation.
- **Robust Exception Shielding:** Wrapped all purge and quench execution vectors in bulletproof `try / catch / finally` blocks to ensure state is never locked.

---

## 🛠️ The 5 Deep Reclamation Vectors

| Vector | Mechanism | Description |
| :--- | :--- | :--- |
| **Vector 1: Working Set Vacuum** | `psapi!EmptyWorkingSet` | Traverses active applications (Chrome, Discord, IDEs, background tools) and trims dormant private working sets. |
| **Vector 2: Standby Cache Purge** | `ntdll!NtSetSystemInformation` (Command 4 & 5) | Flushes SuperFetch/SysMain standby lists, unlocking physical RAM for games and high-throughput workloads. |
| **Vector 3: Modified Page Flush** | `ntdll!NtSetSystemInformation` (Command 3) | Forces pending modified pages to disk so they transition into clean standby memory. |
| **Vector 4: System File Cache Flush** | `kernel32!SetSystemFileCacheSize` | Truncates Windows kernel file-system buffer caches. |
| **Vector 5: Heap Compaction & GC** | CLR LOH + Heap Quota Normalization | Compacts runtime heaps and clears internal fragmentation. |

---

## 🎮 Key Features & Modes

### 1. Quantum Reactor Singularity (Left Panel)
- **Holographic Core:** Large real-time digital RAM usage percentage surrounded by concentric pulsating neon energy rings.
- **Particle Dynamics:** Over 170 glowing motes swirl in elliptical orbits. Their velocity and agitation scale directly with system memory load.
- **"Initiate Quantum Purge":** 1-click trigger initiating the multi-vector purge sequence, particle collapse, shockwave, and synthesized audio cues.

### 2. Telemetry HUD (Right Panel - Tab 1)
- **60-Second Real-Time Wave Graph:** Polyline and gradient area graph illustrating memory velocity over the last 60 seconds.
- **Hardware Telemetry Tiles:**
  - *Physical Memory:* Used, Free, Installed Hardware Total.
  - *Standby Cache:* Reclaimable SuperFetch cache.
  - *Commit Charge:* Current virtual allocation vs. Commit limit.
  - *Kernel Driver Pools:* Real-time Non-Paged Pool (crucial for diagnosing driver memory leaks) and Paged Pool.
- **Session Reclamation Tracker:** Cumulative tally of gigabytes reclaimed across purge cycles.
- **⚡ Gaming Pre-Load Preset:** One-click configuration to clear all standby memory prior to launching intensive games.

### 3. Surgical Process Matrix (Right Panel - Tab 2)
- Real-time monitor of top memory-consuming processes.
- Visual memory impact bars and formatted MB/GB consumption.
- Real-time search filter (filter by process name or PID).
- **⚡ Quench Button:** Surgically compacts the working set of that single targeted process.

### 4. Autonomous Sentinel (Right Panel - Tab 3)
- Background auto-pilot service.
- Configurable memory threshold triggers: `75%`, `80%`, `85%`, or `90%`.
- Cyclic interval triggers: Every `15`, `30`, or `60` minutes.
- Works continuously even when minimized to the system tray.

### 5. Window Controls & System Tray
- Custom borderless dark glassmorphism frame with neon purple glow.
- **Elevation Status Badge:** Displays `KERNEL DIRECT LINK [ADMIN]` or `USER MODE [CLICK TO ELEVATE]`. Standard mode works out of the box; clicking the badge requests UAC elevation to unlock kernel standby clearing.
- **📌 Pin Always-on-Top:** Keep the HUD pinned over games or workstations.
- **🔊 Audio Mute Switch:** Toggle synthesized procedural sound effects on or off.
- **📥 System Tray Mode:** Minimizes to the Windows taskbar notification tray with tooltip status and context menu options.

---

## 📂 Project Structure
```
Purple Memory Cleaner/
│
├── PurpleMemoryCleaner.exe               # Standalone Single-File Windows Executable (v1.0.2)
├── app.ico                               # Multi-resolution custom purple quantum crystal icon
├── README.md                             # Documentation & user manual
│
├── PurpleMemoryCleaner/                  # Source Code (.NET 8 WPF)
│   ├── PurpleMemoryCleaner.csproj        # Build configuration, metadata & versioning
│   ├── App.xaml / App.xaml.cs            # Application lifecycle
│   ├── MainWindow.xaml / .xaml.cs        # Cyber-quantum UI & interaction logic
│   ├── Native/
│   │   └── Win32Memory.cs                # Win32 & NT kernel P/Invoke memory management
│   ├── Audio/
│   │   └── QuantumAudioEngine.cs         # Pure procedural 16-bit PCM sound synthesizer
│   ├── Simulation/
│   │   └── QuantumParticleEngine.cs      # Framerate-independent particle physics & singularity renderer
│   ├── ViewModels/
│   │   └── QuantumCleanerViewModel.cs    # MVVM telemetry, graph buffer & sentinel loop
│   └── Models/
│       └── ProcessItem.cs                # Process matrix data model
│
└── PurpleMemoryCleaner-v1.0.2-Standalone/# Deployment output directory
```

---

## 🛡️ Requirements
- **OS:** Windows 10 (1809+) or Windows 11 (64-bit)
- **Privileges:** Runs as standard user (for process working set trimming); Administrator privilege unlocks full kernel standby cache purge.
- **Dependencies:** Completely standalone — no external runtimes or DLLs required.
