using System.Reactive.Concurrency ;
using System.Reactive.Linq ;
using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.ViewModels.Windows ;

public sealed class DeskSettingsChangeHandler : IDisposable
{
    private readonly Func < TimeSpan , Task > _delay ;
    private readonly Action                   _heightChanged ;
    private readonly ILogger                  _logger ;
    private readonly IScheduler               _scheduler ;
    private readonly IObserveSettingsChanges  _settingsChanges ;
    private readonly IUiDeskManager           _uiDeskManager ;

    private IDisposable ? _advancedSubscription ;
    private bool          _disposed ;
    private IDisposable ? _heightSubscription ;
    private IDisposable ? _lockSubscription ;

    public DeskSettingsChangeHandler (
        IObserveSettingsChanges settingsChanges ,
        IScheduler scheduler ,
        IUiDeskManager uiDeskManager ,
        ILogger logger ,
        Action heightChanged )
        : this ( settingsChanges ,
                 scheduler ,
                 uiDeskManager ,
                 logger ,
                 heightChanged ,
                 Task.Delay )
    {
    }

    internal DeskSettingsChangeHandler (
        IObserveSettingsChanges settingsChanges ,
        IScheduler scheduler ,
        IUiDeskManager uiDeskManager ,
        ILogger logger ,
        Action heightChanged ,
        Func < TimeSpan , Task > delay )
    {
        _settingsChanges = settingsChanges ?? throw new ArgumentNullException ( nameof ( settingsChanges ) ) ;
        _scheduler       = scheduler       ?? throw new ArgumentNullException ( nameof ( scheduler ) ) ;
        _uiDeskManager   = uiDeskManager   ?? throw new ArgumentNullException ( nameof ( uiDeskManager ) ) ;
        _logger          = logger          ?? throw new ArgumentNullException ( nameof ( logger ) ) ;
        _heightChanged   = heightChanged   ?? throw new ArgumentNullException ( nameof ( heightChanged ) ) ;
        _delay           = delay           ?? throw new ArgumentNullException ( nameof ( delay ) ) ;
    }

    public void Dispose ( )
    {
        if ( _disposed )
            return ;

        _advancedSubscription?.Dispose ( ) ;
        _lockSubscription?.Dispose ( ) ;
        _heightSubscription?.Dispose ( ) ;

        _disposed = true ;
    }

    public void Subscribe ( )
    {
        ObjectDisposedException.ThrowIf ( _disposed ,
                                          this ) ;

        if ( _advancedSubscription is not null ||
             _lockSubscription is not null     ||
             _heightSubscription is not null )
            return ;

        _advancedSubscription = _settingsChanges.AdvancedSettingsChanged
                                                .ObserveOn ( _scheduler )
                                                .Subscribe ( async void ( hasChanged ) =>
                                                             {
                                                                 try
                                                                 {
                                                                     await OnAdvancedSettingsChanged ( hasChanged ) ;
                                                                 }
                                                                 catch ( Exception e )
                                                                 {
                                                                     _logger.Error ( e ,
                                                                                     "Failed to handle advanced settings change." ) ;
                                                                 }
                                                             } ) ;

        _lockSubscription = _settingsChanges.LockSettingsChanged
                                            .ObserveOn ( _scheduler )
                                            .Subscribe ( async void ( isLocked ) =>
                                                         {
                                                             try
                                                             {
                                                                 await OnLockSettingsChanged ( isLocked ) ;
                                                             }
                                                             catch ( Exception e )
                                                             {
                                                                 _logger.Error ( e ,
                                                                                 "Failed to handle lock settings change." ) ;
                                                             }
                                                         } ) ;

        _heightSubscription = _settingsChanges.HeightSettingsChanged
                                              .ObserveOn ( _scheduler )
                                              .Subscribe ( _ => _heightChanged ( ) ) ;
    }

    private async Task OnAdvancedSettingsChanged ( bool hasChanged )
    {
        try
        {
            _logger.Debug ( "{Method} hasChanged={HasChanged}" ,
                            nameof ( OnAdvancedSettingsChanged ) ,
                            hasChanged ) ;

            await _delay ( TimeSpan.FromSeconds ( 3 ) ).ConfigureAwait ( false ) ;

            await _uiDeskManager.DisconnectAsync ( ).ConfigureAwait ( false ) ;
            await _uiDeskManager.AutoConnectAsync ( ).ConfigureAwait ( false ) ;
        }
        catch ( Exception e )
        {
            _logger.Error ( e ,
                            "Failed to reconnect after advanced settings change." ) ;
        }
    }

    private async Task OnLockSettingsChanged ( bool isLocked )
    {
        try
        {
            _logger.Debug ( "{Method} isLocked={IsLocked}" ,
                            nameof ( OnLockSettingsChanged ) ,
                            isLocked ) ;

            if ( isLocked )
                await _uiDeskManager.MoveLockAsync ( ).ConfigureAwait ( false ) ;
            else
                await _uiDeskManager.MoveUnlockAsync ( ).ConfigureAwait ( false ) ;
        }
        catch ( Exception e )
        {
            _logger.Error ( e ,
                            "Failed to lock/unlock after locked settings change." ) ;
        }
    }
}
