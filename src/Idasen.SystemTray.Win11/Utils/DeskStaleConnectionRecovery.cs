using Windows.Devices.Bluetooth ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class DeskStaleConnectionRecovery
{
    private readonly IBluetoothConnectionMonitor          _connectionMonitor ;
    private readonly Func < BluetoothConnectionStatus ? > _connectionStatus ;
    private readonly Action                               _disposeStaleDesk ;
    private readonly IErrorManager                        _errorManager ;
    private readonly ILogger                              _logger ;
    private readonly Action                               _raiseDisconnected ;
    private readonly Func < Task >                        _reconnect ;
    private          int                                  _recoveryInProgress ;

    public DeskStaleConnectionRecovery ( ILogger logger ,
                                         IBluetoothConnectionMonitor connectionMonitor ,
                                         Func < BluetoothConnectionStatus ? > connectionStatus ,
                                         Action disposeStaleDesk ,
                                         Action raiseDisconnected ,
                                         Func < Task > reconnect ,
                                         IErrorManager errorManager )
    {
        _logger            = logger ;
        _connectionMonitor = connectionMonitor ;
        _connectionStatus  = connectionStatus ;
        _disposeStaleDesk  = disposeStaleDesk ;
        _raiseDisconnected = raiseDisconnected ;
        _reconnect         = reconnect ;
        _errorManager      = errorManager ;
    }

    public void OnStaleConnectionDetected ( object ? sender ,
                                            EventArgs e )
    {
        if ( _connectionStatus ( ) == BluetoothConnectionStatus.Connected )
        {
            _logger.Debug ( "Desk is still connected via Bluetooth. Restarting connection monitoring." ) ;
            _connectionMonitor.StartMonitoring ( ) ;
            return ;
        }

        if ( Interlocked.CompareExchange ( ref _recoveryInProgress ,
                                           1 ,
                                           0 ) != 0 )
        {
            _logger.Debug ( "Stale connection event ignored - reconnection already in progress" ) ;
            return ;
        }

        _logger.Warning ( "Stale connection detected - initiating automatic reconnection..." ) ;

        _ = Task.Run ( RecoverAsync ) ;
    }

    private async Task RecoverAsync ( )
    {
        try
        {
            try
            {
                _disposeStaleDesk ( ) ;
            }
            catch ( Exception ex )
            {
                _logger.Warning ( ex ,
                                  "Error disposing stale desk connection" ) ;
            }

            _raiseDisconnected ( ) ;

            _logger.Information ( "Attempting automatic reconnection after stale connection..." ) ;
            await _reconnect ( ).ConfigureAwait ( false ) ;
        }
        catch ( Exception ex )
        {
            _logger.Error ( ex ,
                            "Failed to reconnect after stale connection detection" ) ;
            _errorManager.PublishForMessage ( "Failed to reconnect - connection was stale" ) ;
        }
        finally
        {
            Volatile.Write ( ref _recoveryInProgress ,
                             0 ) ;
        }
    }
}
