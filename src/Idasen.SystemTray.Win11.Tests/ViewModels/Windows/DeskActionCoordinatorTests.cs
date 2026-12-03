using FluentAssertions ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.ViewModels.Windows ;
using NSubstitute ;

namespace Idasen.SystemTray.Win11.Tests.ViewModels.Windows ;

public sealed class DeskActionCoordinatorTests
{
    [ Fact ]
    public void IsReady_WhenInitializedAndDisconnected_ReturnsTrueForDisconnected ( )
    {
        var sut = CreateSut ( true ,
                              false ) ;

        sut.IsReady ( false ).Should ( ).BeTrue ( ) ;
        sut.IsReady ( true ).Should ( ).BeFalse ( ) ;
    }

    [ Fact ]
    public void IsReady_WhenInitializedAndConnected_ReturnsTrueForConnected ( )
    {
        var sut = CreateSut ( true ,
                              true ) ;

        sut.IsReady ( true ).Should ( ).BeTrue ( ) ;
        sut.IsReady ( false ).Should ( ).BeFalse ( ) ;
    }

    [ Fact ]
    public void IsReady_WhenNotInitialized_ReturnsFalse ( )
    {
        var sut = CreateSut ( false ,
                              true ) ;

        sut.IsReady ( true ).Should ( ).BeFalse ( ) ;
    }

    [ Fact ]
    public void CanStartAction_WhenIdleAndInitialized_ReturnsTrue ( )
    {
        var sut = CreateSut ( true ,
                              true ) ;

        sut.CanStartAction.Should ( ).BeTrue ( ) ;
    }

    [ Fact ]
    public void CanStartAction_WhenBusy_ReturnsFalse ( )
    {
        var sut = CreateSut ( true ,
                              true ) ;
        sut.TryBeginAction ( ) ;

        sut.CanStartAction.Should ( ).BeFalse ( ) ;
    }

    [ Fact ]
    public void TryBeginAction_WhenIdle_StartsAndReturnsTrue ( )
    {
        var sut = CreateSut ( true ,
                              true ) ;

        sut.TryBeginAction ( ).Should ( ).BeTrue ( ) ;
        sut.IsActionInProgress.Should ( ).BeTrue ( ) ;
    }

    [ Fact ]
    public void TryBeginAction_WhenBusy_ReturnsFalse ( )
    {
        var sut = CreateSut ( true ,
                              true ) ;
        sut.TryBeginAction ( ).Should ( ).BeTrue ( ) ;

        sut.TryBeginAction ( ).Should ( ).BeFalse ( ) ;
    }

    [ Fact ]
    public void TryBeginAction_WhenNotInitialized_ReturnsFalse ( )
    {
        var sut = CreateSut ( false ,
                              true ) ;

        sut.TryBeginAction ( ).Should ( ).BeFalse ( ) ;
        sut.IsActionInProgress.Should ( ).BeFalse ( ) ;
    }

    [ Fact ]
    public void EndAction_ClearsBusyState ( )
    {
        var sut = CreateSut ( true ,
                              true ) ;
        sut.TryBeginAction ( ) ;

        sut.EndAction ( ) ;

        sut.IsActionInProgress.Should ( ).BeFalse ( ) ;
    }

    private static DeskActionCoordinator CreateSut ( bool initialized ,
                                                     bool connected )
    {
        var uiDeskManager = Substitute.For < IUiDeskManager > ( ) ;
        uiDeskManager.IsInitialize.Returns ( initialized ) ;
        uiDeskManager.IsConnected.Returns ( connected ) ;
        return new DeskActionCoordinator ( uiDeskManager ) ;
    }
}
