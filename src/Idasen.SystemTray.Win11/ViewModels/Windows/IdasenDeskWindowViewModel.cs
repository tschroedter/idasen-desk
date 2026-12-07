using System.Collections.ObjectModel ;
using System.Diagnostics.CodeAnalysis ;
using System.Globalization ;
using System.Reactive.Concurrency ;
using System.Text ;
using System.Windows.Controls ;
using System.Windows.Input ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Utils ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;
using JetBrains.Annotations ;
using Wpf.Ui.Controls ;
using ILogger = Serilog.ILogger ;
using MenuItem = Wpf.Ui.Controls.MenuItem ;
using MessageBox = Wpf.Ui.Controls.MessageBox ;
using MessageBoxResult = Wpf.Ui.Controls.MessageBoxResult ;
using NotifyIcon = Wpf.Ui.Tray.Controls.NotifyIcon ;

namespace Idasen.SystemTray.Win11.ViewModels.Windows ;

[ ExcludeFromCodeCoverage ]
public partial class IdasenDeskWindowViewModel : ObservableObject , IAsyncDisposable
{
    private const string DisconnectLiteral                  = "Disconnect" ;
    private const string DoYouWantToMoveTheDeskIntoPosition = "Do you want to move the desk into the {0} position?" ;


    private static readonly CompositeFormat DoYouWantToMoveTheDeskIntoPositionFormat =
        CompositeFormat.Parse ( DoYouWantToMoveTheDeskIntoPosition ) ;

    private readonly DeskActionCoordinator _actionCoordinator ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _closeWindowViewItem ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _connectViewItem ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _custom1ViewItem ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _custom2ViewItem ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _disconnectViewItem ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _exitViewItem ;

    private readonly ILogger _logger ;

    private readonly MenuItem                  _menuItemConnect ;
    private readonly MenuItem                  _menuItemCustom1 ;
    private readonly MenuItem                  _menuItemCustom2 ;
    private readonly MenuItem                  _menuItemDisconnect ;
    private readonly MenuItem                  _menuItemHide ;
    private readonly MenuItem                  _menuItemShow ;
    private readonly MenuItem                  _menuItemSit ;
    private readonly MenuItem                  _menuItemStand ;
    private readonly MenuItem                  _menuItemStop ;
    private readonly DeskNavigationMenu        _navigationMenu ;
    private readonly DeskSettingsChangeHandler _settingsChangeHandler ;
    private readonly ISettingsManager          _settingsManager ;

    // Cached commands
    [ UsedImplicitly ] private readonly NavigationViewItem ? _sitViewItem ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _standViewItem ;

    private readonly StatusBarInfoViewModelBase _statusBarInfoViewModel ;

    [ UsedImplicitly ] private readonly NavigationViewItem ? _stopViewItem ;

    private readonly IUiDeskManager _uiDeskManager ;

    [ ObservableProperty ] private string _applicationTitle = "Idasen Desk" ;

    private ContextMenu ? _contextMenu ;

    [ ObservableProperty ] public partial ObservableCollection < object > FooterMenuItems { get ; set ; }

    private bool _isInitialized ;

    [ ObservableProperty ] public partial ObservableCollection < object > IdasenMenuItems { get ; set ; }

    private                        NotifyIcon ?    _notifyIcon ;
    [ ObservableProperty ] private string          _statusBarMessage ;
    [ ObservableProperty ] private InfoBarSeverity _statusBarSeverity ;

    [ ObservableProperty ] private string _statusBarTitle ;

    [ ObservableProperty ] private ObservableCollection < MenuItem > _trayMenuItems = [] ;

    public IdasenDeskWindowViewModel ( ILogger logger ,
                                       IUiDeskManager uiDeskManager ,
                                       IObserveSettingsChanges settingsChanges ,
                                       IScheduler scheduler ,
                                       ISettingsManager settingsManager ,
                                       UpdateAvailableViewModel updateAvailableViewModel ,
                                       Func < TimerCallback , object ? , TimeSpan , TimeSpan , ITimer > timerFactory )
    {
        _logger                  = logger ;
        _uiDeskManager           = uiDeskManager ;
        _settingsManager         = settingsManager ;
        UpdateAvailableViewModel = updateAvailableViewModel ;
        _actionCoordinator       = new DeskActionCoordinator ( _uiDeskManager ) ;

        _navigationMenu = new DeskNavigationMenu (
                                                  _settingsManager ,
                                                  new DeskNavigationMenu.EventHandlers
                                                  {
                                                      Sit        = OnClickSitViewItem ,
                                                      Stand      = OnClickStandViewItem ,
                                                      Custom1    = OnClickCustom1ViewItem ,
                                                      Custom2    = OnClickCustom2ViewItem ,
                                                      Stop       = OnClickStopViewItem ,
                                                      Connect    = OnClickConnectViewItem ,
                                                      Disconnect = OnClickDisconnectViewItem ,
                                                      Close      = OnClickCloseViewItem ,
                                                      Exit       = OnClickExit
                                                  } ) ;

        _sitViewItem         = _navigationMenu.SitViewItem ;
        _standViewItem       = _navigationMenu.StandViewItem ;
        _custom1ViewItem     = _navigationMenu.Custom1ViewItem ;
        _custom2ViewItem     = _navigationMenu.Custom2ViewItem ;
        _stopViewItem        = _navigationMenu.StopViewItem ;
        _connectViewItem     = _navigationMenu.ConnectViewItem ;
        _disconnectViewItem  = _navigationMenu.DisconnectViewItem ;
        _closeWindowViewItem = _navigationMenu.CloseWindowViewItem ;
        _exitViewItem        = _navigationMenu.ExitViewItem ;

        IdasenMenuItems = _navigationMenu.MenuItems ;
        FooterMenuItems = _navigationMenu.FooterMenuItems ;

        // Cache commands
        // ReSharper disable AsyncVoidLambda
        ShowSettingsCommand = new DelegateCommand ( DoShowSettings ,
                                                    CanShowSettings ) ;
        HideSettingsCommand = new DelegateCommand ( DoHideSettings ,
                                                    CanHideSettings ) ;
        ICommand connectCommand = new DelegateCommand ( async _ => await _uiDeskManager.AutoConnectAsync ( ) ,
                                                        CanExecuteConnect ) ;
        ICommand disconnectCommand = new DelegateCommand ( DoDisconnect ,
                                                           CanExecuteDisconnect ) ;
        ICommand standingCommand = new DelegateCommand ( async _ => await _uiDeskManager.StandAsync ( ) ,
                                                         CanExecuteStanding ) ;
        ICommand seatingCommand = new DelegateCommand ( async _ => await _uiDeskManager.SitAsync ( ) ,
                                                        CanExecuteSeating ) ;
        ICommand custom1Command = new DelegateCommand ( async _ => await _uiDeskManager.Custom1Async ( ) ,
                                                        CanExecuteStanding ) ;
        ICommand custom2Command = new DelegateCommand ( async _ => await _uiDeskManager.Custom2Async ( ) ,
                                                        CanExecuteStanding ) ;
        ICommand stopCommand = new DelegateCommand ( async _ => await _uiDeskManager.StopAsync ( ) ,
                                                     CanExecuteStop ) ;
        ICommand exitApplicationCommand = new DelegateCommand ( DoExitApplication ,
                                                                _ => true ) ;

        // ReSharper restore AsyncVoidLambda
        _menuItemConnect = new MenuItem
        {
            Header = "Connect" , Command = connectCommand ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.PlugConnected24 }
        } ;
        _menuItemDisconnect = new MenuItem
        {
            Header = DisconnectLiteral , Command = disconnectCommand ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.PlugDisconnected24 }
        } ;
        _menuItemShow = new MenuItem
        {
            Header = "Show Settings" , Command = ShowSettingsCommand ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.SlideTransition24 }
        } ;
        _menuItemHide = new MenuItem
        {
            Header = "Hide Settings" , Command = HideSettingsCommand ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.SlideHide24 }
        } ;

        _menuItemStand = new MenuItem
        {
            Header = _settingsManager.CurrentSettings.HeightSettings.StandingName , Command = standingCommand ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.ArrowCircleUp24 }
        } ;
        _menuItemSit = new MenuItem
        {
            Header = _settingsManager.CurrentSettings.HeightSettings.SeatingName , Command = seatingCommand ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.ArrowCircleDown24 }
        } ;
        _menuItemCustom1 = new MenuItem
        {
            Header = _settingsManager.CurrentSettings.HeightSettings.Custom1Name , Command = custom1Command ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.ArrowCircleLeft24 }
        } ;
        _menuItemCustom2 = new MenuItem
        {
            Header = _settingsManager.CurrentSettings.HeightSettings.Custom2Name , Command = custom2Command ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.ArrowCircleRight24 }
        } ;
        _menuItemStop = new MenuItem
            { Header = "Stop" , Command = stopCommand , Icon = new SymbolIcon { Symbol = SymbolRegular.Stop24 } } ;
        var menuItemExit = new MenuItem
        {
            Header = "Exit" , Command = exitApplicationCommand ,
            Icon   = new SymbolIcon { Symbol = SymbolRegular.CallInbound24 }
        } ;

        TrayMenuItems =
        [
            _menuItemStand ,
            _menuItemSit ,
            _menuItemCustom1 ,
            _menuItemCustom2 ,
            _menuItemStop ,
            new CustomSeparatorMenuItem ( ) ,
            _menuItemConnect ,
            _menuItemDisconnect ,
            new CustomSeparatorMenuItem ( ) ,
            _menuItemShow ,
            _menuItemHide ,
            new CustomSeparatorMenuItem ( ) ,
            menuItemExit
        ] ;

        _statusBarInfoViewModel = new StatusBarInfoViewModelBase ( uiDeskManager ,
                                                                   scheduler ,
                                                                   timerFactory ) ;

        _statusBarTitle    = _statusBarInfoViewModel.Title ;
        _statusBarMessage  = _statusBarInfoViewModel.Message ;
        _statusBarSeverity = _statusBarInfoViewModel.Severity ;

        _statusBarInfoViewModel.PropertyChanged += ( _ , e ) =>
                                                   {
                                                       if ( e.PropertyName ==
                                                            nameof ( StatusBarInfoViewModelBase.Title ) )
                                                       {
                                                           _statusBarTitle = _statusBarInfoViewModel.Title ;
                                                           OnPropertyChanged ( nameof ( StatusBarTitle ) ) ;
                                                       }
                                                       else if ( e.PropertyName ==
                                                                 nameof ( StatusBarInfoViewModelBase.Message ) )
                                                       {
                                                           _statusBarMessage = _statusBarInfoViewModel.Message ;
                                                           OnPropertyChanged ( nameof ( StatusBarMessage ) ) ;
                                                       }
                                                       else if ( e.PropertyName ==
                                                                 nameof ( StatusBarInfoViewModelBase.Severity ) )
                                                       {
                                                           _statusBarSeverity = _statusBarInfoViewModel.Severity ;
                                                           OnPropertyChanged ( nameof ( StatusBarSeverity ) ) ;
                                                       }
                                                   } ;

        _settingsChangeHandler = new DeskSettingsChangeHandler ( settingsChanges ,
                                                                 scheduler ,
                                                                 _uiDeskManager ,
                                                                 _logger ,
                                                                 UpdateNavigationViewItemNames ) ;
    }

    /// <summary>
    ///     Shows a window, if none is already open.
    /// </summary>
    public ICommand ShowSettingsCommand { get ; }

    /// <summary>
    ///     Hides the main window. This command is only enabled if a window is open.
    /// </summary>
    public ICommand HideSettingsCommand { get ; }

    public UpdateAvailableViewModel UpdateAvailableViewModel { get ; }

    public async ValueTask DisposeAsync ( )
    {
        _logger.Information ( "Disposing..." ) ;

        _navigationMenu.Dispose ( ) ;

        if ( _contextMenu != null )
        {
            _contextMenu.Opened -= OnContextMenuOpened ;

            // If we set a context menu on the tray icon, clear it to avoid retaining the instance
            if ( _notifyIcon != null &&
                 ReferenceEquals ( _notifyIcon.Menu ,
                                   _contextMenu ) )
                _notifyIcon.Menu = null ;

            _contextMenu = null ;
        }

        _notifyIcon = null ;

        await CastAndDispose ( _uiDeskManager ) ;
        _settingsChangeHandler.Dispose ( ) ;

        _statusBarInfoViewModel.Dispose ( ) ;
        UpdateAvailableViewModel.Dispose ( ) ;

        GC.SuppressFinalize ( this ) ;
    }

    private static async ValueTask CastAndDispose ( IDisposable ? resource )
    {
        if ( resource is IAsyncDisposable resourceAsyncDisposable )
            await resourceAsyncDisposable.DisposeAsync ( ) ;
        else
            resource?.Dispose ( ) ;
    }


    // Centralize repeated connection checks for CanExecute predicates
    private bool IsReady ( bool mustBeConnected )
    {
        return _actionCoordinator.IsReady ( mustBeConnected ) ;
    }

    // Centralized busy-guard execution on UI thread
    private void WithBusyGuard ( Func < Task > action )
    {
        if ( ! _actionCoordinator.TryBeginAction ( ) ) return ;

        Application.Current?.Dispatcher.InvokeAsync ( async ( ) =>
                                                      {
                                                          try
                                                          {
                                                              CommandManager.InvalidateRequerySuggested ( ) ;
                                                              await action ( ) ;
                                                          }
                                                          catch ( Exception ex )
                                                          {
                                                              _logger.Error ( ex ,
                                                                              "Action failed" ) ;
                                                          }
                                                          finally
                                                          {
                                                              _actionCoordinator.EndAction ( ) ;
                                                              CommandManager.InvalidateRequerySuggested ( ) ;
                                                          }
                                                      } ) ;
    }

    private bool CanExecuteConnect ( object ? _ )
    {
        return IsReady ( false ) ;
    }

    private bool CanExecuteDisconnect ( object ? _ )
    {
        return IsReady ( true ) ;
    }

    private bool CanExecuteStanding ( object ? _ )
    {
        return IsReady ( true ) ;
    }

    private bool CanExecuteSeating ( object ? _ )
    {
        return IsReady ( true ) ;
    }

    private bool CanExecuteStop ( object ? _ )
    {
        return IsReady ( true ) ;
    }

    private void OnClickExit ( object sender ,
                               MouseButtonEventArgs e )
    {
        DoExitApplication ( e ) ;
    }

    private void OnClickCloseViewItem ( object sender ,
                                        MouseButtonEventArgs e )
    {
        DoHideWindow ( ) ;
    }

    private void DoHideWindow ( )
    {
        ConfirmAndExecute ( "Hide ?" ,
                            "Do you want to hide this window?" ,
                            "Hide" ,
                            ( ) => _uiDeskManager.HideAsync ( ) ) ;
    }

    private static bool CanShowSettings ( object ? _ )
    {
        return Application.Current.MainWindow            != null &&
               Application.Current.MainWindow.Visibility != Visibility.Visible ;
    }

    private static bool CanHideSettings ( object ? _ )
    {
        return Application.Current.MainWindow            != null &&
               Application.Current.MainWindow.Visibility != Visibility.Hidden ;
    }

    private void DoShowSettings ( object ? _ )
    {
        if ( Application.Current.MainWindow == null )
            return ;

        _logger.Debug ( "Executing command {Command}" ,
                        nameof ( ShowSettingsCommand ) ) ;

        Application.Current.MainWindow.Visibility = Visibility.Visible ;
    }

    private void DoHideSettings ( object ? _ )
    {
        if ( Application.Current.MainWindow == null )
            return ;

        _logger.Debug ( "Executing command {Command}" ,
                        nameof ( HideSettingsCommand ) ) ;

        Application.Current.MainWindow.Visibility = Visibility.Hidden ;
    }

    private void DoDisconnect ( object ? _ )
    {
        ConfirmAndExecute ( "Disconnect ?" ,
                            "Do you want to disconnect from the desk?" ,
                            "Disconnect" ,
                            ( ) => _uiDeskManager.DisconnectAsync ( ) ) ;
    }

    private void DoExitApplication ( object ? _ )
    {
        ConfirmAndExecute ( "Exit ?" ,
                            "Do you want to exit the application?" ,
                            "Exit" ,
                            ( ) => _uiDeskManager.ExitAsync ( ) ) ;
    }

    // Generic helper to show a confirmation and run an async action if confirmed
    private void ConfirmAndExecute ( string title ,
                                     string content ,
                                     string primaryButtonText ,
                                     Func < Task > action )
    {
        if ( ! _actionCoordinator.CanStartAction ) return ;

        var uiMessageBox = new MessageBox
        {
            Title             = title ,
            Content           = content ,
            PrimaryButtonText = primaryButtonText
        } ;

        Application.Current?.Dispatcher.InvokeAsync ( async ( ) =>
                                                      {
                                                          var result = await uiMessageBox.ShowDialogAsync ( ) ;

                                                          if ( result != MessageBoxResult.Primary ) return ;

                                                          WithBusyGuard ( action ) ;
                                                      } ) ;
    }

    // Execute an action without confirmation but with busy guard
    private void ExecuteAsync ( Func < Task > action )
    {
        WithBusyGuard ( action ) ;
    }

    private void OnClickSitViewItem ( object sender ,
                                      RoutedEventArgs e )
    {
        var positionName = _settingsManager.CurrentSettings.HeightSettings.SeatingName ;

        ConfirmAndExecute ( positionName + " ?" ,
                            string.Format ( CultureInfo.InvariantCulture ,
                                            DoYouWantToMoveTheDeskIntoPositionFormat ,
                                            positionName ) ,
                            positionName ,
                            ( ) => _uiDeskManager.SitAsync ( ) ) ;
    }

    private void OnClickStandViewItem ( object sender ,
                                        RoutedEventArgs e )
    {
        var positionName = _settingsManager.CurrentSettings.HeightSettings.StandingName ;

        ConfirmAndExecute ( positionName + " ?" ,
                            string.Format ( CultureInfo.InvariantCulture ,
                                            DoYouWantToMoveTheDeskIntoPositionFormat ,
                                            positionName ) ,
                            positionName ,
                            ( ) => _uiDeskManager.StandAsync ( ) ) ;
    }

    private void OnClickCustom1ViewItem ( object sender ,
                                          RoutedEventArgs e )
    {
        var positionName = _settingsManager.CurrentSettings.HeightSettings.Custom1Name ;

        ConfirmAndExecute ( positionName + " ?" ,
                            string.Format ( CultureInfo.InvariantCulture ,
                                            DoYouWantToMoveTheDeskIntoPositionFormat ,
                                            positionName ) ,
                            positionName ,
                            ( ) => _uiDeskManager.Custom1Async ( ) ) ;
    }

    private void OnClickCustom2ViewItem ( object sender ,
                                          RoutedEventArgs e )
    {
        var positionName = _settingsManager.CurrentSettings.HeightSettings.Custom2Name ;

        ConfirmAndExecute ( positionName + " ?" ,
                            string.Format ( CultureInfo.InvariantCulture ,
                                            DoYouWantToMoveTheDeskIntoPositionFormat ,
                                            positionName ) ,
                            positionName ,
                            ( ) => _uiDeskManager.Custom2Async ( ) ) ;
    }

    private void OnClickStopViewItem ( object sender ,
                                       RoutedEventArgs e )
    {
        ExecuteAsync ( ( ) => _uiDeskManager.StopAsync ( ) ) ;
    }

    private void OnClickConnectViewItem ( object sender ,
                                          RoutedEventArgs e )
    {
        ConfirmAndExecute ( "Connect ?" ,
                            "Do you want to connect to the desk?" ,
                            "Connect" ,
                            ( ) => _uiDeskManager.AutoConnectAsync ( ) ) ;
    }

    private void OnClickDisconnectViewItem ( object sender ,
                                             RoutedEventArgs e )
    {
        ConfirmAndExecute ( "Disconnect ?" ,
                            "Do you want to disconnect from the desk?" ,
                            "Disconnect" ,
                            ( ) => _uiDeskManager.DisconnectAsync ( ) ) ;
    }

    public IdasenDeskWindowViewModel Initialize ( NotifyIcon notifyIcon )
    {
        if ( _isInitialized )
            return this ;

        _isInitialized = true ;

        _logger.Debug ( "{Component} initializing..." ,
                        nameof ( IdasenDeskWindowViewModel ) ) ;

        _uiDeskManager.Initialize ( notifyIcon ) ;

        _notifyIcon = notifyIcon ;

        _contextMenu = new ContextMenu
        {
            ItemsSource = TrayMenuItems
        } ;

        // Attach event handler for ContextMenu.Opened
        _contextMenu.Opened += OnContextMenuOpened ;

        notifyIcon.Menu = _contextMenu ;

        _settingsChangeHandler.Subscribe ( ) ;

        // Initialize navigation view items with current settings
        UpdateNavigationViewItemNames ( ) ;

        return this ;
    }

    private void OnContextMenuOpened ( object sender ,
                                       EventArgs e )
    {
        _logger.Debug ( "Context menu is about to be opened." ) ;

        if ( _uiDeskManager.IsConnected )
        {
            _menuItemConnect.Visibility    = Visibility.Collapsed ;
            _menuItemDisconnect.Visibility = Visibility.Visible ;
        }
        else
        {
            _menuItemConnect.Visibility    = Visibility.Visible ;
            _menuItemDisconnect.Visibility = Visibility.Collapsed ;
        }

        if ( CanShowSettings ( null ) )
        {
            _menuItemShow.Visibility = Visibility.Visible ;
            _menuItemHide.Visibility = Visibility.Collapsed ;
        }
        else
        {
            _menuItemShow.Visibility = Visibility.Collapsed ;
            _menuItemHide.Visibility = Visibility.Visible ;
        }

        var heightSettings = _settingsManager.CurrentSettings.HeightSettings ;

        _menuItemStand.Header = heightSettings.StandingName ;
        _menuItemStand.Visibility = heightSettings.StandingIsVisibleInContextMenu
                                        ? Visibility.Visible
                                        : Visibility.Collapsed ;
        _menuItemSit.Header = heightSettings.SeatingName ;
        _menuItemSit.Visibility = heightSettings.SeatingIsVisibleInContextMenu
                                      ? Visibility.Visible
                                      : Visibility.Collapsed ;
        _menuItemCustom1.Header = heightSettings.Custom1Name ;
        _menuItemCustom1.Visibility = heightSettings.Custom1IsVisibleInContextMenu
                                          ? Visibility.Visible
                                          : Visibility.Collapsed ;
        _menuItemCustom2.Header = heightSettings.Custom2Name ;
        _menuItemCustom2.Visibility = heightSettings.Custom2IsVisibleInContextMenu
                                          ? Visibility.Visible
                                          : Visibility.Collapsed ;

        _navigationMenu.UpdateNames ( ) ;

        _menuItemStop.Visibility = _settingsManager.CurrentSettings.DeviceSettings.StopIsVisibleInContextMenu
                                       ? Visibility.Visible
                                       : Visibility.Collapsed ;

        var itemsSnapshot = TrayMenuItems.Select ( mi => new
                                          {
                                              Header     = mi.Header?.ToString ( ) ,
                                              Visibility = mi.Visibility.ToString ( )
                                          } )
                                         .ToArray ( ) ;

        _logger.Debug ( "Tray menu snapshot: {TrayItems}" ,
                        itemsSnapshot ) ;

        CommandManager.InvalidateRequerySuggested ( ) ;
    }

    private void UpdateNavigationViewItemNames ( )
    {
        _logger.Debug ( "Updating navigation view item names." ) ;

        if ( Application.Current?.Dispatcher != null &&
             ! Application.Current.Dispatcher.CheckAccess ( ) )
        {
            Application.Current.Dispatcher.Invoke ( UpdateNavigationViewItemNames ) ;
            return ;
        }

        _navigationMenu.UpdateNames ( ) ;

        _logger.Debug ( "Navigation view item names updated" ) ;
    }
}
