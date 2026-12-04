using System.Collections.ObjectModel ;
using System.Diagnostics.CodeAnalysis ;
using System.Globalization ;
using System.Text ;
using System.Windows.Input ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Utils ;
using Idasen.SystemTray.Win11.Views.Pages ;
using Wpf.Ui.Controls ;

namespace Idasen.SystemTray.Win11.ViewModels.Windows ;

[ ExcludeFromCodeCoverage ]
public sealed class DeskNavigationMenu : IDisposable
{
    private const string DoubleClickToMoveTheDeskToPosition = "Double-Click to move the desk to the {0} position." ;

    private static readonly CompositeFormat DoubleClickToMoveTheDeskToPositionFormat =
        CompositeFormat.Parse ( DoubleClickToMoveTheDeskToPosition ) ;

    private readonly MouseButtonEventHandler _closeHandler ;
    private readonly MouseButtonEventHandler _connectHandler ;
    private readonly MouseButtonEventHandler _custom1Handler ;
    private readonly MouseButtonEventHandler _custom2Handler ;
    private readonly MouseButtonEventHandler _disconnectHandler ;
    private readonly MouseButtonEventHandler _exitHandler ;

    private readonly ISettingsManager        _settingsManager ;
    private readonly MouseButtonEventHandler _sitHandler ;
    private readonly MouseButtonEventHandler _standHandler ;
    private readonly MouseButtonEventHandler _stopHandler ;

    private bool _disposed ;

    public DeskNavigationMenu (
        ISettingsManager settingsManager ,
        EventHandlers eventHandlers )
    {
        _settingsManager = settingsManager ?? throw new ArgumentNullException ( nameof ( settingsManager ) ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers ) ;

        ArgumentNullException.ThrowIfNull ( eventHandlers.Sit ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Stand ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Custom1 ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Custom2 ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Stop ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Connect ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Disconnect ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Close ) ;
        ArgumentNullException.ThrowIfNull ( eventHandlers.Exit ) ;

        _sitHandler        = eventHandlers.Sit ;
        _standHandler      = eventHandlers.Stand ;
        _custom1Handler    = eventHandlers.Custom1 ;
        _custom2Handler    = eventHandlers.Custom2 ;
        _stopHandler       = eventHandlers.Stop ;
        _connectHandler    = eventHandlers.Connect ;
        _disconnectHandler = eventHandlers.Disconnect ;
        _closeHandler      = eventHandlers.Close ;
        _exitHandler       = eventHandlers.Exit ;

        MenuItems       = [] ;
        FooterMenuItems = [] ;

        var heightSettings = _settingsManager.CurrentSettings.HeightSettings ;

        var homeViewItem = CreateNavigationItem ( "Home" ,
                                                  SymbolRegular.Home20 ,
                                                  typeof ( HomePage ) ,
                                                  string.Empty ) ;
        var settingsViewItem = CreateNavigationItem ( "Settings" ,
                                                      SymbolRegular.Settings24 ,
                                                      typeof ( SettingsPage ) ,
                                                      "Double-Click to see settings." ) ;

        SitViewItem = CreatePositionItem ( heightSettings.SeatingName ,
                                           SymbolRegular.ArrowCircleDown24 ,
                                           _sitHandler ) ;
        StandViewItem = CreatePositionItem ( heightSettings.StandingName ,
                                             SymbolRegular.ArrowCircleUp24 ,
                                             _standHandler ) ;
        Custom1ViewItem = CreatePositionItem ( heightSettings.Custom1Name ,
                                               SymbolRegular.ArrowCircleLeft24 ,
                                               _custom1Handler ) ;
        Custom2ViewItem = CreatePositionItem ( heightSettings.Custom2Name ,
                                               SymbolRegular.ArrowCircleRight24 ,
                                               _custom2Handler ) ;
        StopViewItem = CreateNavigationItem ( "Stop" ,
                                              SymbolRegular.Stop24 ,
                                              typeof ( StatusPage ) ,
                                              "Double-Click to stop the desk when moving." ,
                                              _stopHandler ) ;
        ConnectViewItem = CreateNavigationItem ( "Connect" ,
                                                 SymbolRegular.PlugConnected24 ,
                                                 typeof ( StatusPage ) ,
                                                 "Double-Click to connect to desk." ,
                                                 _connectHandler ) ;
        DisconnectViewItem = CreateNavigationItem ( "Disconnect" ,
                                                    SymbolRegular.PlugDisconnected24 ,
                                                    typeof ( StatusPage ) ,
                                                    "Double-Click to disconnect desk." ,
                                                    _disconnectHandler ) ;
        CloseWindowViewItem = CreateNavigationItem ( "Hide" ,
                                                     SymbolRegular.SlideHide24 ,
                                                     typeof ( StatusPage ) ,
                                                     "Double-Click to close this window." ,
                                                     _closeHandler ) ;
        ExitViewItem = CreateNavigationItem ( "Exit" ,
                                              SymbolRegular.CallInbound24 ,
                                              typeof ( StatusPage ) ,
                                              "Double-Click to exit the application." ,
                                              _exitHandler ) ;

        MenuItems.Add ( homeViewItem ) ;
        MenuItems.Add ( settingsViewItem ) ;
        MenuItems.Add ( new CustomSeparatorMenuItem ( ) ) ;
        MenuItems.Add ( StandViewItem ) ;
        MenuItems.Add ( SitViewItem ) ;
        MenuItems.Add ( Custom1ViewItem ) ;
        MenuItems.Add ( Custom2ViewItem ) ;
        MenuItems.Add ( StopViewItem ) ;
        MenuItems.Add ( new CustomSeparatorMenuItem ( ) ) ;
        MenuItems.Add ( ConnectViewItem ) ;
        MenuItems.Add ( DisconnectViewItem ) ;
        MenuItems.Add ( new CustomSeparatorMenuItem ( ) ) ;
        MenuItems.Add ( CloseWindowViewItem ) ;

        FooterMenuItems.Add ( ExitViewItem ) ;
    }

    public ObservableCollection < object > MenuItems       { get ; }
    public ObservableCollection < object > FooterMenuItems { get ; }

    public NavigationViewItem SitViewItem         { get ; }
    public NavigationViewItem StandViewItem       { get ; }
    public NavigationViewItem Custom1ViewItem     { get ; }
    public NavigationViewItem Custom2ViewItem     { get ; }
    public NavigationViewItem StopViewItem        { get ; }
    public NavigationViewItem ConnectViewItem     { get ; }
    public NavigationViewItem DisconnectViewItem  { get ; }
    public NavigationViewItem CloseWindowViewItem { get ; }
    public NavigationViewItem ExitViewItem        { get ; }

    public void Dispose ( )
    {
        if ( _disposed )
            return ;

        SitViewItem.MouseDoubleClick         -= _sitHandler ;
        StandViewItem.MouseDoubleClick       -= _standHandler ;
        Custom1ViewItem.MouseDoubleClick     -= _custom1Handler ;
        Custom2ViewItem.MouseDoubleClick     -= _custom2Handler ;
        StopViewItem.MouseDoubleClick        -= _stopHandler ;
        ConnectViewItem.MouseDoubleClick     -= _connectHandler ;
        DisconnectViewItem.MouseDoubleClick  -= _disconnectHandler ;
        CloseWindowViewItem.MouseDoubleClick -= _closeHandler ;
        ExitViewItem.MouseDoubleClick        -= _exitHandler ;

        _disposed = true ;
    }

    public void UpdateNames ( )
    {
        var heightSettings = _settingsManager.CurrentSettings.HeightSettings ;

        UpdatePositionItem ( StandViewItem ,
                             heightSettings.StandingName ) ;
        UpdatePositionItem ( SitViewItem ,
                             heightSettings.SeatingName ) ;
        UpdatePositionItem ( Custom1ViewItem ,
                             heightSettings.Custom1Name ) ;
        UpdatePositionItem ( Custom2ViewItem ,
                             heightSettings.Custom2Name ) ;
    }

    private static NavigationViewItem CreatePositionItem (
        string name ,
        SymbolRegular symbol ,
        MouseButtonEventHandler handler )
    {
        var item = CreateNavigationItem ( name ,
                                          symbol ,
                                          typeof ( SettingsPage ) ,
                                          string.Format ( CultureInfo.InvariantCulture ,
                                                          DoubleClickToMoveTheDeskToPositionFormat ,
                                                          name ) ,
                                          handler ) ;
        return item ;
    }

    private static NavigationViewItem CreateNavigationItem (
        string name ,
        SymbolRegular symbol ,
        Type targetPageType ,
        string toolTip ,
        MouseButtonEventHandler ? handler = null )
    {
        var item = new NavigationViewItem
        {
            Content        = name ,
            Icon           = new SymbolIcon { Symbol = symbol } ,
            TargetPageType = targetPageType ,
            ToolTip        = toolTip
        } ;

        if ( handler is not null )
            item.MouseDoubleClick += handler ;

        return item ;
    }

    private static void UpdatePositionItem ( NavigationViewItem item ,
                                             string name )
    {
        item.Content = name ;
        item.ToolTip = string.Format ( CultureInfo.InvariantCulture ,
                                       DoubleClickToMoveTheDeskToPositionFormat ,
                                       name ) ;
    }

    public sealed class EventHandlers
    {
        public required MouseButtonEventHandler Sit        { get ; init ; }
        public required MouseButtonEventHandler Stand      { get ; init ; }
        public required MouseButtonEventHandler Custom1    { get ; init ; }
        public required MouseButtonEventHandler Custom2    { get ; init ; }
        public required MouseButtonEventHandler Stop       { get ; init ; }
        public required MouseButtonEventHandler Connect    { get ; init ; }
        public required MouseButtonEventHandler Disconnect { get ; init ; }
        public required MouseButtonEventHandler Close      { get ; init ; }
        public required MouseButtonEventHandler Exit       { get ; init ; }
    }
}
