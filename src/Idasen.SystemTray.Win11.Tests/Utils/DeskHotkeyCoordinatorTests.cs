using System.Reactive.Concurrency ;
using System.Reactive.Subjects ;
using FluentAssertions ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Utils ;
using NSubstitute ;
using Serilog ;

namespace Idasen.SystemTray.Win11.Tests.Utils ;

public class DeskHotkeyCoordinatorTests
{
    [ Fact ]
    public void Initialize_SettingsChangeRegistersOrUnregistersHotkeysOnDispatcher ( )
    {
        using var logger          = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var       errorManager    = Substitute.For < IErrorManager > ( ) ;
        var       changes         = new Subject < bool > ( ) ;
        var       settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        var dispatcher    = CreateDispatcher ( ) ;
        var sut = CreateSut ( logger ,
                              errorManager ,
                              settingsChanges ,
                              hotkeyManager ,
                              dispatcher ) ;

        sut.Initialize ( ) ;
        changes.OnNext ( true ) ;
        changes.OnNext ( false ) ;

        hotkeyManager.Received ( 1 ).RegisterGlobalHotkeys ( ) ;
        hotkeyManager.Received ( 1 ).UnregisterGlobalHotkeys ( ) ;
        dispatcher.Received ( 2 ).Invoke ( Arg.Any < Action > ( ) ) ;

        sut.Dispose ( ) ;
        changes.Dispose ( ) ;
    }

    [ Fact ]
    public void Initialize_StandingHotkeyInvokesAction_AndDisposeUnsubscribes ( )
    {
        using var logger          = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var       errorManager    = Substitute.For < IErrorManager > ( ) ;
        var       changes         = new Subject < bool > ( ) ;
        var       settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        var dispatcher    = CreateDispatcher ( ) ;
        var actionInvoked = false ;
        var sut = new DeskHotkeyCoordinator ( logger ,
                                              errorManager ,
                                              settingsChanges ,
                                              hotkeyManager ,
                                              Scheduler.Immediate ,
                                              dispatcher ,
                                              ( ) =>
                                              {
                                                  actionInvoked = true ;
                                                  return Task.CompletedTask ;
                                              } ,
                                              ( ) => Task.CompletedTask ,
                                              ( ) => Task.CompletedTask ,
                                              ( ) => Task.CompletedTask ) ;

        sut.Initialize ( ) ;
        hotkeyManager.StandingHotkeyPressed += Raise.Event < EventHandler < EventArgs > > ( hotkeyManager ,
                                                                                            EventArgs.Empty ) ;

        actionInvoked.Should ( ).BeTrue ( ) ;

        sut.Dispose ( ) ;
        actionInvoked = false ;
        hotkeyManager.StandingHotkeyPressed += Raise.Event < EventHandler < EventArgs > > ( hotkeyManager ,
                                                                                            EventArgs.Empty ) ;

        actionInvoked.Should ( ).BeFalse ( ) ;
        changes.Dispose ( ) ;
    }

    private static DeskHotkeyCoordinator CreateSut ( ILogger logger ,
                                                     IErrorManager errorManager ,
                                                     IObserveSettingsChanges settingsChanges ,
                                                     IHotkeyManager hotkeyManager ,
                                                     IUiDispatcher dispatcher )
    {
        return new DeskHotkeyCoordinator ( logger ,
                                           errorManager ,
                                           settingsChanges ,
                                           hotkeyManager ,
                                           Scheduler.Immediate ,
                                           dispatcher ,
                                           ( ) => Task.CompletedTask ,
                                           ( ) => Task.CompletedTask ,
                                           ( ) => Task.CompletedTask ,
                                           ( ) => Task.CompletedTask ) ;
    }

    private static IUiDispatcher CreateDispatcher ( )
    {
        var dispatcher = Substitute.For < IUiDispatcher > ( ) ;
        dispatcher.IsAvailable.Returns ( true ) ;
        dispatcher.When ( item => item.Invoke ( Arg.Any < Action > ( ) ) )
                  .Do ( call => call.Arg < Action > ( ) ( ) ) ;
        return dispatcher ;
    }
}
