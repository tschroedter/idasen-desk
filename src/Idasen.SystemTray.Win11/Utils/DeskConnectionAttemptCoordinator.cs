using Windows.Devices.Bluetooth ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class DeskConnectionAttemptCoordinator (
    ILogger logger ,
    ISettingsManager settingsManager ,
    Func < IDeskProvider > providerFactory ,
    IBluetoothReconnectStrategy reconnectStrategy ,
    Func < string ? > currentDeskName )
{
    private          IDeskProvider ?             _deskProvider ;

    public BluetoothConnectionStatus ? ConnectionStatus => _deskProvider?.ConnectionStatus ;

    public async Task < bool > ConnectAsync ( Action < IDesk > onConnected ,
                                              CancellationToken cancellationToken )
    {
        ArgumentNullException.ThrowIfNull ( onConnected ) ;

        return await reconnectStrategy.ConnectWithRetryAsync (
                                                               async token =>
                                                               {
                                                                   try
                                                                   {
                                                                       logger
                                                                          .Debug ( "Attempting connection to desk..." ) ;

                                                                       _deskProvider?.Dispose ( ) ;
                                                                       _deskProvider = providerFactory ( ) ;
                                                                       var deviceSettings = settingsManager
                                                                                           .CurrentSettings
                                                                                           .DeviceSettings ;
                                                                       _deskProvider.Initialize ( deviceSettings
                                                                                                     .DeviceName ,
                                                                                                  deviceSettings
                                                                                                     .DeviceAddress ,
                                                                                                  deviceSettings
                                                                                                     .DeviceMonitoringTimeout ) ;

                                                                       logger
                                                                          .Debug ( "[{DeviceName}] Trying to connect to Idasen Desk..." ,
                                                                                   deviceSettings.DeviceName ) ;

                                                                       var (isSuccess , desk) =
                                                                           await _deskProvider.TryGetDesk ( token )
                                                                                              .ConfigureAwait ( false ) ;
                                                                       if ( isSuccess && desk is not null )
                                                                       {
                                                                           onConnected ( desk ) ;
                                                                           return true ;
                                                                       }

                                                                       logger
                                                                          .Warning ( "Connection attempt failed - desk not found or unavailable" ) ;
                                                                       return false ;
                                                                   }
                                                                   catch ( Exception e )
                                                                   {
                                                                       var deviceName = currentDeskName ( ) ??
                                                                                        settingsManager.CurrentSettings
                                                                                                        .DeviceSettings
                                                                                                        .DeviceName ;
                                                                       logger.Warning ( e ,
                                                                                         "[{DeviceName}] Connection attempt failed with exception" ,
                                                                                         deviceName ) ;
                                                                       return false ;
                                                                   }
                                                               } ,
                                                               cancellationToken ).ConfigureAwait ( false ) ;
    }

    public void DisposeProvider ( )
    {
        _deskProvider?.Dispose ( ) ;
        _deskProvider = null ;
    }
}
