using System.Reactive.Concurrency ;
using System.Reactive.Linq ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class DeskHotkeyCoordinator (
    ILogger logger ,
    IErrorManager errorManager ,
    IObserveSettingsChanges settingsChanges ,
    IHotkeyManager hotkeyManager ,
    IScheduler scheduler ,
    IUiDispatcher uiDispatcher ,
    Func < Task > standAsync ,
    Func < Task > sitAsync ,
    Func < Task > custom1Async ,
    Func < Task > custom2Async ) : IDisposable
{
    private IDisposable ? _settingsSubscription ;

    public void Dispose ( )
    {
        try
        {
            hotkeyManager.StandingHotkeyPressed -= OnStandingHotkeyPressed ;
            hotkeyManager.SeatingHotkeyPressed  -= OnSeatingHotkeyPressed ;
            hotkeyManager.Custom1HotkeyPressed  -= OnCustom1HotkeyPressed ;
            hotkeyManager.Custom2HotkeyPressed  -= OnCustom2HotkeyPressed ;
        }
        catch ( Exception ex )
        {
            logger.Warning ( ex ,
                             "Failed to unsubscribe from hotkey events during disposal" ) ;
        }

        try
        {
            _settingsSubscription?.Dispose ( ) ;
        }
        catch ( Exception ex )
        {
            logger.Warning ( ex ,
                             "Failed to dispose hotkey settings subscription" ) ;
        }

        _settingsSubscription = null ;
    }

    public void Initialize ( )
    {
        _settingsSubscription = settingsChanges.HotkeySettingsChanged
                                               .ObserveOn ( scheduler )
                                               .Subscribe ( OnHotkeySettingsChanged ) ;

        hotkeyManager.StandingHotkeyPressed += OnStandingHotkeyPressed ;
        hotkeyManager.SeatingHotkeyPressed  += OnSeatingHotkeyPressed ;
        hotkeyManager.Custom1HotkeyPressed  += OnCustom1HotkeyPressed ;
        hotkeyManager.Custom2HotkeyPressed  += OnCustom2HotkeyPressed ;
    }

    private async void OnStandingHotkeyPressed ( object ? sender ,
                                                 EventArgs e )
    {
        try
        {
            await ExecuteHotkeyAsync ( "Standing" ,
                                       nameof ( UiDeskManager.StandAsync ) ,
                                       "standing position" ,
                                       standAsync ) ;
        }
        catch ( Exception ex )
        {
            logger.Error ( ex ,
                           "Failed to execute Standing hotkey command" ) ;
        }
    }

    private async void OnSeatingHotkeyPressed ( object ? sender ,
                                                EventArgs ex )
    {
        try
        {
            await ExecuteHotkeyAsync ( "Seating" ,
                                       nameof ( UiDeskManager.SitAsync ) ,
                                       "seating position" ,
                                       sitAsync ) ;
        }
        catch ( Exception e )
        {
            logger.Error ( e ,
                           "Failed to execute Seating hotkey command" ) ;
        }
    }

    private async void OnCustom1HotkeyPressed ( object ? sender ,
                                                EventArgs e )
    {
        try
        {
            await ExecuteHotkeyAsync ( "Custom1" ,
                                       nameof ( UiDeskManager.Custom1Async ) ,
                                       "Custom 1 position" ,
                                       custom1Async ) ;
        }
        catch ( Exception ex )
        {
            logger.Error ( ex ,
                           "Failed to execute Custom1 hotkey command" ) ;
        }
    }

    private async void OnCustom2HotkeyPressed ( object ? sender ,
                                                EventArgs e )
    {
        try
        {
            await ExecuteHotkeyAsync ( "Custom2" ,
                                       nameof ( UiDeskManager.Custom2Async ) ,
                                       "Custom 2 position" ,
                                       custom2Async ) ;
        }
        catch ( Exception ex )
        {
            logger.Error ( ex ,
                           "Failed to execute Custom2 hotkey command" ) ;
        }
    }

    private async Task ExecuteHotkeyAsync ( string name ,
                                            string methodName ,
                                            string position ,
                                            Func < Task > action )
    {
        logger.Debug ( "{HotkeyName} hotkey pressed, executing {MethodName}" ,
                       name ,
                       methodName ) ;

        try
        {
            await action ( ).ConfigureAwait ( false ) ;
        }
        catch ( OperationCanceledException ex )
        {
            logger.Information ( ex ,
                                 "{HotkeyName} operation was cancelled" ,
                                 name ) ;
        }
        catch ( Exception ex )
        {
            logger.Error ( ex ,
                           "Failed to execute {HotkeyName} hotkey command" ,
                           name ) ;
            errorManager.PublishForMessage ( $"Failed to move desk to {position}: {ex.Message}" ) ;
        }
    }

    private void OnHotkeySettingsChanged ( bool enabled )
    {
        logger.Information ( "Hotkey settings changed event received. Enabled: {Enabled}" ,
                             enabled ) ;

        if ( ! uiDispatcher.IsAvailable )
        {
            logger.Error ( "Cannot access UI dispatcher for hotkey registration" ) ;
            return ;
        }

        uiDispatcher.Invoke ( ( ) =>
                              {
                                  try
                                  {
                                      if ( enabled )
                                      {
                                          logger.Information ( "Registering hotkeys due to settings change" ) ;
                                          hotkeyManager.RegisterGlobalHotkeys ( ) ;
                                      }
                                      else
                                      {
                                          logger.Information ( "Unregistering hotkeys due to settings change" ) ;
                                          hotkeyManager.UnregisterGlobalHotkeys ( ) ;
                                      }
                                  }
                                  catch ( Exception e )
                                  {
                                      logger.Error ( e ,
                                                     "Failed to handle hotkey settings change" ) ;
                                  }
                              } ) ;
    }
}
