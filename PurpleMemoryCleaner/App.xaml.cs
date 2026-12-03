using System;
using System.Threading;
using System.Windows;

namespace PurpleMemoryCleaner;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private static Mutex? _singleInstanceMutex;
    private static bool _ownsMutex;
    private static EventWaitHandle? _restoreEvent;
    private static RegisteredWaitHandle? _restoreWaitHandle;

    public static event Action? RestoreRequested;

    protected override void OnStartup(StartupEventArgs e)
    {
        const string mutexName = @"Global\PurpleMemoryCleaner_SingleInstance_Mutex_2026";
        const string restoreEventName = @"Local\PurpleMemoryCleaner_Restore_Event_2026";

        _singleInstanceMutex = new Mutex(true, mutexName, out bool createdNew);
        _ownsMutex = createdNew;

        if (!createdNew)
        {
            bool signaled = false;
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(restoreEventName);
                existingEvent.Set();
                signaled = true;
            }
            catch { }

            if (!signaled)
            {
                System.Windows.MessageBox.Show(
                    "An instance of Purple Memory Cleaner is already active and running in the background or system tray.",
                    "Purple Memory Cleaner",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            Shutdown();
            return;
        }

        try
        {
            _restoreEvent = new EventWaitHandle(false, EventResetMode.AutoReset, restoreEventName);
            _restoreWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _restoreEvent,
                (_, _) => RestoreRequested?.Invoke(),
                null,
                Timeout.Infinite,
                false);
        }
        catch { }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _restoreWaitHandle?.Unregister(null);
        _restoreWaitHandle = null;
        _restoreEvent?.Dispose();
        _restoreEvent = null;

        if (_singleInstanceMutex != null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _singleInstanceMutex.ReleaseMutex();
                }
                catch { }
            }
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            _ownsMutex = false;
        }
        base.OnExit(e);
    }
}
