using System.ComponentModel ;
using System.Reactive.Concurrency ;
using System.Reactive.Linq ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Utils ;
using Serilog ;

namespace Idasen.SystemTray.Win11.ViewModels.Pages ;

public sealed class SettingsPersistenceCoordinator (
    ISettingsSynchronizer synchronizer ,
    ILoggingSettingsManager settingsManager ,
    IMainWindow mainWindow ,
    IScheduler scheduler ,
    ILogger logger ,
    Func < bool > isLoadingSettings )
    : IDisposable
{
    private readonly Func < bool > _isLoadingSettings =
        isLoadingSettings ?? throw new ArgumentNullException ( nameof ( isLoadingSettings ) ) ;

    private readonly ILogger     _logger     = logger     ?? throw new ArgumentNullException ( nameof ( logger ) ) ;
    private readonly IMainWindow _mainWindow = mainWindow ?? throw new ArgumentNullException ( nameof ( mainWindow ) ) ;
    private readonly IScheduler  _scheduler  = scheduler  ?? throw new ArgumentNullException ( nameof ( scheduler ) ) ;

    private readonly ILoggingSettingsManager _settingsManager =
        settingsManager ?? throw new ArgumentNullException ( nameof ( settingsManager ) ) ;

    private readonly ISettingsSynchronizer _synchronizer =
        synchronizer ?? throw new ArgumentNullException ( nameof ( synchronizer ) ) ;

    private IDisposable ?        _autoSaveSubscription ;
    private bool                 _disposed ;
    private ISettingsViewModel ? _settings ;
    private IDisposable ?        _settingsSavedSubscription ;
    private bool                 _started ;
    private IDisposable ?        _visibilitySubscription ;

    public void Dispose ( )
    {
        if ( _disposed )
            return ;

        _settingsSavedSubscription?.Dispose ( ) ;
        _autoSaveSubscription?.Dispose ( ) ;
        _visibilitySubscription?.Dispose ( ) ;
        _settings = null ;
        _disposed = true ;
    }

    public void Start ( ISettingsViewModel settings ,
                        INotifyPropertyChanged propertyChangedSource )
    {
        ObjectDisposedException.ThrowIf ( _disposed ,
                                          this ) ;
        ArgumentNullException.ThrowIfNull ( settings ) ;
        ArgumentNullException.ThrowIfNull ( propertyChangedSource ) ;

        if ( _started )
            return ;

        _settings = settings ;
        _settingsSavedSubscription = _settingsManager.SettingsSaved
                                                     .ObserveOn ( _scheduler )
                                                     .Subscribe ( OnSettingsSaved ) ;

        _autoSaveSubscription = Observable
                               .FromEventPattern < PropertyChangedEventHandler , PropertyChangedEventArgs > (
                                                                                                             handler =>
                                                                                                                 propertyChangedSource
                                                                                                                        .PropertyChanged +=
                                                                                                                     handler ,
                                                                                                             handler =>
                                                                                                                 propertyChangedSource
                                                                                                                        .PropertyChanged -=
                                                                                                                     handler )
                               .Where ( _ => ! _isLoadingSettings ( ) )
                               .Throttle ( TimeSpan.FromMilliseconds ( AppConfiguration.Timeouts
                                                                                       .SettingsAutoSaveThrottleMilliseconds ) ,
                                           _scheduler )
                               .Select ( _ => Observable.FromAsync ( cancellationToken =>
                                                                         _synchronizer.StoreSettingsAsync ( settings ,
                                                                                                            cancellationToken ) ) )
                               .Switch ( )
                               .Subscribe ( _ => { } ,
                                            ex => _logger.Error ( ex ,
                                                                  "Failed to auto-save settings" ) ) ;

        _visibilitySubscription = _mainWindow.VisibilityChanged
                                             .Where ( visibility => visibility != Visibility.Visible )
                                             .Subscribe ( async void ( _ ) =>
                                                          {
                                                              try
                                                              {
                                                                  await StoreAfterVisibilityChange ( settings ) ;
                                                              }
                                                              catch ( Exception e )
                                                              {
                                                                  _logger.Error ( e ,
                                                                                  "Failed to store settings after visibility change" ) ;
                                                              }
                                                          } ) ;

        _started = true ;
    }

    private void OnSettingsSaved ( ISettings settings )
    {
        var appDispatcher = Application.Current?.Dispatcher ;

        if ( appDispatcher != null &&
             ! appDispatcher.CheckAccess ( ) )
        {
            _logger.Debug ( "Dispatching call on UI thread" ) ;
            appDispatcher.BeginInvoke ( new Action ( ( ) => OnSettingsSaved ( settings ) ) ) ;
            return ;
        }

        if ( _settings is not null )
            _settings.LastKnownDeskHeight = settings.HeightSettings.LastKnownDeskHeight ;
    }

    private async Task StoreAfterVisibilityChange ( ISettingsViewModel settings )
    {
        try
        {
            _logger.Debug ( "Window hidden, storing settings automatically" ) ;
            await _synchronizer.StoreSettingsAsync ( settings ,
                                                     CancellationToken.None ) ;
        }
        catch ( OperationCanceledException ex )
        {
            _logger.Information ( ex ,
                                  "Settings save operation was cancelled during visibility change" ) ;
        }
        catch ( InvalidOperationException ex )
        {
            _logger.Error ( ex ,
                            "Invalid operation while saving settings on visibility change" ) ;
        }
        catch ( Exception ex )
        {
            _logger.Error ( ex ,
                            "Failed to save settings when visibility changed" ) ;
        }
    }
}
