using Windows.Devices.Bluetooth ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class DeskStaleConnectionRecovery (
    ILogger logger ,
    IBluetoothConnectionMonitor connectionMonitor ,
    Func < BluetoothConnectionStatus ? > connectionStatus ,
    Action disposeStaleDesk ,
    Action raiseDisconnected ,
    Func < Task > reconnect ,
    IErrorManager errorManager )
{
    private          int                                  _recoveryInProgress ;

    public void OnStaleConnectionDetected ( object ? sender ,
                                            EventArgs e )
    {
        if ( connectionStatus ( ) == BluetoothConnectionStatus.Connected )
        {
            logger.Debug ( "Desk is still connected via Bluetooth. Restarting connection monitoring." ) ;
            connectionMonitor.StartMonitoring ( ) ;
            return ;
        }

        if ( Interlocked.CompareExchange ( ref _recoveryInProgress ,
                                           1 ,
                                           0 ) != 0 )
        {
            logger.Debug ( "Stale connection event ignored - reconnection already in progress" ) ;
            return ;
        }

        logger.Warning ( "Stale connection detected - initiating automatic reconnection..." ) ;

        _ = Task.Run ( RecoverAsync ) ;
    }

    private async Task RecoverAsync ( )
    {
        try
        {
            try
            {
                disposeStaleDesk ( ) ;
            }
            catch ( Exception ex )
            {
                logger.Warning ( ex ,
                                  "Error disposing stale desk connection" ) ;
            }

            raiseDisconnected ( ) ;

            logger.Information ( "Attempting automatic reconnection after stale connection..." ) ;
            await reconnect ( ).ConfigureAwait ( false ) ;
        }
        catch ( Exception ex )
        {
            logger.Error ( ex ,
                            "Failed to reconnect after stale connection detection" ) ;
            errorManager.PublishForMessage ( "Failed to reconnect - connection was stale" ) ;
        }
        finally
        {
            Volatile.Write ( ref _recoveryInProgress ,
                             0 ) ;
        }
    }
}
