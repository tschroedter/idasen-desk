using System.Diagnostics.CodeAnalysis ;
using System.Reactive.Concurrency ;
using Idasen.BluetoothLE.Core ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using JetBrains.Annotations ;
using Serilog ;
using Wpf.Ui.Controls ;
using Wpf.Ui.Tray.Controls ;

namespace Idasen.SystemTray.Win11.Utils ;

[ ExcludeFromCodeCoverage ]
public sealed class UiDeskManager : IUiDeskManager
{
    private readonly IDeskConnectionManager  _deskConnectionManager ;
    private readonly IDeskMovementManager    _deskMovementManager ;
    private readonly IDeskReadyManager       _deskReadyManager ;
    private readonly IHotkeyManager          _hotkeyManager ;
    private readonly ILogger                 _logger ;
    private readonly ISettingsManager        _manager ;
    private readonly IDeskNotificationManager _notificationManager ;
    private readonly DeskAutoConnectCoordinator _autoConnectCoordinator ;
    private readonly DeskHotkeyCoordinator     _hotkeyCoordinator ;

    private bool         _disposed ;
    private NotifyIcon ? _notifyIcon ;

    private CancellationToken         _token ;
    private CancellationTokenSource ? _tokenSource ;

    public UiDeskManager (
        ILogger                  logger ,
        ISettingsManager         manager ,
        IScheduler               scheduler ,
        IErrorManager            errorManager ,
        IObserveSettingsChanges  settingsChanges ,
        IHotkeyManager           hotkeyManager ,
        IDeskMovementManager     deskMovementManager ,
        IDeskConnectionManager   deskConnectionManager ,
        IDeskNotificationManager notificationManager ,
        IDeskReadyManager        deskReadyManager ,
        IUiDispatcher            uiDispatcher ,
        IAsyncDelay              asyncDelay )
    {
        Guard.ArgumentNotNull ( logger ,
                                nameof ( logger ) ) ;
        Guard.ArgumentNotNull ( manager ,
                                nameof ( manager ) ) ;
        Guard.ArgumentNotNull ( scheduler ,
                                nameof ( scheduler ) ) ;
        Guard.ArgumentNotNull ( errorManager ,
                                nameof ( errorManager ) ) ;
        Guard.ArgumentNotNull ( settingsChanges ,
                                nameof ( settingsChanges ) ) ;
        Guard.ArgumentNotNull ( hotkeyManager ,
                                nameof ( hotkeyManager ) ) ;
        Guard.ArgumentNotNull ( deskMovementManager ,
                                nameof ( deskMovementManager ) ) ;
        Guard.ArgumentNotNull ( deskConnectionManager ,
                                nameof ( deskConnectionManager ) ) ;
        Guard.ArgumentNotNull ( notificationManager ,
                                nameof ( notificationManager ) ) ;
        Guard.ArgumentNotNull ( deskReadyManager ,
                                nameof ( deskReadyManager ) ) ;
        Guard.ArgumentNotNull ( uiDispatcher ,
                                nameof ( uiDispatcher ) ) ;
        Guard.ArgumentNotNull ( asyncDelay ,
                                nameof ( asyncDelay ) ) ;

        _logger                = logger ;
        _manager               = manager ;
        _hotkeyManager         = hotkeyManager ;
        _deskMovementManager   = deskMovementManager ;
        _deskConnectionManager = deskConnectionManager ;
        _notificationManager   = notificationManager ;
        _deskReadyManager      = deskReadyManager ;
        _autoConnectCoordinator = new DeskAutoConnectCoordinator ( logger ,
                                                                   manager ,
                                                                   deskConnectionManager ,
                                                                   notificationManager ,
                                                                   hotkeyManager ,
                                                                   uiDispatcher ,
                                                                   asyncDelay ) ;
        _hotkeyCoordinator = new DeskHotkeyCoordinator ( logger ,
                                                         errorManager ,
                                                         settingsChanges ,
                                                         hotkeyManager ,
                                                         scheduler ,
                                                         uiDispatcher ,
                                                         StandAsync ,
                                                         SitAsync ,
                                                         Custom1Async ,
                                                         Custom2Async ) ;
    }

    public IObservable < StatusBarInfo > StatusBarInfoChanged => _notificationManager.StatusBarInfoChanged ;

    public bool IsInitialize => _notifyIcon is not null ;

    public void Dispose ( )
    {
        if ( _disposed )
            return ;

        _disposed = true ;

        _logger.Information ( "Disposing {TypeName}..." ,
                              nameof ( UiDeskManager ) ) ;

        // Unsubscribe from events to prevent memory leaks
        UnsubscribeEvents ( ) ;

        // Dispose managed resources
        DisposeResource ( _hotkeyCoordinator ,
                          nameof ( _hotkeyCoordinator ) ) ;
        DisposeResource ( _hotkeyManager ,
                          nameof ( _hotkeyManager ) ) ;
        CancelPendingOperations ( ) ;
        DisposeResource ( _deskReadyManager ,
                          nameof ( _deskReadyManager ) ) ;
        DisposeResource ( _notificationManager ,
                          nameof ( _notificationManager ) ) ;
        DisposeResource ( _deskConnectionManager ,
                          nameof ( _deskConnectionManager ) ) ;
        DisposeResource ( _tokenSource ,
                          nameof ( _tokenSource ) ) ;

        // Clear references
        _tokenSource             = null ;
        _token                   = CancellationToken.None ;
        _notifyIcon              = null ;

        _logger.Information ( "{TypeName} disposed successfully" ,
                              nameof ( UiDeskManager ) ) ;
    }

    public bool IsConnected => _deskConnectionManager.IsConnected ;

    public Task DisconnectAsync ( )
    {
        return _deskConnectionManager.DisconnectAsync ( ) ;
    }

    public Task StopAsync ( )
    {
        return ExecuteIfConnected ( ( ) => _deskConnectionManager.CurrentDesk?.MoveStopAsync ( ) ) ;
    }

    public Task MoveLockAsync ( )
    {
        return ExecuteIfConnected ( ( ) => _deskConnectionManager.CurrentDesk?.MoveLockAsync ( ) ) ;
    }

    public Task MoveUnlockAsync ( )
    {
        return ExecuteIfConnected ( ( ) => _deskConnectionManager.CurrentDesk?.MoveUnlockAsync ( ) ) ;
    }

    public Task HideAsync ( )
    {
        if ( Application.Current.MainWindow is not null )
            Application.Current.MainWindow.Visibility = Visibility.Hidden ;

        return Task.CompletedTask ;
    }

    public Task ExitAsync ( )
    {
        try
        {
            Application.Current.Shutdown ( ) ;
        }
        catch ( Exception e )
        {
            _logger.Error ( e ,
                            "Failed to shutdown application" ) ;
        }

        return Task.CompletedTask ;
    }

    public UiDeskManager Initialize ( NotifyIcon notifyIcon )
    {
        Guard.ArgumentNotNull ( notifyIcon ,
                                nameof ( notifyIcon ) ) ;

        _notifyIcon = notifyIcon ;

        _logger.Debug ( "UI Desk Manager Initializing..." ) ;

        _deskReadyManager.Initialize ( notifyIcon ) ;

        _tokenSource =
            new CancellationTokenSource ( TimeSpan.FromSeconds ( AppConfiguration.Timeouts.InitializationSeconds ) ) ;
        _token = _tokenSource.Token ;

        // Configure desk accessor for movement manager
        if ( _deskMovementManager is DeskMovementManager movementManager )
            movementManager.SetDeskAccessor ( ( ) => _deskConnectionManager.CurrentDesk ) ;

        // Subscribe to connection manager events
        _deskConnectionManager.DeskReady += OnDeskReady ;
        _hotkeyCoordinator.Initialize ( ) ;

        // Do not register hotkeys here because persisted settings may not have been
        // loaded yet during startup. Hotkey registration must happen after the
        // settings load has completed so we do not apply default registrations for
        // users who have disabled global hotkeys in Settings.json.
        _logger.Debug ( "Deferring global hotkey registration until persisted settings are loaded" ) ;

        // Initialize notification manager
        _notificationManager.Initialize ( notifyIcon ,
                                          _token ) ;

        // Start auto-connect in background (fire-and-forget with error handling)
        StartAutoConnectInBackground ( ) ;

        return this ;
    }

    public async Task StandAsync ( )
    {
        if ( ! _deskMovementManager.IsDeskAvailable ( ) )
            return ;

        var heightInCm = _manager.CurrentSettings.HeightSettings.StandingHeightInCm ;
        await _deskMovementManager.MoveToHeightAsync ( heightInCm ,
                                                       nameof ( StandAsync ) ) ;
    }

    public async Task SitAsync ( )
    {
        if ( ! _deskMovementManager.IsDeskAvailable ( ) )
            return ;

        var heightInCm = _manager.CurrentSettings.HeightSettings.SeatingHeightInCm ;
        await _deskMovementManager.MoveToHeightAsync ( heightInCm ,
                                                       nameof ( SitAsync ) ) ;
    }

    public async Task Custom1Async ( )
    {
        if ( ! _deskMovementManager.IsDeskAvailable ( ) )
            return ;

        var heightInCm = _manager.CurrentSettings.HeightSettings.Custom1HeightInCm ;
        await _deskMovementManager.MoveToHeightAsync ( heightInCm ,
                                                       nameof ( Custom1Async ) ) ;
    }

    public async Task Custom2Async ( )
    {
        if ( ! _deskMovementManager.IsDeskAvailable ( ) )
            return ;

        var heightInCm = _manager.CurrentSettings.HeightSettings.Custom2HeightInCm ;
        await _deskMovementManager.MoveToHeightAsync ( heightInCm ,
                                                       nameof ( Custom2Async ) ) ;
    }

    public async Task AutoConnectAsync ( )
    {
        _logger.Debug ( "Auto connecting..." ) ;

        try
        {
            CheckIfInitialized ( ) ;

            if ( _tokenSource == null ||
                 _tokenSource.IsCancellationRequested )
            {
                _tokenSource =
                    new CancellationTokenSource ( TimeSpan.FromSeconds ( AppConfiguration.Timeouts
                                                                                         .InitializationSeconds ) ) ;
                _token = _tokenSource.Token ;
            }

            await _autoConnectCoordinator.RunAsync ( _token ).ConfigureAwait ( false ) ;
        }
        catch ( TaskCanceledException e )
        {
            _logger.Warning ( e ,
                              "Auto connect was canceled" ) ;
        }
        catch ( Exception e )
        {
            _logger.Error ( e ,
                            "Failed to auto connect to desk" ) ;
        }
    }

    private void UnsubscribeEvents ( )
    {
        try
        {
            _deskConnectionManager.DeskReady -= OnDeskReady ;
        }
        catch ( Exception ex )
        {
            _logger.Warning ( ex ,
                              "Failed to unsubscribe from events during disposal" ) ;
        }
    }

    private void CancelPendingOperations ( )
    {
        try
        {
            _tokenSource?.Cancel ( ) ;
        }
        catch ( Exception ex )
        {
            _logger.Warning ( ex ,
                              "Failed to cancel pending operations during disposal" ) ;
        }
    }

    private void DisposeResource ( IDisposable ? resource , string resourceName )
    {
        if ( resource == null )
            return ;

        try
        {
            resource.Dispose ( ) ;
        }
        catch ( Exception ex )
        {
            _logger.Warning ( ex ,
                              "Failed to dispose {ResourceName}" ,
                              resourceName ) ;
        }
    }

    internal IDesk ? GetDesk ( )
    {
        return _deskConnectionManager.CurrentDesk ;
    }

    private void StartAutoConnectInBackground ( )
    {
        Task.Run ( async ( ) =>
                   {
                       try
                       {
                           await AutoConnectAsync ( ) ;
                       }
                       catch ( Exception e )
                       {
                           _logger.Error ( e ,
                                           "Unhandled exception in background auto-connect task" ) ;
                       }
                   } ,
                   _token ) ;
    }

    // Helper to run an action only when connected
    private Task ExecuteIfConnected ( Action action )
    {
        if ( ! _deskConnectionManager.IsConnected )
            return Task.CompletedTask ;

        try
        {
            action ( ) ;
        }
        catch ( Exception e )
        {
            _logger.Error ( e ,
                            "Action failed while connected" ) ;
        }

        return Task.CompletedTask ;
    }

    private void OnDeskReady ( object ? sender , IDesk desk )
    {
        _deskReadyManager.OnDeskReady ( desk ) ;
    }

    private void CheckIfInitialized ( )
    {
        if ( ! IsInitialize )
            throw new InvalidOperationException ( "Initialize needs to be called first!" ) ;
    }
}
