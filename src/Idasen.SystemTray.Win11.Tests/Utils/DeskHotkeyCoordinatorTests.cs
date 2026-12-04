using System.Reactive.Concurrency ;
using System.Reactive.Subjects ;
using FluentAssertions ;
using Idasen.BluetoothLE.Linak.Interfaces ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Utils ;
using Idasen.TestLogger ;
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

    [ Fact ]
    public void Initialize_AllHotkeyEventsInvokeTheirMatchingActions ( )
    {
        using var logger = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var errorManager = Substitute.For < IErrorManager > ( ) ;
        var changes = new Subject < bool > ( ) ;
        var settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        var invokedActions = new List < string > ( ) ;
        var sut = new DeskHotkeyCoordinator ( logger ,
                                              errorManager ,
                                              settingsChanges ,
                                              hotkeyManager ,
                                              Scheduler.Immediate ,
                                              CreateDispatcher ( ) ,
                                              () => RecordAction ( invokedActions , "standing" ) ,
                                              () => RecordAction ( invokedActions , "seating" ) ,
                                              () => RecordAction ( invokedActions , "custom1" ) ,
                                              () => RecordAction ( invokedActions , "custom2" ) ) ;
        sut.Initialize ( ) ;

        RaiseHotkey ( hotkeyManager , "Standing" ) ;
        RaiseHotkey ( hotkeyManager , "Seating" ) ;
        RaiseHotkey ( hotkeyManager , "Custom1" ) ;
        RaiseHotkey ( hotkeyManager , "Custom2" ) ;

        invokedActions.Should ( ).Equal ( "standing" , "seating" , "custom1" , "custom2" ) ;
        errorManager.DidNotReceive ( ).PublishForMessage ( Arg.Any < string > ( ) , Arg.Any < string > ( ) ) ;

        sut.Dispose ( ) ;
        changes.Dispose ( ) ;
    }

    [ Fact ]
    public void Initialize_HotkeyActionsFail_PublishesPositionSpecificErrors ( )
    {
        using var logger = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var errorManager = Substitute.For < IErrorManager > ( ) ;
        var changes = new Subject < bool > ( ) ;
        var settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        var sut = new DeskHotkeyCoordinator ( logger ,
                                              errorManager ,
                                              settingsChanges ,
                                              hotkeyManager ,
                                              Scheduler.Immediate ,
                                              CreateDispatcher ( ) ,
                                              () => Task.FromException ( new InvalidOperationException ( "stand failed" ) ) ,
                                              () => Task.FromException ( new InvalidOperationException ( "sit failed" ) ) ,
                                              () => Task.FromException ( new InvalidOperationException ( "custom1 failed" ) ) ,
                                              () => Task.FromException ( new InvalidOperationException ( "custom2 failed" ) ) ) ;
        sut.Initialize ( ) ;

        RaiseHotkey ( hotkeyManager , "Standing" ) ;
        RaiseHotkey ( hotkeyManager , "Seating" ) ;
        RaiseHotkey ( hotkeyManager , "Custom1" ) ;
        RaiseHotkey ( hotkeyManager , "Custom2" ) ;

        errorManager.Received ( 1 ).PublishForMessage ( "Failed to move desk to standing position: stand failed" ,
                                                        Arg.Any < string > ( ) ) ;
        errorManager.Received ( 1 ).PublishForMessage ( "Failed to move desk to seating position: sit failed" ,
                                                        Arg.Any < string > ( ) ) ;
        errorManager.Received ( 1 ).PublishForMessage ( "Failed to move desk to Custom 1 position: custom1 failed" ,
                                                        Arg.Any < string > ( ) ) ;
        errorManager.Received ( 1 ).PublishForMessage ( "Failed to move desk to Custom 2 position: custom2 failed" ,
                                                        Arg.Any < string > ( ) ) ;

        sut.Dispose ( ) ;
        changes.Dispose ( ) ;
    }

    [ Fact ]
    public void Initialize_CanceledHotkeyAction_DoesNotPublishError ( )
    {
        using var logger = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var errorManager = Substitute.For < IErrorManager > ( ) ;
        var changes = new Subject < bool > ( ) ;
        var settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        var sut = new DeskHotkeyCoordinator ( logger ,
                                              errorManager ,
                                              settingsChanges ,
                                              hotkeyManager ,
                                              Scheduler.Immediate ,
                                              CreateDispatcher ( ) ,
                                              () => Task.FromCanceled ( new CancellationToken ( true ) ) ,
                                              () => Task.CompletedTask ,
                                              () => Task.CompletedTask ,
                                              () => Task.CompletedTask ) ;
        sut.Initialize ( ) ;

        RaiseHotkey ( hotkeyManager , "Standing" ) ;

        errorManager.DidNotReceive ( ).PublishForMessage ( Arg.Any < string > ( ) , Arg.Any < string > ( ) ) ;

        sut.Dispose ( ) ;
        changes.Dispose ( ) ;
    }

    [ Fact ]
    public void Initialize_SettingsChangeWithoutDispatcher_DoesNotChangeHotkeyRegistration ( )
    {
        using var logger = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var errorManager = Substitute.For < IErrorManager > ( ) ;
        var changes = new Subject < bool > ( ) ;
        var settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        var dispatcher = Substitute.For < IUiDispatcher > ( ) ;
        dispatcher.IsAvailable.Returns ( false ) ;
        var sut = CreateSut ( logger ,
                              errorManager ,
                              settingsChanges ,
                              hotkeyManager ,
                              dispatcher ) ;
        sut.Initialize ( ) ;

        changes.OnNext ( true ) ;
        changes.OnNext ( false ) ;

        hotkeyManager.DidNotReceive ( ).RegisterGlobalHotkeys ( ) ;
        hotkeyManager.DidNotReceive ( ).UnregisterGlobalHotkeys ( ) ;
        dispatcher.DidNotReceive ( ).Invoke ( Arg.Any < Action > ( ) ) ;

        sut.Dispose ( ) ;
        changes.Dispose ( ) ;
    }

    [ Fact ]
    public void Initialize_RegistrationThrows_LogsFailureAndKeepsSettingsStreamAlive ( )
    {
        using var logger = new InMemoryLogger ( ) ;
        var errorManager = Substitute.For < IErrorManager > ( ) ;
        var changes = new Subject < bool > ( ) ;
        var settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        hotkeyManager.When ( manager => manager.RegisterGlobalHotkeys ( ) )
                     .Do ( _ => throw new InvalidOperationException ( "registration failed" ) ) ;
        var dispatcher = CreateDispatcher ( ) ;
        var sut = CreateSut ( logger.Logger ,
                              errorManager ,
                              settingsChanges ,
                              hotkeyManager ,
                              dispatcher ) ;
        sut.Initialize ( ) ;

        var act = () => changes.OnNext ( true ) ;
        act.Should ( ).NotThrow ( ) ;

        logger.Contains ( "Failed to handle hotkey settings change" ).Should ( ).BeTrue ( ) ;
        hotkeyManager.Received ( 1 ).RegisterGlobalHotkeys ( ) ;
        sut.Dispose ( ) ;
        changes.Dispose ( ) ;
    }

    [ Fact ]
    public void Dispose_UnsubscribesFromSettingsChangesAndIsIdempotent ( )
    {
        using var logger = new LoggerConfiguration ( ).CreateLogger ( ) ;
        var errorManager = Substitute.For < IErrorManager > ( ) ;
        var changes = new Subject < bool > ( ) ;
        var settingsChanges = Substitute.For < IObserveSettingsChanges > ( ) ;
        settingsChanges.HotkeySettingsChanged.Returns ( changes ) ;
        var hotkeyManager = Substitute.For < IHotkeyManager > ( ) ;
        var dispatcher = CreateDispatcher ( ) ;
        var sut = CreateSut ( logger ,
                              errorManager ,
                              settingsChanges ,
                              hotkeyManager ,
                              dispatcher ) ;
        sut.Initialize ( ) ;
        sut.Dispose ( ) ;
        sut.Dispose ( ) ;

        changes.OnNext ( true ) ;

        dispatcher.DidNotReceive ( ).Invoke ( Arg.Any < Action > ( ) ) ;
        hotkeyManager.DidNotReceive ( ).RegisterGlobalHotkeys ( ) ;
        changes.Dispose ( ) ;
    }

    private static Task RecordAction ( List < string > invokedActions ,
                                       string            action )
    {
        invokedActions.Add ( action ) ;
        return Task.CompletedTask ;
    }

    private static void RaiseHotkey ( IHotkeyManager hotkeyManager ,
                                      string          hotkey )
    {
        switch ( hotkey )
        {
            case "Standing":
                hotkeyManager.StandingHotkeyPressed += Raise.Event < EventHandler < EventArgs > > ( hotkeyManager ,
                                                                                                    EventArgs.Empty ) ;
                break ;
            case "Seating":
                hotkeyManager.SeatingHotkeyPressed += Raise.Event < EventHandler < EventArgs > > ( hotkeyManager ,
                                                                                                   EventArgs.Empty ) ;
                break ;
            case "Custom1":
                hotkeyManager.Custom1HotkeyPressed += Raise.Event < EventHandler < EventArgs > > ( hotkeyManager ,
                                                                                                   EventArgs.Empty ) ;
                break ;
            case "Custom2":
                hotkeyManager.Custom2HotkeyPressed += Raise.Event < EventHandler < EventArgs > > ( hotkeyManager ,
                                                                                                   EventArgs.Empty ) ;
                break ;
            default:
                throw new ArgumentOutOfRangeException ( nameof ( hotkey ) ,
                                                        hotkey ,
                                                        "Unknown hotkey." ) ;
        }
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
