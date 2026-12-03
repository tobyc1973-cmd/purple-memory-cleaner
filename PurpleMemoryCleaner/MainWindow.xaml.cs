using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PurpleMemoryCleaner.Audio;
using PurpleMemoryCleaner.Models;
using PurpleMemoryCleaner.Simulation;
using PurpleMemoryCleaner.ViewModels;
using MessageBox = System.Windows.MessageBox;
using Button = System.Windows.Controls.Button;
using RadioButton = System.Windows.Controls.RadioButton;

namespace PurpleMemoryCleaner
{
    public partial class MainWindow : Window
    {
        private readonly QuantumCleanerViewModel _viewModel;
        private System.Windows.Forms.NotifyIcon? _notifyIcon;
        private bool _isPinned = false;

        private static readonly SolidColorBrush PinnedButtonBgBrush = CreatePinnedBrush();

        private static SolidColorBrush CreatePinnedBrush()
        {
            var b = new SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 26, 122));
            b.Freeze();
            return b;
        }

        public MainWindow()
        {
            InitializeComponent();

            _viewModel = new QuantumCleanerViewModel();
            DataContext = _viewModel;

            _isPinned = _viewModel.IsPinned;
            Topmost = _isPinned;
            ApplyPinVisualState();
            SyncSentinelRadioButtons();

            App.RestoreRequested += OnAppRestoreRequested;

            // Wire particle animation events
            _viewModel.OnPurgeInitiated += OnViewModelPurgeInitiated;
            _viewModel.OnPurgeFinished += OnViewModelPurgeFinished;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;

            InitializeTrayIcon();

            StateChanged += (s, e) =>
            {
                bool isHiddenOrMinimized = (WindowState == WindowState.Minimized || Visibility != Visibility.Visible);
                if (ParticleHost != null)
                {
                    ParticleHost.IsPaused = isHiddenOrMinimized;
                }
                UpdateMatrixPollingState();
            };

            IsVisibleChanged += (s, e) =>
            {
                bool isHiddenOrMinimized = (!IsVisible || WindowState == WindowState.Minimized);
                if (ParticleHost != null)
                {
                    ParticleHost.IsPaused = isHiddenOrMinimized;
                }
                UpdateMatrixPollingState();
            };
        }

        private void InitializeTrayIcon()
        {
            try
            {
                _notifyIcon = new System.Windows.Forms.NotifyIcon();
                
                // Load icon from app path or fallback
                string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(iconPath))
                {
                    _notifyIcon.Icon = new Icon(iconPath);
                }
                else
                {
                    _notifyIcon.Icon = SystemIcons.Application;
                }

                _notifyIcon.Text = "Purple Memory Cleaner v1.0.4";
                _notifyIcon.Visible = true;
                _notifyIcon.DoubleClick += (s, e) => ShowAndRestore();

                // Context Menu
                var contextMenu = new System.Windows.Forms.ContextMenuStrip();
                contextMenu.Items.Add("🌌 Open HUD", null, (s, e) => ShowAndRestore());
                contextMenu.Items.Add("⚡ Quick Purge", null, async (s, e) => await _viewModel.RunFullPurgeAsync());
                contextMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                contextMenu.Items.Add("❌ Exit", null, (s, e) => ForceClose());
                _notifyIcon.ContextMenuStrip = contextMenu;
            }
            catch
            {
                // System tray initialization fallback
            }
        }

        private void ShowAndRestore()
        {
            Show();
            WindowState = WindowState.Normal;
            if (ParticleHost != null) ParticleHost.IsPaused = false;
            Activate();
        }

        private void OnViewModelPurgeInitiated()
        {
            Dispatcher.Invoke(() => ParticleHost.TriggerPurgeAnimation());
        }

        private void OnViewModelPurgeFinished()
        {
            Dispatcher.Invoke(() => ParticleHost.TriggerShockwave());
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(QuantumCleanerViewModel.RamLoadPercent))
            {
                void UpdateUi()
                {
                    ParticleHost.MemoryLoadFactor = Math.Clamp(_viewModel.RamLoadPercent / 100.0, 0.05, 1.0);
                    if (_notifyIcon != null)
                    {
                        string status = $"Purple Memory Cleaner: {_viewModel.RamLoadPercent:F0}% RAM used";
                        if (status.Length >= 64) status = status.Substring(0, 63);
                        _notifyIcon.Text = status;
                    }
                }

                if (Dispatcher.CheckAccess())
                {
                    UpdateUi();
                }
                else
                {
                    Dispatcher.Invoke(UpdateUi);
                }
            }
        }

        private void ForceClose()
        {
            _viewModel.OnPurgeInitiated -= OnViewModelPurgeInitiated;
            _viewModel.OnPurgeFinished -= OnViewModelPurgeFinished;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Dispose();

            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }
            System.Windows.Application.Current.Shutdown();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void ElevationBadge_Click(object sender, RoutedEventArgs e)
        {
            QuantumAudioEngine.PlayButtonClick();
            if (!_viewModel.IsAdmin)
            {
                var prompt = MessageBox.Show(
                    "Purple Memory Cleaner is currently running in Standard User Mode.\n\n" +
                    "To unlock Kernel-Level Standby Cache Reclamation and System File Cache Purging, Administrator privileges are required.\n\n" +
                    "Would you like to restart as Administrator now?",
                    "Elevate to Kernel Mode",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (prompt == MessageBoxResult.Yes)
                {
                    _viewModel.RestartAsAdministrator();
                }
            }
        }

        private void SoundToggle_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.IsAudioMuted = !_viewModel.IsAudioMuted;
            QuantumAudioEngine.PlayButtonClick();
        }

        private void OnAppRestoreRequested()
        {
            Dispatcher.Invoke(ShowAndRestore);
        }

        private void ApplyPinVisualState()
        {
            if (_isPinned)
            {
                PinButton.Background = PinnedButtonBgBrush;
                PinButton.Foreground = System.Windows.Media.Brushes.White;
            }
            else
            {
                PinButton.Background = System.Windows.Media.Brushes.Transparent;
                PinButton.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondary");
            }
        }

        private void SyncSentinelRadioButtons()
        {
            switch (_viewModel.SentinelThreshold)
            {
                case 75: Threshold75.IsChecked = true; break;
                case 85: Threshold85.IsChecked = true; break;
                case 90: Threshold90.IsChecked = true; break;
                default: Threshold80.IsChecked = true; break;
            }

            switch (_viewModel.SentinelInterval)
            {
                case 15: Interval15.IsChecked = true; break;
                case 60: Interval60.IsChecked = true; break;
                default: Interval30.IsChecked = true; break;
            }
        }

        private void PinToggle_Click(object sender, RoutedEventArgs e)
        {
            QuantumAudioEngine.PlayButtonClick();
            _isPinned = !_isPinned;
            Topmost = _isPinned;
            _viewModel.IsPinned = _isPinned;
            ApplyPinVisualState();
        }

        private void TrayMinimize_Click(object sender, RoutedEventArgs e)
        {
            QuantumAudioEngine.PlayButtonClick();
            if (ParticleHost != null) ParticleHost.IsPaused = true;
            Hide();
            if (_notifyIcon != null)
            {
                string trayTip = _viewModel.SentinelEnabled
                    ? "Running quietly in system tray. Sentinel active."
                    : "Running quietly in system tray.";
                _notifyIcon.ShowBalloonTip(2000, "Purple Memory Cleaner", trayTip, System.Windows.Forms.ToolTipIcon.Info);
            }
        }

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            QuantumAudioEngine.PlayButtonClick();
            if (ParticleHost != null) ParticleHost.IsPaused = true;
            WindowState = WindowState.Minimized;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            QuantumAudioEngine.PlayButtonClick();
            ForceClose();
        }

        private async void PurgeButton_Click(object sender, RoutedEventArgs e)
        {
            await _viewModel.RunFullPurgeAsync();
        }

        private async void QuenchProcess_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is ProcessItem item)
            {
                await _viewModel.QuenchProcessAsync(item);
            }
        }

        private async void GamingPreset_Click(object sender, RoutedEventArgs e)
        {
            QuantumAudioEngine.PlayButtonClick();
            _viewModel.PurgeWorkingSets = true;
            _viewModel.PurgeStandby = true;
            _viewModel.FlushModified = true;
            _viewModel.PurgeFileCache = true;
            _viewModel.FlushSystemSets = true;
            await _viewModel.RunFullPurgeAsync();
        }

        private void RefreshProcessBtn_Click(object sender, RoutedEventArgs e)
        {
            QuantumAudioEngine.PlayButtonClick();
            _viewModel.RefreshProcessList();
        }

        private void UpdateMatrixPollingState()
        {
            if (_viewModel == null || TabMatrix == null) return;
            _viewModel.IsProcessMatrixActive = (TabMatrix.IsChecked == true)
                && IsVisible
                && WindowState != WindowState.Minimized;
        }

        private void GraphContainer_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            _viewModel?.UpdateGraphDimensions(e.NewSize.Width, e.NewSize.Height);
        }

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (ViewHud == null || ViewMatrix == null || ViewSentinel == null) return;

            if (IsLoaded)
            {
                QuantumAudioEngine.PlayButtonClick();
            }

            if (TabHud.IsChecked == true)
            {
                ViewHud.Visibility = Visibility.Visible;
                ViewMatrix.Visibility = Visibility.Collapsed;
                ViewSentinel.Visibility = Visibility.Collapsed;
            }
            else if (TabMatrix.IsChecked == true)
            {
                ViewHud.Visibility = Visibility.Collapsed;
                ViewMatrix.Visibility = Visibility.Visible;
                ViewSentinel.Visibility = Visibility.Collapsed;
                _viewModel.RefreshProcessList();
            }
            else if (TabSentinel.IsChecked == true)
            {
                ViewHud.Visibility = Visibility.Collapsed;
                ViewMatrix.Visibility = Visibility.Collapsed;
                ViewSentinel.Visibility = Visibility.Visible;
            }

            UpdateMatrixPollingState();
        }

        private void Threshold_Checked(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;
            if (sender is RadioButton rb && rb.Tag != null && int.TryParse(rb.Tag.ToString(), out int val))
            {
                _viewModel.SentinelThreshold = val;
                if (IsLoaded)
                {
                    QuantumAudioEngine.PlayButtonClick();
                }
            }
        }

        private void Interval_Checked(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;
            if (sender is RadioButton rb && rb.Tag != null && int.TryParse(rb.Tag.ToString(), out int val))
            {
                _viewModel.SentinelInterval = val;
                if (IsLoaded)
                {
                    QuantumAudioEngine.PlayButtonClick();
                }
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            App.RestoreRequested -= OnAppRestoreRequested;
            _viewModel.OnPurgeInitiated -= OnViewModelPurgeInitiated;
            _viewModel.OnPurgeFinished -= OnViewModelPurgeFinished;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Dispose();

            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }
            base.OnClosing(e);
        }
    }
}
