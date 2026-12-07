using FluentAssertions ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Utils.Validation ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;
using Idasen.TestLogger ;
using NSubstitute ;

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

    [ Fact ]
    public void ValidateMinMax_WhenLoadingSettings_DoesNotValidate ( )
    {
        var validator = Substitute.For < IHeightSettingsValidator > ( ) ;
        var sut = new SettingsValidationCoordinator ( validator ,
                                                      _logger.Logger ) ;

        sut.ValidateMinMax ( true ,
                             100 ,
                             120 ) ;

        validator.DidNotReceive ( ).ValidateMinMaxConstraints ( Arg.Any < uint > ( ) ,
                                                                Arg.Any < uint > ( ) ) ;
        _logger.Output.Should ( ).BeEmpty ( ) ;
    }

    [ Fact ]
    public void ValidatePresetName_WhenLoadingSettings_DoesNotValidate ( )
    {
        var validator = Substitute.For < IHeightSettingsValidator > ( ) ;
        var sut = new SettingsValidationCoordinator ( validator ,
                                                      _logger.Logger ) ;

        sut.ValidatePresetName ( true ,
                                 string.Empty ,
                                 "standing" ) ;

        validator.DidNotReceive ( ).ValidatePresetName ( Arg.Any < string > ( ) ) ;
        _logger.Output.Should ( ).BeEmpty ( ) ;
    }

    [ Fact ]
    public void ValidateHeight_WhenValid_DoesNotLog ( )
    {
        _sut.ValidateHeight ( false ,
                              100 ,
                              60 ,
                              120 ,
                              "standing" ) ;

        _logger.Output.Should ( ).BeEmpty ( ) ;
    }

    [ Fact ]
    public void ValidateMinMax_WhenInvalid_LogsAllErrors ( )
    {
        _sut.ValidateMinMax ( false ,
                              100 ,
                              100 ) ;

        _logger.Output.Should ( ).Contain ( "Invalid min/max constraints" )
               .And.Contain ( "must be less than maximum height" ) ;
    }

    [ Fact ]
    public void ValidateHeight_WhenInvalid_LogsNameAndError ( )
    {
        _sut.ValidateHeight ( false ,
                              50 ,
                              60 ,
                              120 ,
                              "standing" ) ;

        _logger.Output.Should ( ).Contain ( "Invalid standing height" )
               .And.Contain ( "below the desk minimum" ) ;
    }

    [ Fact ]
    public void ValidatePresetName_WhenValid_DoesNotLog ( )
    {
        _sut.ValidatePresetName ( false ,
                                  "Stand" ,
                                  "standing" ) ;

        _logger.Output.Should ( ).BeEmpty ( ) ;
    }

    [ Fact ]
    public void ValidateAll_ForwardsCurrentValuesAndReturnsValidatorResult ( )
    {
        var settings = Substitute.For < ISettingsViewModel > ( ) ;
        settings.Standing.Returns ( 120u ) ;
        settings.Seating.Returns ( 75u ) ;
        settings.Custom1.Returns ( 100u ) ;
        settings.Custom2.Returns ( 85u ) ;
        settings.MinHeight.Returns ( 60u ) ;
        settings.MaxHeight.Returns ( 127u ) ;
        var expected  = ValidationResult.Failure ( "validation error" ) ;
        var validator = Substitute.For < IHeightSettingsValidator > ( ) ;
        validator.ValidateAllHeights ( 120 ,
                                       75 ,
                                       100 ,
                                       85 ,
                                       60 ,
                                       127 ).Returns ( expected ) ;
        var sut = new SettingsValidationCoordinator ( validator ,
                                                      _logger.Logger ) ;

        var result = sut.ValidateAll ( settings ) ;

        result.Should ( ).BeSameAs ( expected ) ;
        validator.Received ( 1 ).ValidateAllHeights ( 120 ,
                                                      75 ,
                                                      100 ,
                                                      85 ,
                                                      60 ,
                                                      127 ) ;
        _logger.Output.Should ( ).BeEmpty ( ) ;
    }

    [ Fact ]
    public void ValidateAll_WithNullSettings_ThrowsArgumentNullException ( )
    {
        var act = ( ) => _sut.ValidateAll ( null! ) ;

        act.Should ( ).Throw < ArgumentNullException > ( ).WithParameterName ( "settings" ) ;
    }

    [ Fact ]
    public void Constructor_WithNullDependencies_ThrowsArgumentNullException ( )
    {
        var nullValidator = ( ) => new SettingsValidationCoordinator ( null! ,
                                                                       _logger.Logger ) ;
        var nullLogger = ( ) => new SettingsValidationCoordinator ( new HeightSettingsValidator ( ) ,
                                                                    null! ) ;

        nullValidator.Should ( ).Throw < ArgumentNullException > ( ).WithParameterName ( "validator" ) ;
        nullLogger.Should ( ).Throw < ArgumentNullException > ( ).WithParameterName ( "logger" ) ;
    }
}
