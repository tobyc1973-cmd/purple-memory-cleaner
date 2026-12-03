using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using PurpleMemoryCleaner.Audio;
using PurpleMemoryCleaner.Models;
using PurpleMemoryCleaner.Native;
using PurpleMemoryCleaner.Services;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace PurpleMemoryCleaner.ViewModels
{
    public class QuantumCleanerViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly DispatcherTimer _telemetryTimer;
        private readonly List<double> _historyBuffer = new();
        private const int MaxHistoryPoints = 60;
        private int _processRefreshCounter = 0;
        private int _isRefreshingProcesses = 0;
        private bool _disposed = false;
        private DateTime _lastSentinelPurge = DateTime.Now;
        private double _graphWidth = 340.0;
        private double _graphHeight = 75.0;

        private static readonly Brush AdminBadgeBrush = CreateFrozenBrush(Color.FromRgb(168, 85, 247));
        private static readonly Brush UserBadgeBrush = CreateFrozenBrush(Color.FromRgb(245, 158, 11));

        private static Brush CreateFrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public bool IsProcessMatrixActive { get; set; } = false;

        // Visual / UI state
        private bool _isPurging = false;
        private string _statusMessage = "SYSTEM NOMINAL - QUANTUM MATRIX ACTIVE";
        private string _lastPurgeText = "No purges recorded this session";
        private string _searchFilter = "";
        private PointCollection _graphPolygonPoints = new();
        private PointCollection _graphLinePoints = new();

        // Telemetry
        private double _ramLoadPercent = 0.0;
        private string _usedRamText = "0.0 GB";
        private string _freeRamText = "0.0 GB";
        private string _totalRamText = "0.0 GB";
        private string _standbyText = "0.0 GB";
        private string _commitText = "0.0 / 0.0 GB";
        private string _pagedPoolText = "0 MB";
        private string _nonPagedPoolText = "0 MB";
        private uint _processCount = 0;

        // Session Stats
        private long _sessionReclaimedBytes = 0;
        private int _purgeCyclesCount = 0;

        // Purge Vectors
        private bool _purgeWorkingSets = true;
        private bool _purgeStandby = true;
        private bool _flushModified = true;
        private bool _purgeFileCache = true;
        private bool _flushSystemSets = true;

        // Sentinel Auto-Pilot & Persistence
        private bool _sentinelEnabled = false;
        private int _sentinelThreshold = 80; // 80% default
        private int _sentinelInterval = 30; // 30 mins
        private string _sentinelStatusText = "Sentinel Offline (Standby)";
        private bool _isPinned = false;
        private string _excludedProcessesText = "";
        private List<string> _excludedProcesses = new();
        private bool _isInitializing = true;

        // Collections
        public ObservableCollection<ProcessItem> Processes { get; } = new();
        public ICollectionView FilteredProcesses { get; }
        public ObservableCollection<string> PurgeHistory { get; } = new();

        public event Action? OnPurgeInitiated;
        public event Action? OnPurgeFinished;

        public bool IsAdmin { get; }

        public QuantumCleanerViewModel()
        {
            IsAdmin = Win32Memory.IsAdmin();
            FilteredProcesses = CollectionViewSource.GetDefaultView(Processes);
            FilteredProcesses.Filter = FilterProcessItem;

            LoadSettings();
            _isInitializing = false;

            // Initialize 60 history points with initial value
            var initial = Win32Memory.GetCurrentMemorySnapshot();
            for (int i = 0; i < MaxHistoryPoints; i++)
            {
                _historyBuffer.Add(initial.MemoryLoadPercent);
            }
            UpdateTelemetry(initial);
            RefreshProcessList();

            // Setup 1000ms real-time loop
            _telemetryTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(1000)
            };
            _telemetryTimer.Tick += OnTelemetryTick;
            _telemetryTimer.Start();
        }

        #region Properties

        public bool IsPurging
        {
            get => _isPurging;
            set
            {
                if (_isPurging != value)
                {
                    _isPurging = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CanPurge));
                    OnPropertyChanged(nameof(PurgeButtonText));
                }
            }
        }

        public bool CanPurge => !_isPurging;
        public string PurgeButtonText => _isPurging ? "PURGING QUANTUM CORE..." : "INITIATE QUANTUM PURGE";

        public string StatusMessage
        {
            get => _statusMessage;
            set
            {
                if (_statusMessage != value)
                {
                    _statusMessage = value;
                    OnPropertyChanged();
                }
            }
        }

        public string LastPurgeText
        {
            get => _lastPurgeText;
            set
            {
                if (_lastPurgeText != value)
                {
                    _lastPurgeText = value;
                    OnPropertyChanged();
                }
            }
        }

        public double RamLoadPercent
        {
            get => _ramLoadPercent;
            set
            {
                if (Math.Abs(_ramLoadPercent - value) > 0.05)
                {
                    _ramLoadPercent = value;
                    OnPropertyChanged();
                }
            }
        }

        public string UsedRamText
        {
            get => _usedRamText;
            set { if (_usedRamText != value) { _usedRamText = value; OnPropertyChanged(); } }
        }

        public string FreeRamText
        {
            get => _freeRamText;
            set { if (_freeRamText != value) { _freeRamText = value; OnPropertyChanged(); } }
        }

        public string TotalRamText
        {
            get => _totalRamText;
            set { if (_totalRamText != value) { _totalRamText = value; OnPropertyChanged(); } }
        }

        public string StandbyText
        {
            get => _standbyText;
            set { if (_standbyText != value) { _standbyText = value; OnPropertyChanged(); } }
        }

        public string CommitText
        {
            get => _commitText;
            set { if (_commitText != value) { _commitText = value; OnPropertyChanged(); } }
        }

        public string PagedPoolText
        {
            get => _pagedPoolText;
            set { if (_pagedPoolText != value) { _pagedPoolText = value; OnPropertyChanged(); } }
        }

        public string NonPagedPoolText
        {
            get => _nonPagedPoolText;
            set { if (_nonPagedPoolText != value) { _nonPagedPoolText = value; OnPropertyChanged(); } }
        }

        public uint ProcessCount
        {
            get => _processCount;
            set { if (_processCount != value) { _processCount = value; OnPropertyChanged(); } }
        }

        public string SessionReclaimedFormatted
        {
            get
            {
                double gb = _sessionReclaimedBytes / (1024.0 * 1024 * 1024);
                if (gb >= 1.0)
                {
                    return $"+{gb:F2} GB";
                }
                double mb = _sessionReclaimedBytes / (1024.0 * 1024);
                return $"+{mb:F0} MB";
            }
        }

        public int PurgeCyclesCount
        {
            get => _purgeCyclesCount;
            set
            {
                if (_purgeCyclesCount != value)
                {
                    _purgeCyclesCount = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(SessionReclaimedFormatted));
                }
            }
        }

        public string PrivilegeBadgeText => IsAdmin
            ? "KERNEL DIRECT LINK [ADMIN]"
            : "USER MODE [WORKING SETS ONLY]";

        public Brush PrivilegeBadgeBrush => IsAdmin ? AdminBadgeBrush : UserBadgeBrush;

        public bool PurgeWorkingSets
        {
            get => _purgeWorkingSets;
            set { if (_purgeWorkingSets != value) { _purgeWorkingSets = value; OnPropertyChanged(); SaveSettings(); } }
        }

        public bool PurgeStandby
        {
            get => _purgeStandby;
            set { if (_purgeStandby != value) { _purgeStandby = value; OnPropertyChanged(); SaveSettings(); } }
        }

        public bool FlushModified
        {
            get => _flushModified;
            set { if (_flushModified != value) { _flushModified = value; OnPropertyChanged(); SaveSettings(); } }
        }

        public bool PurgeFileCache
        {
            get => _purgeFileCache;
            set { if (_purgeFileCache != value) { _purgeFileCache = value; OnPropertyChanged(); SaveSettings(); } }
        }

        public bool FlushSystemSets
        {
            get => _flushSystemSets;
            set { if (_flushSystemSets != value) { _flushSystemSets = value; OnPropertyChanged(); SaveSettings(); } }
        }

        public bool IsPinned
        {
            get => _isPinned;
            set { if (_isPinned != value) { _isPinned = value; OnPropertyChanged(); SaveSettings(); } }
        }

        public string ExcludedProcessesText
        {
            get => _excludedProcessesText;
            set
            {
                if (_excludedProcessesText != value)
                {
                    _excludedProcessesText = value;
                    _excludedProcesses = ParseExcludedProcesses(value);
                    OnPropertyChanged();
                    SaveSettings();
                }
            }
        }

        public bool SentinelEnabled
        {
            get => _sentinelEnabled;
            set
            {
                if (_sentinelEnabled != value)
                {
                    _sentinelEnabled = value;
                    if (_sentinelEnabled)
                    {
                        _lastSentinelPurge = DateTime.Now;
                    }
                    OnPropertyChanged();
                    SentinelStatusText = _sentinelEnabled
                        ? $"Active: Trigger >= {_sentinelThreshold}% or every {_sentinelInterval}m"
                        : "Sentinel Offline (Standby)";
                    SaveSettings();
                }
            }
        }

        public int SentinelThreshold
        {
            get => _sentinelThreshold;
            set
            {
                if (_sentinelThreshold != value)
                {
                    _sentinelThreshold = value;
                    OnPropertyChanged();
                    if (_sentinelEnabled)
                    {
                        SentinelStatusText = $"Active: Trigger >= {_sentinelThreshold}% or every {_sentinelInterval}m";
                    }
                    SaveSettings();
                }
            }
        }

        public int SentinelInterval
        {
            get => _sentinelInterval;
            set
            {
                if (_sentinelInterval != value)
                {
                    _sentinelInterval = value;
                    OnPropertyChanged();
                    if (_sentinelEnabled)
                    {
                        SentinelStatusText = $"Active: Trigger >= {_sentinelThreshold}% or every {_sentinelInterval}m";
                    }
                    SaveSettings();
                }
            }
        }

        public string SentinelStatusText
        {
            get => _sentinelStatusText;
            set
            {
                if (_sentinelStatusText != value)
                {
                    _sentinelStatusText = value;
                    OnPropertyChanged();
                }
            }
        }

        public string SearchFilter
        {
            get => _searchFilter;
            set
            {
                if (_searchFilter != value)
                {
                    _searchFilter = value;
                    OnPropertyChanged();
                    FilteredProcesses.Refresh();
                }
            }
        }

        public PointCollection GraphPolygonPoints
        {
            get => _graphPolygonPoints;
            private set
            {
                _graphPolygonPoints = value;
                OnPropertyChanged();
            }
        }

        public PointCollection GraphLinePoints
        {
            get => _graphLinePoints;
            private set
            {
                _graphLinePoints = value;
                OnPropertyChanged();
            }
        }

        public bool IsAudioMuted
        {
            get => QuantumAudioEngine.IsMuted;
            set
            {
                if (QuantumAudioEngine.IsMuted != value)
                {
                    QuantumAudioEngine.IsMuted = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(AudioButtonIcon));
                    SaveSettings();
                }
            }
        }

        public string AudioButtonIcon => IsAudioMuted ? "🔇" : "🔊";

        #endregion

        #region Telemetry & Sentinel Logic

        private void OnTelemetryTick(object? sender, EventArgs e)
        {
            var snap = Win32Memory.GetCurrentMemorySnapshot();
            UpdateTelemetry(snap);

            // Update Graph history
            _historyBuffer.Add(snap.MemoryLoadPercent);
            if (_historyBuffer.Count > MaxHistoryPoints)
            {
                _historyBuffer.RemoveAt(0);
            }
            GenerateGraphPoints(_graphWidth, _graphHeight);

            // Check Autonomous Sentinel
            if (SentinelEnabled && !IsPurging)
            {
                bool thresholdExceeded = snap.MemoryLoadPercent >= SentinelThreshold;
                bool intervalReached = (DateTime.Now - _lastSentinelPurge).TotalMinutes >= SentinelInterval;

                if (thresholdExceeded || intervalReached)
                {
                    _lastSentinelPurge = DateTime.Now;
                    StatusMessage = thresholdExceeded
                        ? $"SENTINEL TRIGGER: RAM at {snap.MemoryLoadPercent:F0}% >= {SentinelThreshold}%"
                        : $"SENTINEL TRIGGER: Scheduled interval ({SentinelInterval}m) elapsed";
                    _ = RunFullPurgeAsync(isSentinelTriggered: true);
                }
            }

            // Periodic process list refresh (every 3 seconds, only when Matrix tab is visible)
            if (IsProcessMatrixActive && !IsPurging)
            {
                _processRefreshCounter++;
                if (_processRefreshCounter >= 3)
                {
                    _processRefreshCounter = 0;
                    RefreshProcessList();
                }
            }
        }

        private void UpdateTelemetry(MemorySnapshot snap)
        {
            RamLoadPercent = snap.MemoryLoadPercent;
            UsedRamText = $"{snap.UsedGb:F2} GB";
            FreeRamText = $"{snap.FreeGb:F2} GB";
            TotalRamText = $"{snap.TotalGb:F1} GB";
            StandbyText = $"{snap.StandbyGb:F2} GB";
            CommitText = $"{snap.CommitTotalGb:F1} / {snap.CommitLimitGb:F1} GB";
            PagedPoolText = $"{snap.KernelPagedMb:F0} MB";
            NonPagedPoolText = $"{snap.KernelNonPagedMb:F0} MB";
            ProcessCount = snap.ProcessCount;
        }

        public void UpdateGraphDimensions(double width, double height)
        {
            if (width > 10 && height > 10)
            {
                _graphWidth = width;
                _graphHeight = height;
                GenerateGraphPoints(_graphWidth, _graphHeight);
            }
        }

        public void GenerateGraphPoints(double width, double height)
        {
            if (_historyBuffer.Count < 2) return;

            var linePoints = new PointCollection();
            var polyPoints = new PointCollection();

            double stepX = width / (MaxHistoryPoints - 1);
            polyPoints.Add(new System.Windows.Point(0, height));

            for (int i = 0; i < _historyBuffer.Count; i++)
            {
                double x = i * stepX;
                double val = Math.Clamp(_historyBuffer[i], 0.0, 100.0);
                // Inverse Y (0 at top, 100% load near top margin)
                double y = height - (val / 100.0 * (height - 8)) - 4;

                var pt = new System.Windows.Point(x, y);
                linePoints.Add(pt);
                polyPoints.Add(pt);
            }

            polyPoints.Add(new System.Windows.Point((_historyBuffer.Count - 1) * stepX, height));

            GraphLinePoints = linePoints;
            GraphPolygonPoints = polyPoints;
        }

        private bool FilterProcessItem(object item)
        {
            if (item is ProcessItem pi)
            {
                if (string.IsNullOrWhiteSpace(_searchFilter)) return true;
                return pi.Name.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase)
                    || pi.Pid.ToString().Contains(_searchFilter);
            }
            return false;
        }

        public void RefreshProcessList()
        {
            if (Interlocked.CompareExchange(ref _isRefreshingProcesses, 1, 0) != 0)
            {
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    var procs = Process.GetProcesses();
                    var list = new List<ProcessItem>();

                    foreach (var p in procs)
                    {
                        try
                        {
                            long mem = p.WorkingSet64;
                            double mb = mem / (1024.0 * 1024.0);
                            if (mb > 15.0) // Only show processes with > 15 MB to keep UI clean
                            {
                                string exePath = "";
                                try
                                {
                                    exePath = p.MainModule?.FileName ?? "";
                                }
                                catch
                                {
                                    // Protected or 32/64-bit boundary process
                                }

                                list.Add(new ProcessItem
                                {
                                    Pid = p.Id,
                                    Name = p.ProcessName,
                                    ExecutablePath = exePath,
                                    MemoryMb = mb
                                });
                            }
                        }
                        catch
                        {
                            // System protected process
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }

                    // Sort descending by memory usage
                    var sorted = list.OrderByDescending(x => x.MemoryMb).Take(40).ToList();
                    double maxMem = sorted.Count > 0 ? sorted[0].MemoryMb : 1.0;
                    foreach (var item in sorted)
                    {
                        item.ImpactPercent = Math.Clamp(item.MemoryMb / maxMem * 100.0, 5.0, 100.0);
                    }

                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                    {
                        // In-place differential sync: preserves scroll position and prevents UI teardown/flicker
                        var existingMap = Processes.ToDictionary(p => p.Pid);
                        var newPids = new HashSet<int>(sorted.Select(s => s.Pid));

                        // 1. Remove items no longer in top list
                        for (int i = Processes.Count - 1; i >= 0; i--)
                        {
                            if (!newPids.Contains(Processes[i].Pid))
                            {
                                Processes.RemoveAt(i);
                            }
                        }

                        // 2. Update existing items in-place and insert new ones at correct position
                        for (int i = 0; i < sorted.Count; i++)
                        {
                            var target = sorted[i];
                            if (existingMap.TryGetValue(target.Pid, out var existing))
                            {
                                existing.MemoryMb = target.MemoryMb;
                                existing.ImpactPercent = target.ImpactPercent;
                                if (existing.Name != target.Name)
                                {
                                    existing.Name = target.Name;
                                }
                                if (string.IsNullOrEmpty(existing.ExecutablePath) && !string.IsNullOrEmpty(target.ExecutablePath))
                                {
                                    existing.ExecutablePath = target.ExecutablePath;
                                }

                                int currentIndex = Processes.IndexOf(existing);
                                if (currentIndex != -1 && currentIndex != i && i < Processes.Count)
                                {
                                    Processes.Move(currentIndex, i);
                                }
                            }
                            else
                            {
                                if (i < Processes.Count)
                                {
                                    Processes.Insert(i, target);
                                }
                                else
                                {
                                    Processes.Add(target);
                                }
                            }
                        }
                    });
                }
                catch
                {
                    // Ignore process enumeration transient errors
                }
                finally
                {
                    Interlocked.Exchange(ref _isRefreshingProcesses, 0);
                }
            });
        }

        #endregion

        #region Actions

        public async Task RunFullPurgeAsync(bool isSentinelTriggered = false)
        {
            if (IsPurging) return;

            try
            {
                IsPurging = true;
                StatusMessage = isSentinelTriggered
                    ? "SENTINEL AUTOPILOT: COMPRESSING MEMORY..."
                    : "INITIATING QUANTUM CORE COMPRESSION...";
                if (!isSentinelTriggered)
                {
                    QuantumAudioEngine.PlayPurgeInitiate();
                }
                OnPurgeInitiated?.Invoke();

                // Allow the singularity visual animation to collapse particles
                await Task.Delay(400);

                var excludedSnapshot = _excludedProcesses.ToArray();

                // Execute low-level Win32/NT memory reclamation
                var result = await Task.Run(() => Win32Memory.ExecuteComprehensivePurge(
                    PurgeWorkingSets,
                    PurgeStandby,
                    FlushModified,
                    PurgeFileCache,
                    FlushSystemSets,
                    excludedSnapshot
                ));

                _sessionReclaimedBytes += result.ReclaimedBytes;
                PurgeCyclesCount++;

                // Trigger shockwave & crystalline completion chime
                if (!isSentinelTriggered)
                {
                    QuantumAudioEngine.PlayPurgeComplete();
                }
                OnPurgeFinished?.Invoke();

                // Update UI status
                var afterSnap = Win32Memory.GetCurrentMemorySnapshot();
                UpdateTelemetry(afterSnap);

                string freedStr = result.ReclaimedMb >= 1024.0
                    ? $"{result.ReclaimedGb:F2} GB"
                    : $"{result.ReclaimedMb:F0} MB";

                bool kernelSkipped = !IsAdmin && (PurgeStandby || FlushModified || PurgeFileCache || FlushSystemSets);
                string suffix = kernelSkipped ? " [Kernel vectors require Admin]" : "";

                LastPurgeText = $"Cycle #{PurgeCyclesCount}: Reclaimed {freedStr} across {result.ProcessesTrimmed} processes ({result.ElapsedMilliseconds}ms){suffix}";
                StatusMessage = $"QUANTUM COMPRESSION COMPLETE: {freedStr} RECLAIMED";

                PurgeHistory.Insert(0, $"[{result.Timestamp:HH:mm:ss}] {(isSentinelTriggered ? "Sentinel" : "Manual")} — {freedStr} ({result.ProcessesTrimmed} procs, {result.ElapsedMilliseconds}ms)");
                while (PurgeHistory.Count > 20)
                {
                    PurgeHistory.RemoveAt(PurgeHistory.Count - 1);
                }

                await Task.Delay(600);
                RefreshProcessList();
            }
            catch (Exception ex)
            {
                StatusMessage = "Purge status: " + ex.Message;
            }
            finally
            {
                IsPurging = false;
            }
        }

        public async Task QuenchProcessAsync(ProcessItem item)
        {
            if (item == null || item.IsQuenching) return;

            item.IsQuenching = true;
            QuantumAudioEngine.PlayTargetQuench();

            long reclaimedBytes = 0;
            bool success = await Task.Run(() => Win32Memory.QuenchProcess(item.Pid, out reclaimedBytes));

            if (success && reclaimedBytes > 0)
            {
                double reclaimedMb = reclaimedBytes / (1024.0 * 1024.0);
                item.Status = $"Quenched -{reclaimedMb:F0} MB";
                item.MemoryMb = Math.Max(5.0, item.MemoryMb - reclaimedMb);
                _sessionReclaimedBytes += reclaimedBytes;
                OnPropertyChanged(nameof(SessionReclaimedFormatted));
                StatusMessage = $"SURGICALLY QUENCHED {item.Name} (-{reclaimedMb:F0} MB)";
            }
            else
            {
                item.Status = "Optimized";
            }

            await Task.Delay(1200);
            item.IsQuenching = false;
        }

        public void RestartAsAdministrator()
        {
            try
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = exePath,
                        UseShellExecute = true,
                        Verb = "runas"
                    };
                    Process.Start(startInfo);
                    System.Windows.Application.Current.Shutdown();
                }
            }
            catch
            {
                // User cancelled UAC elevation prompt
            }
        }

        #endregion

        private void LoadSettings()
        {
            var settings = SettingsService.Load();
            _purgeWorkingSets = settings.PurgeWorkingSets;
            _purgeStandby = settings.PurgeStandby;
            _flushModified = settings.FlushModified;
            _purgeFileCache = settings.PurgeFileCache;
            _flushSystemSets = settings.FlushSystemSets;
            _sentinelThreshold = settings.SentinelThreshold;
            _sentinelInterval = settings.SentinelInterval;
            _sentinelEnabled = settings.SentinelEnabled;
            _isPinned = settings.IsPinned;
            QuantumAudioEngine.IsMuted = settings.IsAudioMuted;

            _excludedProcesses = settings.ExcludedProcesses ?? new List<string>();
            _excludedProcessesText = string.Join(", ", _excludedProcesses);

            if (_sentinelEnabled)
            {
                _lastSentinelPurge = DateTime.Now;
                _sentinelStatusText = $"Active: Trigger >= {_sentinelThreshold}% or every {_sentinelInterval}m";
            }
        }

        private void SaveSettings()
        {
            if (_isInitializing) return;

            SettingsService.Save(new AppSettings
            {
                PurgeWorkingSets = _purgeWorkingSets,
                PurgeStandby = _purgeStandby,
                FlushModified = _flushModified,
                PurgeFileCache = _purgeFileCache,
                FlushSystemSets = _flushSystemSets,
                SentinelEnabled = _sentinelEnabled,
                SentinelThreshold = _sentinelThreshold,
                SentinelInterval = _sentinelInterval,
                IsAudioMuted = QuantumAudioEngine.IsMuted,
                IsPinned = _isPinned,
                ExcludedProcesses = new List<string>(_excludedProcesses)
            });
        }

        public static List<string> ParseExcludedProcesses(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new List<string>();
            return text.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                       .Select(s => s.Trim())
                       .Where(s => s.Length > 0)
                       .Distinct(StringComparer.OrdinalIgnoreCase)
                       .ToList();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _telemetryTimer.Stop();
            _telemetryTimer.Tick -= OnTelemetryTick;
            GC.SuppressFinalize(this);
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
