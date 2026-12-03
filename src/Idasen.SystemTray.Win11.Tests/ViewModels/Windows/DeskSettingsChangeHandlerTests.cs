using System.Reactive.Concurrency ;
using System.Reactive.Subjects ;
using FluentAssertions ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.ViewModels.Windows ;
using Idasen.TestLogger ;
using NSubstitute ;

namespace Idasen.SystemTray.Win11.Tests.ViewModels.Windows ;

public sealed class DeskSettingsChangeHandlerTests : IDisposable
{
    private readonly Subject < bool > _advancedChanges = new( ) ;
    private readonly Subject < bool > _heightChanges   = new( ) ;
    private readonly Subject < bool > _lockChanges     = new( ) ;
    private readonly InMemoryLogger   _logger          = new( ) ;

    public void Dispose ( )
    {
        _advancedChanges.Dispose ( ) ;
        _lockChanges.Dispose ( ) ;
        _heightChanges.Dispose ( ) ;
        _logger.Dispose ( ) ;
    }

    [ Fact ]
    public async Task LockChange_WhenLocked_LocksDesk ( )
    {
        var uiDeskManager = Substitute.For < IUiDeskManager > ( ) ;
        uiDeskManager.MoveLockAsync ( ).Returns ( Task.CompletedTask ) ;

        using var sut = CreateSut ( uiDeskManager ,
                                    ( ) => { } ) ;
        sut.Subscribe ( ) ;

        _lockChanges.OnNext ( true ) ;
        await Task.Yield ( ) ;

        await uiDeskManager.Received ( 1 ).MoveLockAsync ( ) ;
    }

    [ Fact ]
    public async Task LockChange_WhenUnlocked_UnlocksDesk ( )
    {
        var uiDeskManager = Substitute.For < IUiDeskManager > ( ) ;
        uiDeskManager.MoveUnlockAsync ( ).Returns ( Task.CompletedTask ) ;

        using var sut = CreateSut ( uiDeskManager ,
                                    ( ) => { } ) ;
        sut.Subscribe ( ) ;

        _lockChanges.OnNext ( false ) ;
        await Task.Yield ( ) ;

        await uiDeskManager.Received ( 1 ).MoveUnlockAsync ( ) ;
    }

    [ Fact ]
    public void HeightChange_InvokesRefresh ( )
    {
        var refreshCount  = 0 ;
        var uiDeskManager = Substitute.For < IUiDeskManager > ( ) ;

        using var sut = CreateSut ( uiDeskManager ,
                                    ( ) => refreshCount ++ ) ;
        sut.Subscribe ( ) ;

        _heightChanges.OnNext ( true ) ;

        refreshCount.Should ( ).Be ( 1 ) ;
    }

    [ Fact ]
    public async Task AdvancedChange_DisconnectsAndReconnectsAfterDelay ( )
    {
        var delayRequested = TimeSpan.Zero ;
        var uiDeskManager  = Substitute.For < IUiDeskManager > ( ) ;
        uiDeskManager.DisconnectAsync ( ).Returns ( Task.CompletedTask ) ;
        uiDeskManager.AutoConnectAsync ( ).Returns ( Task.CompletedTask ) ;

        var settingsChanges = CreateSettingsChanges ( ) ;
        using var sut = new DeskSettingsChangeHandler (
                                                       settingsChanges ,
                                                       Scheduler.Immediate ,
                                                       uiDeskManager ,
                                                       _logger.Logger ,
                                                       ( ) => { } ,
                                                       delay =>
                                                       {
                                                           delayRequested = delay ;
                                                           return Task.CompletedTask ;
                                                       } ) ;
        sut.Subscribe ( ) ;

        _advancedChanges.OnNext ( true ) ;
        await Task.Yield ( ) ;

        delayRequested.Should ( ).Be ( TimeSpan.FromSeconds ( 3 ) ) ;
        await uiDeskManager.Received ( 1 ).DisconnectAsync ( ) ;
        await uiDeskManager.Received ( 1 ).AutoConnectAsync ( ) ;
    }

    private DeskSettingsChangeHandler CreateSut (
        IUiDeskManager uiDeskManager ,
        Action heightChanged )
    {
        return new DeskSettingsChangeHandler (
                                              CreateSettingsChanges ( ) ,
                                              Scheduler.Immediate ,
                                              uiDeskManager ,
                                              _logger.Logger ,
                                              heightChanged ) ;
    }

    private IObserveSettingsChanges CreateSettingsChanges ( )
    {
        var changes = Substitute.For < IObserveSettingsChanges > ( ) ;
        changes.AdvancedSettingsChanged.Returns ( _advancedChanges ) ;
        changes.LockSettingsChanged.Returns ( _lockChanges ) ;
        changes.HeightSettingsChanged.Returns ( _heightChanges ) ;
        return changes ;
    }
}
