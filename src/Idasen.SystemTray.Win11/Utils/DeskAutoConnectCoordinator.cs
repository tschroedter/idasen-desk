using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;
using Wpf.Ui.Controls ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class DeskAutoConnectCoordinator (
    ILogger                  logger ,
    ISettingsManager         settingsManager ,
    IDeskConnectionManager   deskConnectionManager ,
    IDeskNotificationManager notificationManager ,
    IHotkeyManager          hotkeyManager ,
    IUiDispatcher           uiDispatcher ,
    IAsyncDelay             asyncDelay )
{
    public async Task RunAsync ( CancellationToken token )
    {
        logger.Debug ( "Trying to load settings..." ) ;

        await settingsManager.LoadAsync ( CancellationToken.None ).ConfigureAwait ( false ) ;

        if ( settingsManager.CurrentSettings.HotkeySettings.GlobalHotkeysEnabled )
        {
            logger.Debug ( "Settings loaded with global hotkeys enabled. Registering hotkeys..." ) ;

            if ( uiDispatcher.IsAvailable )
            {
                try
                {
                    await uiDispatcher.InvokeAsync ( hotkeyManager.RegisterGlobalHotkeys ).ConfigureAwait ( false ) ;
                }
                catch ( Exception e )
                {
                    logger.Error ( e ,
                                   "Failed to register hotkeys during startup" ) ;
                }
            }
            else
            {
                logger.Warning ( "Cannot access UI dispatcher for hotkey registration during startup" ) ;
            }
        }
        else
        {
            logger.Debug ( "Settings loaded with global hotkeys disabled. Skipping hotkey registration." ) ;
        }

        logger.Debug ( "Trying to auto connect to Idasen Desk..." ) ;

        await asyncDelay.DelayAsync ( TimeSpan.FromSeconds ( 3 ) ,
                                      token ).ConfigureAwait ( false ) ;

        notificationManager.ShowNotification ( "Auto Connect" ,
                                               "Trying to auto connect to Idasen Desk..." ,
                                               InfoBarSeverity.Informational ) ;

        await deskConnectionManager.ConnectAsync ( token ).ConfigureAwait ( false ) ;
    }
}
