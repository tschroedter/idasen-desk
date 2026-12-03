using Windows.Devices.Bluetooth ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class DeskConnectionAttemptCoordinator
{
    private readonly Func < string ? >           _currentDeskName ;
    private readonly ILogger                     _logger ;
    private readonly Func < IDeskProvider >      _providerFactory ;
    private readonly IBluetoothReconnectStrategy _reconnectStrategy ;
    private readonly ISettingsManager            _settingsManager ;
    private          IDeskProvider ?             _deskProvider ;

    public DeskConnectionAttemptCoordinator ( ILogger logger ,
                                              ISettingsManager settingsManager ,
                                              Func < IDeskProvider > providerFactory ,
                                              IBluetoothReconnectStrategy reconnectStrategy ,
                                              Func < string ? > currentDeskName )
    {
        _logger            = logger ;
        _settingsManager   = settingsManager ;
        _providerFactory   = providerFactory ;
        _reconnectStrategy = reconnectStrategy ;
        _currentDeskName   = currentDeskName ;
    }

    public BluetoothConnectionStatus ? ConnectionStatus => _deskProvider?.ConnectionStatus ;

    public async Task < bool > ConnectAsync ( Action < IDesk > onConnected ,
                                              CancellationToken cancellationToken )
    {
        ArgumentNullException.ThrowIfNull ( onConnected ) ;

        return await _reconnectStrategy.ConnectWithRetryAsync (
                                                               async token =>
                                                               {
                                                                   try
                                                                   {
                                                                       _logger
                                                                          .Debug ( "Attempting connection to desk..." ) ;

                                                                       _deskProvider?.Dispose ( ) ;
                                                                       _deskProvider = _providerFactory ( ) ;
                                                                       var deviceSettings = _settingsManager
                                                                                           .CurrentSettings
                                                                                           .DeviceSettings ;
                                                                       _deskProvider.Initialize ( deviceSettings
                                                                                                     .DeviceName ,
                                                                                                  deviceSettings
                                                                                                     .DeviceAddress ,
                                                                                                  deviceSettings
                                                                                                     .DeviceMonitoringTimeout ) ;

                                                                       _logger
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

                                                                       _logger
                                                                          .Warning ( "Connection attempt failed - desk not found or unavailable" ) ;
                                                                       return false ;
                                                                   }
                                                                   catch ( Exception e )
                                                                   {
                                                                       var deviceName = _currentDeskName ( ) ??
                                                                                        _settingsManager.CurrentSettings
                                                                                                        .DeviceSettings
                                                                                                        .DeviceName ;
                                                                       _logger.Warning ( e ,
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
