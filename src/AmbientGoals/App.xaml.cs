using System.Security.Principal;
using System.Windows;

namespace AmbientGoals;

public partial class App : System.Windows.Application
{
    private MainWindow? _mainWindow;
    private Mutex? _instanceMutex;
    private EventWaitHandle? _activationEvent;
    private RegisteredWaitHandle? _activationRegistration;
    private bool _ownsInstanceMutex;
    private volatile bool _isExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!TryBecomePrimaryInstance())
        {
            Shutdown();
            return;
        }

        _mainWindow = new MainWindow();
        _mainWindow.Show();
        _activationRegistration = ThreadPool.RegisterWaitForSingleObject(
            _activationEvent!,
            ActivationRequested,
            null,
            Timeout.Infinite,
            false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _isExiting = true;
        _mainWindow?.Dispose();
        DisposeSingleInstanceResources();
        base.OnExit(e);
    }

    private bool TryBecomePrimaryInstance()
    {
        var instanceName = GetInstanceName();
        _activationEvent = new EventWaitHandle(
            false,
            EventResetMode.AutoReset,
            $@"Local\{instanceName}.Activate");
        _instanceMutex = new Mutex(false, $@"Local\{instanceName}.Mutex");

        if (TryAcquireInstanceMutex(TimeSpan.Zero))
        {
            return true;
        }

        _activationEvent.Set();

        // If the current instance is already exiting, take over instead of
        // allowing both launches to disappear during the handoff.
        return TryAcquireInstanceMutex(TimeSpan.FromMilliseconds(500));
    }

    private bool TryAcquireInstanceMutex(TimeSpan timeout)
    {
        try
        {
            _ownsInstanceMutex = _instanceMutex!.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            _ownsInstanceMutex = true;
        }

        return _ownsInstanceMutex;
    }

    private void ActivationRequested(object? state, bool timedOut)
    {
        if (timedOut || _isExiting)
        {
            return;
        }

        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        try
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_isExiting)
                {
                    _mainWindow?.ShowAndActivate();
                }
            }));
        }
        catch (InvalidOperationException)
        {
            // The dispatcher completed shutdown between the checks above.
        }
    }

    private void DisposeSingleInstanceResources()
    {
        _activationRegistration?.Unregister(null);
        _activationRegistration = null;

        _activationEvent?.Dispose();
        _activationEvent = null;

        if (_ownsInstanceMutex)
        {
            _instanceMutex?.ReleaseMutex();
            _ownsInstanceMutex = false;
        }

        _instanceMutex?.Dispose();
        _instanceMutex = null;
    }

    private static string GetInstanceName()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var userIdentifier = identity.User?.Value ?? Environment.UserName;
        userIdentifier = userIdentifier.Replace('\\', '_').Replace('/', '_');
        return $"AmbientGoals.{userIdentifier}";
    }
}
