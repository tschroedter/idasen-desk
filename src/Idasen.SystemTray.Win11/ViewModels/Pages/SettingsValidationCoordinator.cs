using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.ViewModels.Pages ;

public sealed class SettingsValidationCoordinator
{
    private readonly ILogger                  _logger ;
    private readonly IHeightSettingsValidator _validator ;

    public SettingsValidationCoordinator ( IHeightSettingsValidator validator ,
                                           ILogger logger )
    {
        _validator = validator ?? throw new ArgumentNullException ( nameof ( validator ) ) ;
        _logger    = logger    ?? throw new ArgumentNullException ( nameof ( logger ) ) ;
    }

    public void ValidateMinMax ( bool isLoadingSettings ,
                                 uint minHeight ,
                                 uint maxHeight )
    {
        if ( isLoadingSettings )
            return ;

        var result = _validator.ValidateMinMaxConstraints ( minHeight ,
                                                            maxHeight ) ;
        LogIfInvalid ( result ,
                       "Invalid min/max constraints" ) ;
    }

    public void ValidateHeight ( bool isLoadingSettings ,
                                 uint height ,
                                 uint minHeight ,
                                 uint maxHeight ,
                                 string name )
    {
        if ( isLoadingSettings )
            return ;

        var result = _validator.ValidateHeight ( height ,
                                                 minHeight ,
                                                 maxHeight ) ;
        LogIfInvalid ( result ,
                       $"Invalid {name} height" ) ;
    }

    public void ValidatePresetName ( bool isLoadingSettings ,
                                     string name ,
                                     string presetName )
    {
        if ( isLoadingSettings )
            return ;

        var result = _validator.ValidatePresetName ( name ) ;
        LogIfInvalid ( result ,
                       $"Invalid {presetName} preset name" ) ;
    }

    public ValidationResult ValidateAll ( ISettingsViewModel settings )
    {
        ArgumentNullException.ThrowIfNull ( settings ) ;

        return _validator.ValidateAllHeights ( settings.Standing ,
                                               settings.Seating ,
                                               settings.Custom1 ,
                                               settings.Custom2 ,
                                               settings.MinHeight ,
                                               settings.MaxHeight ) ;
    }

    private void LogIfInvalid ( ValidationResult result ,
                                string message )
    {
        if ( result.IsValid )
            return ;

        _logger.Warning ( "{Message}: {Errors}" ,
                          message ,
                          string.Join ( ", " ,
                                        result.Errors ) ) ;
    }
}
