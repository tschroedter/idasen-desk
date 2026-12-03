using FluentAssertions ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;
using Idasen.TestLogger ;
using NSubstitute ;

namespace Idasen.SystemTray.Win11.Tests.ViewModels.Pages ;

public sealed class SettingsResetCoordinatorTests : IDisposable
{
    private readonly InMemoryLogger          _logger          = new( ) ;
    private readonly ILoggingSettingsManager _settingsManager = Substitute.For < ILoggingSettingsManager > ( ) ;

    public void Dispose ( )
    {
        _logger.Dispose ( ) ;
    }

    [ Fact ]
    public async Task ResetAsync_WhenConfirmed_ResetsAndReloadsSettings ( )
    {
        var loadingStates = new List < bool > ( ) ;
        var loadCount     = 0 ;
        var sut = CreateSut ( _ =>
                              {
                                  loadCount ++ ;
                                  return Task.CompletedTask ;
                              } ,
                              loadingStates.Add ) ;

        await sut.ResetAsync ( ( ) => Task.FromResult ( true ) ) ;

        await _settingsManager.Received ( 1 ).ResetSettingsAsync ( CancellationToken.None ) ;
        loadCount.Should ( ).Be ( 1 ) ;
        loadingStates.Should ( ).Equal ( true ,
                                         false ) ;
    }

    [ Fact ]
    public async Task ResetAsync_WhenNotConfirmed_DoesNotResetSettings ( )
    {
        var loadingStates = new List < bool > ( ) ;
        var sut = CreateSut ( _ => Task.CompletedTask ,
                              loadingStates.Add ) ;

        await sut.ResetAsync ( ( ) => Task.FromResult ( false ) ) ;

        await _settingsManager.DidNotReceive ( ).ResetSettingsAsync ( Arg.Any < CancellationToken > ( ) ) ;
        loadingStates.Should ( ).ContainSingle ( ).Which.Should ( ).BeFalse ( ) ;
    }

    [ Fact ]
    public async Task ResetAsync_WhenReloadFails_LogsFailureAndClearsLoading ( )
    {
        var loadingStates = new List < bool > ( ) ;
        var sut = CreateSut ( _ => throw new InvalidOperationException ( "reload failed" ) ,
                              loadingStates.Add ) ;

        await sut.ResetAsync ( ( ) => Task.FromResult ( true ) ) ;

        loadingStates.Should ( ).Equal ( true ,
                                         false ) ;
        _logger.Output.Should ( ).Contain ( "Failed to reset settings" ) ;
    }

    private SettingsResetCoordinator CreateSut (
        Func < CancellationToken , Task > loadSettings ,
        Action < bool > setLoading )
    {
        return new SettingsResetCoordinator ( _settingsManager ,
                                              _logger.Logger ,
                                              loadSettings ,
                                              setLoading ) ;
    }
}
