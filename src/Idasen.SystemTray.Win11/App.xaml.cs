using System.Diagnostics.CodeAnalysis ;
using System.IO.Abstractions ;
using System.Net.Http ;
using System.Reactive.Concurrency ;
using Autofac ;
using Autofac.Extensions.DependencyInjection ;
using AutofacSerilogIntegration ;
using Idasen.Aop ;
using Idasen.BluetoothLE.Core ;
using Idasen.BluetoothLE.Linak ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.Launcher ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Services ;
using Idasen.SystemTray.Win11.TraySettings ;
using Idasen.SystemTray.Win11.Utils ;
using Idasen.SystemTray.Win11.Utils.Bluetooth ;
using Idasen.SystemTray.Win11.Utils.Converters ;
using Idasen.SystemTray.Win11.Utils.Exceptions ;
using Idasen.SystemTray.Win11.Utils.Icons ;
using Idasen.SystemTray.Win11.Utils.Validation ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;
using Idasen.SystemTray.Win11.ViewModels.Windows ;
using Idasen.SystemTray.Win11.Views.Pages ;
using Idasen.SystemTray.Win11.Views.Windows ;
using Microsoft.Extensions.Configuration ;
using Microsoft.Extensions.DependencyInjection ;
using Microsoft.Extensions.Hosting ;
using Serilog ;
using Wpf.Ui ;
using Wpf.Ui.Abstractions ;
using Wpf.Ui.Tray.Controls ;
using ILogger = Serilog.ILogger ;

namespace Idasen.SystemTray.Win11 ;

/// <summary>
///     Interaction logic for App.xaml
/// </summary>
[ ExcludeFromCodeCoverage ]
public partial class App
{
    // Generic Host with explicit configuration pipeline ensuring single-file friendly base path
    private static readonly IHost Host = Microsoft.Extensions.Hosting.Host
                                                  .CreateDefaultBuilder ( )
                                                  .ConfigureAppConfiguration ( GetBasePath )
                                                  .UseServiceProviderFactory ( new AutofacServiceProviderFactory ( ) )
                                                  .ConfigureContainer < ContainerBuilder > ( builder =>
                                                                                             {
                                                                                                 // Register Serilog logger instance for DI
                                                                                                 builder
                                                                                                    .RegisterLogger ( LoggerProvider
                                                                                                                         .CreateLogger ( AppContext
                                                                                                                                            .BaseDirectory ) ) ;
                                                                                                 builder
                                                                                                    .RegisterModule <
                                                                                                         BluetoothLEAop > ( ) ;
                                                                                                 builder
                                                                                                    .RegisterModule <
                                                                                                         BluetoothLECoreModule > ( ) ;
                                                                                                 builder
                                                                                                    .RegisterModule <
                                                                                                         BluetoothLELinakModule > ( ) ;
                                                                                             } )
                                                  .ConfigureServices ( ( _ ,
                                                                         services ) =>
                                                                       {
                                                                           services
                                                                              .AddHostedService <
                                                                                   ApplicationHostService > ( ) ;

                                                                           // Page resolver service
                                                                           services
                                                                              .AddSingleton <
                                                                                   INavigationViewPageProvider ,
                                                                                   PageService > ( ) ;
                                                                           services
                                                                              .AddSingleton < INavigationService ,
                                                                                   NavigationService > ( ) ;

                                                                           // Theme manipulation
                                                                           services
                                                                              .AddSingleton < IThemeService ,
                                                                                   ThemeService > ( ) ;

                                                                           // TaskBar manipulation
                                                                           services
                                                                              .AddSingleton < ITaskBarService ,
                                                                                   TaskBarService > ( ) ;

                                                                           // Main window with navigation
                                                                           services
                                                                              .AddSingleton < INavigationWindow ,
                                                                                   IdasenDeskWindow > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   UpdateAvailableViewModel > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   IdasenDeskWindowViewModel > ( ) ;
                                                                           services.AddSingleton < IProcessLauncher ,
                                                                               ProcessLauncher > ( ) ;
                                                                           services.AddSingleton < IDonateService ,
                                                                               DonateService > ( ) ;
                                                                           services.AddSingleton < HomePage > ( ) ;
                                                                           services
                                                                              .AddSingleton < DashboardViewModel > ( ) ;
                                                                           services.AddSingleton < StatusPage > ( ) ;
                                                                           services
                                                                              .AddSingleton < StatusViewModel > ( ) ;
                                                                           services.AddSingleton < SettingsPage > ( ) ;
                                                                           services
                                                                              .AddSingleton < SettingsViewModel > ( ) ;
                                                                           services.AddSingleton < HttpClient > ( _ =>
                                                                                                                  {
                                                                                                                      var
                                                                                                                          client =
                                                                                                                              new
                                                                                                                                  HttpClient
                                                                                                                                  {
                                                                                                                                      BaseAddress =
                                                                                                                                          new
                                                                                                                                              Uri ( "https://api.github.com/" ) ,
                                                                                                                                      Timeout =
                                                                                                                                          TimeSpan
                                                                                                                                             .FromSeconds ( 10 )
                                                                                                                                  } ;
                                                                                                                      client
                                                                                                                         .DefaultRequestHeaders
                                                                                                                         .UserAgent
                                                                                                                         .ParseAdd ( "Idasen-Desk" ) ;
                                                                                                                      return
                                                                                                                          client ;
                                                                                                                  } ) ;
                                                                           services
                                                                              .AddSingleton < IUpdateAvailableState ,
                                                                                   UpdateAvailableState > ( ) ;
                                                                           services
                                                                              .AddSingleton < ILatestReleaseLinkService
                                                                                  ,
                                                                                   LatestReleaseLinkService > ( ) ;
                                                                           services
                                                                              .AddHostedService <
                                                                                   GitHubReleaseVersionService > ( ) ;
                                                                           services
                                                                              .AddSingleton < IVersionProvider ,
                                                                                   VersionProvider > ( ) ;
                                                                           services
                                                                              .AddSingleton < INotifications ,
                                                                                   Notifications > ( ) ;
                                                                           services
                                                                              .AddSingleton < IToastService ,
                                                                                   ToastService > ( ) ;
                                                                           services
                                                                              .AddSingleton < SettingsChanges > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   IObserveSettingsChanges > ( GetSettingsChanged ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   INotifySettingsChanges > ( GetSettingsChanged ) ;
                                                                           services
                                                                              .AddSingleton < ISettingsManager ,
                                                                                   SettingsManager > ( ) ;
                                                                           services
                                                                              .AddSingleton < ILoggingSettingsManager ,
                                                                                   LoggingSettingsManager > ( ) ;
                                                                           services
                                                                              .AddSingleton < ICommonApplicationData ,
                                                                                   CommonApplicationData > ( ) ;
                                                                           services
                                                                              .AddSingleton < ISettingsStorage ,
                                                                                   SettingsStorage > ( ) ;
                                                                           services
                                                                              .AddSingleton < ITaskbarIconProvider ,
                                                                                   TaskbarIconProvider > ( ) ;
                                                                           services
                                                                              .AddSingleton < IHotkeyManager ,
                                                                                   HotkeyManager > ( ) ;
                                                                           services
                                                                              .AddSingleton < IStatusBarManager ,
                                                                                   StatusBarManager > ( ) ;
                                                                           services
                                                                              .AddSingleton < IDeskMovementManager ,
                                                                                   DeskMovementManager > ( ) ;
                                                                           services
                                                                              .AddSingleton < IDeskConnectionManager ,
                                                                                   DeskConnectionManager > ( ) ;
                                                                           services
                                                                              .AddSingleton < IDeskNotificationManager ,
                                                                                   DeskNotificationManager > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   IDeskReadyManager > ( provider =>
                                                                                                         {
                                                                                                             var
                                                                                                                 logger =
                                                                                                                     provider
                                                                                                                        .GetRequiredService
                                                                                                                             < ILogger > ( ) ;
                                                                                                             var
                                                                                                                 settingsManager =
                                                                                                                     provider
                                                                                                                        .GetRequiredService
                                                                                                                             < ISettingsManager > ( ) ;
                                                                                                             var
                                                                                                                 iconProvider =
                                                                                                                     provider
                                                                                                                        .GetRequiredService
                                                                                                                             < ITaskbarIconProvider > ( ) ;
                                                                                                             var
                                                                                                                 notificationManager =
                                                                                                                     provider
                                                                                                                        .GetRequiredService
                                                                                                                             < IDeskNotificationManager > ( ) ;
                                                                                                             var
                                                                                                                 connectionManager =
                                                                                                                     provider
                                                                                                                        .GetRequiredService
                                                                                                                             < IDeskConnectionManager > ( ) ;

                                                                                                             return new
                                                                                                                 DeskReadyManager ( logger ,
                                                                                                                                    settingsManager ,
                                                                                                                                    iconProvider ,
                                                                                                                                    notificationManager ,
                                                                                                                                    connectionManager ) ;
                                                                                                         } ) ;
                                                                           services
                                                                              .AddSingleton < IUiDispatcher ,
                                                                                   WpfUiDispatcher > ( ) ;
                                                                           services
                                                                              .AddSingleton < IAsyncDelay ,
                                                                                   AsyncDelay > ( ) ;
                                                                           services
                                                                              .AddSingleton < IUiDeskManager ,
                                                                                   UiDeskManager > ( ) ;
                                                                           services
                                                                              .AddSingleton < IDynamicIconCreator ,
                                                                                   DynamicIconCreator > ( ) ;
                                                                           services.AddSingleton ( _ =>
                                                                                                       CreateScheduler ( ) ) ;
                                                                           services
                                                                              .AddSingleton ( CreateTaskbarIconProvider ) ;
                                                                           services
                                                                              .AddTransient < IDeviceNameConverter ,
                                                                                   DeviceNameConverter > ( ) ;
                                                                           services
                                                                              .AddTransient < IDoubleToUIntConverter ,
                                                                                   DoubleToUIntConverter > ( ) ;
                                                                           services
                                                                              .AddTransient < IStringToUIntConverter ,
                                                                                   StringToUIntConverter > ( ) ;
                                                                           services
                                                                              .AddTransient <
                                                                                   IDeviceAddressToULongConverter ,
                                                                                   DeviceAddressToULongConverter > ( ) ;
                                                                           services
                                                                              .AddTransient < IConverters ,
                                                                                   Converters > ( ) ;
                                                                           services.AddSingleton ( provider =>
                                                                                                       new Func <
                                                                                                           IDeskProvider > ( provider
                                                                                                                                .GetRequiredService
                                                                                                                                 < IDeskProvider > ) ) ;
                                                                           services
                                                                              .AddSingleton < IFileSystem ,
                                                                                   FileSystem > ( ) ;
                                                                           services
                                                                              .AddTransient < IThemeSwitcher ,
                                                                                   ThemeSwitcher > ( ) ;
                                                                           services
                                                                              .AddTransient < ISettingsSynchronizer ,
                                                                                   SettingsSynchronizer > ( ) ;
                                                                           services
                                                                              .AddSingleton < IHeightSettingsValidator ,
                                                                                   HeightSettingsValidator > ( ) ;
                                                                           // Composite settings service that combines settings-related dependencies
                                                                           services
                                                                              .AddSingleton < ISettingsService ,
                                                                                   SettingsService > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   IBluetoothReconnectStrategy ,
                                                                                   ExponentialBackoffReconnectStrategy > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   IBluetoothConnectionMonitor > ( provider =>
                                                                                                                   {
                                                                                                                       var
                                                                                                                           logger =
                                                                                                                               provider
                                                                                                                                  .GetRequiredService
                                                                                                                                       < ILogger > ( ) ;
                                                                                                                       return
                                                                                                                           new
                                                                                                                               BluetoothConnectionMonitor (
                                                                                                                                                           logger ) ;
                                                                                                                   } ) ;
                                                                           services
                                                                              .AddSingleton < IApplicationThemeManager ,
                                                                                   MyApplicationThemeManager > ( ) ;
                                                                           // Power events wrapper used by resume theme restore
                                                                           services
                                                                              .AddSingleton < IPowerEvents ,
                                                                                   PowerEventsWrapper > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                   ThemeRestoreOnResume > ( ) ;
                                                                           services
                                                                              .AddHostedService <
                                                                                   ThemeRestoreActivator > ( ) ;
                                                                           services
                                                                              .AddTransient <
                                                                                   IThemeRestoreWithDelayOnResume ,
                                                                                   ThemeRestoreWithDelayOnResume > ( ) ;
                                                                           services
                                                                              .AddSingleton <
                                                                                       Func < TimerCallback , object ? ,
                                                                                           TimeSpan , TimeSpan ,
                                                                                           ITimer > >
                                                                                   ( _ => ( callback , state , dueTime ,
                                                                                            period )
                                                                                              => new Timer ( callback ,
                                                                                                             state ,
                                                                                                             dueTime ,
                                                                                                             period ) ) ;
                                                                           services.AddSingleton ( _ =>
                                                                                                       CreateMainWindow ( ) ) ;
                                                                           services
                                                                              .AddSingleton < IAssemblyVersionProvider ,
                                                                                   AssemblyVersionProvider > ( ) ;
                                                                           services
                                                                              .AddSingleton < IAvailableKeysProvider ,
                                                                                   AvailableKeysProvider > ( ) ;
                                                                       } ).Build ( ) ;

    private static Mutex ? _singleInstanceMutex ;
    private static bool    _ownsSingleInstanceMutex ;

    private readonly ILogger _logger = LoggerProvider.CreateLogger ( AppContext.BaseDirectory ) ;

    static App ( )
    {
        Log.Logger = GetLogger ( ) ;
    }

    private static Window CurrentWindow =>
        Current.MainWindow ?? throw new InvalidOperationException ( "Can't find the main window!" ) ;

    private static SettingsChanges GetSettingsChanged ( IServiceProvider provider )
    {
        return provider.GetService < SettingsChanges > ( ) ??
               throw new InvalidOperationException ( $"Failed to resolve {nameof ( SettingsChanges )}" ) ;
    }

    private static TaskPoolScheduler CreateScheduler ( )
    {
        return TaskPoolScheduler.Default ;
    }

    private static IMainWindow CreateMainWindow ( )
    {
        return Current.MainWindow as IdasenDeskWindow ??
               throw new InvalidOperationException ( $"Failed to resolve: {nameof ( IMainWindow )}" ) ;
    }

    private static ITaskbarIconProvider CreateTaskbarIconProvider ( IServiceProvider services )
    {
        var scheduler = services.GetRequiredService < IScheduler > ( ) ;
        var creator   = services.GetRequiredService < IDynamicIconCreator > ( ) ;
        var manager   = services.GetRequiredService < ISettingsManager > ( ) ;

        return new TaskbarIconProvider ( scheduler ,
                                         creator ,
                                         manager ) ;
    }

    /// <summary>
    ///     Gets registered service.
    /// </summary>
    /// <typeparam name="T">Type of the service to get.</typeparam>
    /// <returns>Instance of the service or <see langword="null" />.</returns>
    public static T ? GetService < T > ( )
        where T : class
    {
        return Host.Services.GetService ( typeof ( T ) ) as T ;
    }

    /// <summary>
    ///     Occurs when the application is loading.
    /// </summary>
    private async void OnStartup ( object sender ,
                                   StartupEventArgs args )
    {
        try
        {
            if ( ! EnsureSingleInstance ( ) )
            {
                HandleApplicationAlreadyRunning ( ) ;

                return ;
            }

            await HandleStartingApplication ( ) ;

            await HandleInitializingApplication ( ) ;

            var versionProvider = GetVersionProvider ( ) ;

            _logger.Information ( "##### Idasen.SystemTray {Version}" ,
                                  versionProvider.GetVersion ( ) ) ;
        }
        catch ( Exception ex )
        {
            _logger.Error ( ex ,
                            "Failed to start application" ) ;

            // Show critical error to user and exit
            MessageBox.Show ( $"Failed to start application: {ex.Message}\n\nPlease check the logs for more details." ,
                              "Startup Error" ,
                              MessageBoxButton.OK ,
                              MessageBoxImage.Error ) ;

            // Exit the application since startup failed
            Shutdown ( 1 ) ;
        }
    }

    private static async Task HandleInitializingApplication ( )
    {
        var notifyIcon = FindNotifyIcon ( ) ;

        var main = GetService < IdasenDeskWindowViewModel > ( ) ;

        main!.Initialize ( notifyIcon ) ;

        var settings = GetService < SettingsViewModel > ( ) ;

        await settings!.InitializeAsync ( CancellationToken.None ) ;
    }

    private async Task HandleStartingApplication ( )
    {
        await Host.StartAsync ( ) ;

        UnhandledExceptionsHandler.RegisterGlobalExceptionHandling ( ) ;

        _logger.Information ( "##### Startup..." ) ;

        var environmentName =
            Environment.GetEnvironmentVariable ( "DOTNET_ENVIRONMENT" ) ??
            Environment.GetEnvironmentVariable ( "ASPNETCORE_ENVIRONMENT" ) ??
            "Production" ;

        _logger.Information ( "BaseDirectory={BaseDirectory}, EnvironmentName={EnvironmentName}" ,
                              AppContext.BaseDirectory ,
                              environmentName ) ;
    }

    private void HandleApplicationAlreadyRunning ( )
    {
        _logger.Information ( "##### Application already running!" ) ;
        Current.Shutdown ( ) ;
    }

    private bool EnsureSingleInstance ( )
    {
        var mutexName = $"Global\\{AppConfiguration.Application.Name}_SingleInstance" ;

        try
        {
            return CreatedNewMutex ( mutexName ) ;
        }
        catch ( Exception ex )
        {
            _logger.Error ( ex ,
                            "Failed to create/open single-instance mutex {MutexName}" ,
                            mutexName ) ;
            return true ;
        }
    }

    private static bool CreatedNewMutex ( string mutexName )
    {
        _singleInstanceMutex = new Mutex ( true ,
                                           mutexName ,
                                           out var createdNew ) ;
        _ownsSingleInstanceMutex = createdNew ;

        return createdNew ;
    }

    private static IVersionProvider GetVersionProvider ( )
    {
        return GetService < IVersionProvider > ( ) ??
               throw new InvalidOperationException ( $"Failed to resolve: {nameof ( IVersionProvider )}" ) ;
    }

    private static ILogger GetLogger ( )
    {
        return GetService < ILogger > ( ) ??
               throw new InvalidOperationException ( $"Failed to resolve: {nameof ( ILogger )}" ) ;
    }

    /// <summary>
    ///     Occurs when the application is closing.
    /// </summary>
    private async void OnExit ( object sender ,
                                ExitEventArgs e )
    {
        try
        {
            _logger.Information ( "##### Exiting..." ) ;

            // Mutex ownership is thread-affine, so release it before the shutdown await.
            ReleaseSingleInstanceMutex ( ) ;

            await Host.StopAsync ( ) ;

            _logger.Information ( "##### Stopped." ) ;
        }
        catch ( Exception ex )
        {
            _logger.Error ( ex ,
                            "Failed to stop application" ) ;
        }
    }

    private static NotifyIcon FindNotifyIcon ( )
    {
        if ( ! CurrentWindow.CheckAccess ( ) ) return CurrentWindow.Dispatcher.Invoke ( FindNotifyIcon ) ;

        return CurrentWindow is IdasenDeskWindow deskWindow
                   ? deskWindow.TrayIcon
                   : throw new
                         InvalidOperationException ( $"The main window is not a {nameof ( IdasenDeskWindow )}." ) ;
    }

    private static void GetBasePath ( IConfigurationBuilder c )
    {
        c.SetBasePath ( AppContext.BaseDirectory ??
                        throw new InvalidOperationException ( "Couldn't get directory name from entry assembly" ) ) ;
    }

    private static void ReleaseSingleInstanceMutex ( )
    {
        try
        {
            if ( _ownsSingleInstanceMutex )
                _singleInstanceMutex?.ReleaseMutex ( ) ;
        }
        catch ( Exception ex )
        {
            Log.Warning ( ex ,
                          "Failed to release single instance mutex" ) ;
        }
        finally
        {
            _singleInstanceMutex?.Dispose ( ) ;
            _singleInstanceMutex     = null ;
            _ownsSingleInstanceMutex = false ;
        }
    }
}
