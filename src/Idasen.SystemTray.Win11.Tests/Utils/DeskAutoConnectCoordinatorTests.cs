using FluentAssertions ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.TraySettings ;
using Idasen.SystemTray.Win11.Utils ;
using NSubstitute ;
using Serilog ;
using Wpf.Ui.Controls ;

#pragma warning disable CA2012 // Use ValueTasks correctly - disabled for test mocking

namespace Idasen.SystemTray.Win11.Tests.Utils ;

public class DeskAutoConnectCoordinatorTests
{
    [ Fact ]
    public async Task RunAsync_WhenHotkeysEnabled_RegistersBeforeDelayAndConnection ( )
    {
        var             calls           = new List < string > ( ) ;
        await using var logger          = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var             settingsManager = Substitute.For < ISettingsManager > ( ) ;
        var             settings        = new Settings
        {
            HotkeySettings =
            {
                GlobalHotkeysEnabled = true
            }
        } ;
        settingsManager.CurrentSettings.Returns ( settings ) ;
        settingsManager.LoadAsync ( Arg.Any < CancellationToken > ( ) )
                       .Returns ( _ =>
                                  {
                                      calls.Add ( "load" ) ;
                                      return ValueTask.CompletedTask ;
                                  } ) ;

        var deskConnectionManager = Substitute.For < IDeskConnectionManager > ( ) ;
        deskConnectionManager.ConnectAsync ( Arg.Any < CancellationToken > ( ) )
                             .Returns ( _ =>
                                        {
                                            calls.Add ( "connect" ) ;
                                            return Task.CompletedTask ;
                                        } ) ;
        var notificationManager = Substitute.For < IDeskNotificationManager > ( ) ;
        notificationManager.When ( manager => manager.ShowNotification ( Arg.Any < string > ( ) ,
                                                                         Arg.Any < string > ( ) ,
                                                                         Arg.Any < InfoBarSeverity > ( ) ) )
                           .Do ( _ => calls.Add ( "notification" ) ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        hotkeyManager.When ( manager => manager.RegisterGlobalHotkeys ( ) )
                     .Do ( _ => calls.Add ( "register" ) ) ;
        var uiDispatcher = Substitute.For < IUiDispatcher > ( ) ;
        uiDispatcher.IsAvailable.Returns ( true ) ;
        uiDispatcher.InvokeAsync ( Arg.Any < Action > ( ) )
                    .Returns ( call =>
                               {
                                   calls.Add ( "dispatch" ) ;
                                   call.Arg < Action > ( ) ( ) ;
                                   return Task.CompletedTask ;
                               } ) ;
        var asyncDelay = Substitute.For < IAsyncDelay > ( ) ;
        asyncDelay.DelayAsync ( Arg.Any < TimeSpan > ( ) ,
                                Arg.Any < CancellationToken > ( ) )
                  .Returns ( call =>
                             {
                                 calls.Add ( "delay" ) ;
                                 call.ArgAt < TimeSpan > ( 0 ).Should ( ).Be ( TimeSpan.FromSeconds ( 3 ) ) ;
                                 return Task.CompletedTask ;
                             } ) ;

        var sut = new DeskAutoConnectCoordinator ( logger ,
                                                   settingsManager ,
                                                   deskConnectionManager ,
                                                   notificationManager ,
                                                   hotkeyManager ,
                                                   uiDispatcher ,
                                                   asyncDelay ) ;
        using var cancellation = new CancellationTokenSource ( ) ;

        await sut.RunAsync ( cancellation.Token ) ;

        calls.Should ( ).Equal ( "load" ,
                                 "dispatch" ,
                                 "register" ,
                                 "delay" ,
                                 "notification" ,
                                 "connect" ) ;
        await deskConnectionManager.Received ( 1 ).ConnectAsync ( cancellation.Token ) ;
        notificationManager.Received ( 1 ).ShowNotification ( "Auto Connect" ,
                                                              "Trying to auto connect to Idasen Desk..." ,
                                                              InfoBarSeverity.Informational ) ;
    }

    [ Fact ]
    public async Task RunAsync_WhenHotkeysDisabled_SkipsRegistration ( )
    {
        await using var logger          = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var             settingsManager = Substitute.For < ISettingsManager > ( ) ;
        var             settings        = new Settings
        {
            HotkeySettings =
            {
                GlobalHotkeysEnabled = false
            }
        } ;
        settingsManager.CurrentSettings.Returns ( settings ) ;
        var deskConnectionManager = Substitute.For < IDeskConnectionManager > ( ) ;
        var notificationManager   = Substitute.For < IDeskNotificationManager > ( ) ;
        var hotkeyManager         = Substitute.For < IHotkeyManager > ( ) ;
        var uiDispatcher          = Substitute.For < IUiDispatcher > ( ) ;
        var asyncDelay            = Substitute.For < IAsyncDelay > ( ) ;
        asyncDelay.DelayAsync ( Arg.Any < TimeSpan > ( ) ,
                                Arg.Any < CancellationToken > ( ) )
                  .Returns ( Task.CompletedTask ) ;

        var sut = new DeskAutoConnectCoordinator ( logger ,
                                                   settingsManager ,
                                                   deskConnectionManager ,
                                                   notificationManager ,
                                                   hotkeyManager ,
                                                   uiDispatcher ,
                                                   asyncDelay ) ;

        await sut.RunAsync ( CancellationToken.None ) ;

        hotkeyManager.DidNotReceive ( ).RegisterGlobalHotkeys ( ) ;
        await uiDispatcher.DidNotReceive ( ).InvokeAsync ( Arg.Any < Action > ( ) ) ;
        await deskConnectionManager.Received ( 1 ).ConnectAsync ( Arg.Any < CancellationToken > ( ) ) ;
    }
}
