using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class DeskConnectionManager : IDeskConnectionManager
{
    private readonly IErrorManager                    _errorManager ;
    private readonly ILogger                          _logger ;
    private readonly ISettingsManager                 _settingsManager ;
    private readonly DeskConnectionAttemptCoordinator _connectionAttempts ;
    private readonly DeskStaleConnectionRecovery     _staleConnectionRecovery ;
    private          bool                             _disposed ;

    public DeskConnectionManager (
        ILogger logger ,
        ISettingsManager settingsManager ,
        Func < IDeskProvider > providerFactory ,
        IBluetoothReconnectStrategy reconnectStrategy ,
        IErrorManager errorManager ,
        IBluetoothConnectionMonitor connectionMonitor )
    {
        ArgumentNullException.ThrowIfNull ( logger ) ;
        ArgumentNullException.ThrowIfNull ( settingsManager ) ;
        ArgumentNullException.ThrowIfNull ( providerFactory ) ;
        ArgumentNullException.ThrowIfNull ( reconnectStrategy ) ;
        ArgumentNullException.ThrowIfNull ( errorManager ) ;
        ArgumentNullException.ThrowIfNull ( connectionMonitor ) ;

        _logger            = logger ;
        _settingsManager   = settingsManager ;
        _errorManager      = errorManager ;
        ConnectionMonitor  = connectionMonitor ;
        _connectionAttempts = new DeskConnectionAttemptCoordinator ( logger ,
                                                                    settingsManager ,
                                                                    providerFactory ,
                                                                    reconnectStrategy ,
                                                                    ( ) => CurrentDesk?.DeviceName ) ;
        _staleConnectionRecovery = new DeskStaleConnectionRecovery ( logger ,
                                                                      connectionMonitor ,
                                                                      ( ) => _connectionAttempts.ConnectionStatus ,
                                                                      DisposeDesk ,
                                                                      ( ) => Disconnected?.Invoke ( this ,
                                                                                                    EventArgs.Empty ) ,
                                                                      ( ) => ConnectAsync ( CancellationToken.None ) ,
                                                                      errorManager ) ;

        ConnectionMonitor.StaleConnectionDetected += OnStaleConnectionDetected ;
    }

    public bool IsConnected => CurrentDesk is not null ;

    public IDesk ? CurrentDesk { get ; private set ; }

    public IBluetoothConnectionMonitor ConnectionMonitor { get ; }

    public event EventHandler ?           Connected ;
    public event EventHandler ?           Disconnected ;
    public event EventHandler < IDesk > ? DeskReady ;

    public async Task ConnectAsync ( CancellationToken cancellationToken )
    {
        try
        {
            _logger.Debug ( "Initiating Bluetooth connection with automatic retry..." ) ;

            var success = await _connectionAttempts.ConnectAsync ( HandleConnectionSuccessful ,
                                                                    cancellationToken ).ConfigureAwait ( false ) ;
            if ( ! success ) HandleConnectionFailed ( ) ;
        }
        catch ( Exception e )
        {
            var deviceName = CurrentDesk?.DeviceName ?? "Unknown" ;
            _logger.Error ( e ,
                            "[{DeviceName}] Fatal error during connection sequence" ,
                            deviceName ) ;
            HandleConnectionFailed ( ) ;
        }
    }

    public Task DisconnectAsync ( )
    {
        if ( ! IsConnected )
            return Task.CompletedTask ;

        try
        {
            _logger.Debug ( "[{DeviceName}] Trying to disconnect from Idasen Desk..." ,
                            CurrentDesk?.DeviceName ) ;

            // Stop connection monitoring when intentionally disconnecting
            ConnectionMonitor.StopMonitoring ( ) ;

            DisposeDesk ( ) ;

            _logger.Debug ( "...disconnected from Idasen Desk" ) ;

            Disconnected?.Invoke ( this ,
                                   EventArgs.Empty ) ;
        }
        catch ( Exception e )
        {
            _logger.Error ( e ,
                            "Failed to disconnect" ) ;
            HandleConnectionFailed ( ) ;
        }

        return Task.CompletedTask ;
    }

    public void Dispose ( )
    {
        if ( _disposed )
            return ;

        _disposed = true ;

        _logger.Information ( "Disposing {TypeName}..." ,
                              nameof ( DeskConnectionManager ) ) ;

        try
        {
            // Unsubscribe from connection monitor events
            ConnectionMonitor.StaleConnectionDetected -= OnStaleConnectionDetected ;
            ConnectionMonitor.Dispose ( ) ;
        }
        catch ( Exception ex )
        {
            _logger.Warning ( ex ,
                              "Failed to dispose connection monitor" ) ;
        }

        try
        {
            DisposeDesk ( ) ;
        }
        catch ( Exception ex )
        {
            _logger.Warning ( ex ,
                              "Failed to dispose desk during {TypeName} disposal" ,
                              nameof ( DeskConnectionManager ) ) ;
        }
    }

    private void HandleConnectionSuccessful ( IDesk desk )
    {
        _logger.Information ( "[{DeviceName}] Connected with address {BluetoothAddress}" ,
                              desk.DeviceName ,
                              desk.BluetoothAddress ) ;

        CurrentDesk = desk ;

        // Start connection monitoring after successful connection
        ConnectionMonitor.StartMonitoring ( ) ;

        Connected?.Invoke ( this ,
                            EventArgs.Empty ) ;
        DeskReady?.Invoke ( this ,
                            desk ) ;

        // Apply device lock if configured (fire-and-forget with logging)
        if ( _settingsManager.CurrentSettings.DeviceSettings.DeviceLocked )
        {
            _logger.Information ( "Locking desk movement" ) ;
            ApplyDeviceLockInBackground ( desk ) ;
        }
    }

    private void ApplyDeviceLockInBackground ( IDesk desk )
    {
        Task.Run ( async ( ) =>
                   {
                       try
                       {
                           await desk.MoveLockAsync ( ) ;
                           _logger.Debug ( "Device lock applied successfully" ) ;
                       }
                       catch ( Exception e )
                       {
                           _logger.Error ( e ,
                                           "Failed to apply device lock" ) ;
                       }
                   } ) ;
    }

    private void HandleConnectionFailed ( )
    {
        _logger.Debug ( "Connection failed..." ) ;

        // Disconnect in background with error handling
        Task.Run ( async ( ) =>
                   {
                       try
                       {
                           await DisconnectAsync ( ) ;
                       }
                       catch ( Exception e )
                       {
                           _logger.Error ( e ,
                                           "Error during disconnect after connection failure" ) ;
                       }
                   } ) ;

        _errorManager.PublishForMessage ( "Failed to connect" ) ;
    }

    private void DisposeDesk ( )
    {
        _logger.Debug ( "[{DeskName}] Disposing desk" ,
                        CurrentDesk?.Name ) ;

        CurrentDesk?.Dispose ( ) ;
        _connectionAttempts.DisposeProvider ( ) ;

        CurrentDesk = null ;
    }

    private void OnStaleConnectionDetected ( object ? sender ,
                                             EventArgs e )
    {
        _staleConnectionRecovery.OnStaleConnectionDetected ( sender ,
                                                             e ) ;
    }
}
