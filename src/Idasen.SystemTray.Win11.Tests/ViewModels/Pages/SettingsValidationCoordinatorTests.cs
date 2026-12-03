using FluentAssertions ;
using Idasen.SystemTray.Win11.Utils.Validation ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;
using Idasen.TestLogger ;

namespace Idasen.SystemTray.Win11.Tests.ViewModels.Pages ;

public sealed class SettingsValidationCoordinatorTests : IDisposable
{
    private readonly InMemoryLogger                _logger = new( ) ;
    private readonly SettingsValidationCoordinator _sut ;

    public SettingsValidationCoordinatorTests ( )
    {
        _sut = new SettingsValidationCoordinator ( new HeightSettingsValidator ( ) ,
                                                   _logger.Logger ) ;
    }

    public void Dispose ( )
    {
        _logger.Dispose ( ) ;
    }

    [ Fact ]
    public void ValidateMinMax_WhenInvalid_LogsErrors ( )
    {
        _sut.ValidateMinMax ( false ,
                              100 ,
                              90 ) ;

        _logger.Output.Should ( ).Contain ( "Invalid min/max constraints" ) ;
    }

    [ Fact ]
    public void ValidateHeight_WhenLoadingSettings_DoesNotLog ( )
    {
        _sut.ValidateHeight ( true ,
                              40 ,
                              60 ,
                              120 ,
                              "standing" ) ;

        _logger.Output.Should ( ).BeEmpty ( ) ;
    }

    [ Fact ]
    public void ValidatePresetName_WhenInvalid_LogsContext ( )
    {
        _sut.ValidatePresetName ( false ,
                                  string.Empty ,
                                  "standing" ) ;

        _logger.Output.Should ( ).Contain ( "Invalid standing preset name" ) ;
    }
}
