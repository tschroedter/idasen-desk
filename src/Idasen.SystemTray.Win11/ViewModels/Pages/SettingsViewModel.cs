using System.Diagnostics.CodeAnalysis ;
using System.Reactive.Concurrency ;
using System.Reflection ;
using Idasen.BluetoothLE.Linak.Control ;
using Idasen.Launcher ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.Utils ;
using Serilog ;
using Wpf.Ui.Abstractions.Controls ;
using Wpf.Ui.Appearance ;
// Alias Wpf.Ui dialog types to avoid ambiguity with System.Windows.MessageBox
using UiMessageBox = Wpf.Ui.Controls.MessageBox ;
using UiMessageBoxResult = Wpf.Ui.Controls.MessageBoxResult ;

namespace Idasen.SystemTray.Win11.ViewModels.Pages ;

[ ExcludeFromCodeCoverage ]
public partial class SettingsViewModel : ObservableObject , INavigationAware , ISettingsViewModel
{
    private const string KeyNameShift   = "Shift" ;
    private const string KeyNameAlt     = "Alt" ;
    private const string KeyNameControl = "Control" ;

    private readonly IAvailableKeysProvider _availableKeysProvider ;

    private readonly ILogger                        _logger ;
    private readonly IMainWindow                    _mainWindow ;
    private readonly SettingsPersistenceCoordinator _persistenceCoordinator ;
    private readonly SettingsResetCoordinator       _resetCoordinator ;
    private readonly IScheduler                     _scheduler ;
    private readonly ISettingsService               _settingsService ;
    private readonly IApplicationThemeManager       _themeManager ;
    private readonly SettingsValidationCoordinator  _validationCoordinator ;

    private bool _disposed ;

    private bool _isInitialized ;
    private bool _isLoadingSettings ;

    public SettingsViewModel (
        ILogger logger ,
        ISettingsService settingsService ,
        IScheduler scheduler ,
        IApplicationThemeManager themeManager ,
        IMainWindow mainWindow ,
        IAvailableKeysProvider availableKeysProvider )
    {
        _logger                = logger ;
        _settingsService       = settingsService ;
        _scheduler             = scheduler ;
        _themeManager          = themeManager ;
        _mainWindow            = mainWindow ;
        _availableKeysProvider = availableKeysProvider ;
        _validationCoordinator = new SettingsValidationCoordinator ( _settingsService.HeightValidator ,
                                                                     _logger ) ;
        _persistenceCoordinator = new SettingsPersistenceCoordinator ( _settingsService.Synchronizer ,
                                                                       _settingsService.SettingsManager ,
                                                                       _mainWindow ,
                                                                       _scheduler ,
                                                                       _logger ,
                                                                       ( ) => _isLoadingSettings ) ;
        _resetCoordinator = new SettingsResetCoordinator ( _settingsService.SettingsManager ,
                                                           _logger ,
                                                           LoadAndApplySettings ,
                                                           isLoading => _isLoadingSettings = isLoading ) ;

        // Initialize properties with default values
        AppVersion                     = string.Empty ;
        CurrentTheme                   = ApplicationTheme.Unknown ;
        Custom1                        = 100 ;
        Custom1IsVisibleInContextMenu  = true ;
        Custom1Name                    = AppConfiguration.Hotkeys.Custom1Name ;
        Custom2                        = 90 ;
        Custom2IsVisibleInContextMenu  = true ;
        Custom2Name                    = AppConfiguration.Hotkeys.Custom2Name ;
        DeskAddress                    = string.Empty ;
        DeskName                       = string.Empty ;
        LastKnownDeskHeight            = AppConfiguration.Defaults.DeskMinHeightInCm ;
        LogFolderPath                  = string.Empty ;
        MaxHeight                      = 90 ;
        MaxSpeedToStopMovement         = StoppingHeightCalculatorSettings.MaxSpeedToStopMovement ;
        MinHeight                      = 90 ;
        Notifications                  = true ;
        ParentalLock                   = false ;
        Seating                        = 90 ;
        SeatingIsVisibleInContextMenu  = true ;
        SettingsFileFullPath           = string.Empty ;
        Standing                       = 100 ;
        StandingIsVisibleInContextMenu = true ;
        StopIsVisibleInContextMenu     = true ;
        GlobalHotkeysEnabled           = AppConfiguration.Defaults.GlobalHotkeysEnabled ;
        StandingName                   = AppConfiguration.Hotkeys.StandingName ;
        StandingKey                    = AppConfiguration.Hotkeys.StandingKey ;
        StandingModifiers              = AppConfiguration.Hotkeys.DefaultModifiers ;
        SeatingName                    = AppConfiguration.Hotkeys.SeatingName ;
        SeatingKey                     = AppConfiguration.Hotkeys.SeatingKey ;
        SeatingModifiers               = AppConfiguration.Hotkeys.DefaultModifiers ;
        Custom1Key                     = AppConfiguration.Hotkeys.Custom1Key ;
        Custom1Modifiers               = AppConfiguration.Hotkeys.DefaultModifiers ;
        Custom2Key                     = AppConfiguration.Hotkeys.Custom2Key ;
        Custom2Modifiers               = AppConfiguration.Hotkeys.DefaultModifiers ;
    }

    [ ObservableProperty ] public partial string AppVersion { get ; set ; }

    [ ObservableProperty ] public partial string LogFolderPath { get ; set ; }

    [ ObservableProperty ] public partial string SettingsFileFullPath { get ; set ; }

    /// <summary>
    ///     Gets the available keys for hotkey configuration.
    /// </summary>
    public IReadOnlyList < string > AvailableKeys => _availableKeysProvider.AvailableKeys ;

    public bool StandingControl
    {
        get => HotkeyModifierController.Contains ( StandingModifiers ,
                                                   KeyNameControl ) ;
        set => StandingModifiers = HotkeyModifierController.Update ( StandingModifiers ,
                                                                     KeyNameControl ,
                                                                     value ) ;
    }

    public bool StandingAlt
    {
        get => HotkeyModifierController.Contains ( StandingModifiers ,
                                                   KeyNameAlt ) ;
        set => StandingModifiers = HotkeyModifierController.Update ( StandingModifiers ,
                                                                     KeyNameAlt ,
                                                                     value ) ;
    }

    public bool StandingShift
    {
        get => HotkeyModifierController.Contains ( StandingModifiers ,
                                                   KeyNameShift ) ;
        set => StandingModifiers = HotkeyModifierController.Update ( StandingModifiers ,
                                                                     KeyNameShift ,
                                                                     value ) ;
    }

    public bool SeatingControl
    {
        get => HotkeyModifierController.Contains ( SeatingModifiers ,
                                                   KeyNameControl ) ;
        set => SeatingModifiers = HotkeyModifierController.Update ( SeatingModifiers ,
                                                                    KeyNameControl ,
                                                                    value ) ;
    }

    public bool SeatingAlt
    {
        get => HotkeyModifierController.Contains ( SeatingModifiers ,
                                                   KeyNameAlt ) ;
        set => SeatingModifiers = HotkeyModifierController.Update ( SeatingModifiers ,
                                                                    KeyNameAlt ,
                                                                    value ) ;
    }

    public bool SeatingShift
    {
        get => HotkeyModifierController.Contains ( SeatingModifiers ,
                                                   KeyNameShift ) ;
        set => SeatingModifiers = HotkeyModifierController.Update ( SeatingModifiers ,
                                                                    KeyNameShift ,
                                                                    value ) ;
    }

    public bool Custom1Control
    {
        get => HotkeyModifierController.Contains ( Custom1Modifiers ,
                                                   KeyNameControl ) ;
        set => Custom1Modifiers = HotkeyModifierController.Update ( Custom1Modifiers ,
                                                                    KeyNameControl ,
                                                                    value ) ;
    }

    public bool Custom1Alt
    {
        get => HotkeyModifierController.Contains ( Custom1Modifiers ,
                                                   KeyNameAlt ) ;
        set => Custom1Modifiers = HotkeyModifierController.Update ( Custom1Modifiers ,
                                                                    KeyNameAlt ,
                                                                    value ) ;
    }

    public bool Custom1Shift
    {
        get => HotkeyModifierController.Contains ( Custom1Modifiers ,
                                                   KeyNameShift ) ;
        set => Custom1Modifiers = HotkeyModifierController.Update ( Custom1Modifiers ,
                                                                    KeyNameShift ,
                                                                    value ) ;
    }

    public bool Custom2Control
    {
        get => HotkeyModifierController.Contains ( Custom2Modifiers ,
                                                   KeyNameControl ) ;
        set => Custom2Modifiers = HotkeyModifierController.Update ( Custom2Modifiers ,
                                                                    KeyNameControl ,
                                                                    value ) ;
    }

    public bool Custom2Alt
    {
        get => HotkeyModifierController.Contains ( Custom2Modifiers ,
                                                   KeyNameAlt ) ;
        set => Custom2Modifiers = HotkeyModifierController.Update ( Custom2Modifiers ,
                                                                    KeyNameAlt ,
                                                                    value ) ;
    }

    public bool Custom2Shift
    {
        get => HotkeyModifierController.Contains ( Custom2Modifiers ,
                                                   KeyNameShift ) ;
        set => Custom2Modifiers = HotkeyModifierController.Update ( Custom2Modifiers ,
                                                                    KeyNameShift ,
                                                                    value ) ;
    }


    public async Task OnNavigatedToAsync ( )
    {
        if ( _isInitialized )
            return ;

        await InitializeViewModelAsync ( ) ;
    }

    public async Task OnNavigatedFromAsync ( )
    {
        await _settingsService.Synchronizer.StoreSettingsAsync ( this ,
                                                                 CancellationToken.None ).ConfigureAwait ( false ) ;
    }

    [ ObservableProperty ] public partial ApplicationTheme CurrentTheme { get ; set ; }

    [ ObservableProperty ] public partial uint Custom1 { get ; set ; }

    [ ObservableProperty ] public partial bool Custom1IsVisibleInContextMenu { get ; set ; }

    [ ObservableProperty ] public partial string Custom1Name { get ; set ; }

    [ ObservableProperty ] public partial uint Custom2 { get ; set ; }

    [ ObservableProperty ] public partial bool Custom2IsVisibleInContextMenu { get ; set ; }

    [ ObservableProperty ] public partial string Custom2Name { get ; set ; }

    [ ObservableProperty ] public partial string DeskAddress { get ; set ; }

    [ ObservableProperty ] public partial string DeskName { get ; set ; }

    [ ObservableProperty ] public partial uint LastKnownDeskHeight { get ; set ; }

    [ ObservableProperty ] public partial uint MaxHeight { get ; set ; }

    [ ObservableProperty ] public partial uint MaxSpeedToStopMovement { get ; set ; }

    [ ObservableProperty ] public partial uint MinHeight { get ; set ; }

    [ ObservableProperty ] public partial bool Notifications { get ; set ; }

    [ ObservableProperty ] public partial bool ParentalLock { get ; set ; }

    [ ObservableProperty ] public partial uint Seating { get ; set ; }

    [ ObservableProperty ] public partial bool SeatingIsVisibleInContextMenu { get ; set ; }

    [ ObservableProperty ] public partial uint Standing { get ; set ; }

    [ ObservableProperty ] public partial bool StandingIsVisibleInContextMenu { get ; set ; }

    [ ObservableProperty ] public partial bool StopIsVisibleInContextMenu { get ; set ; }
    [ ObservableProperty ] public partial bool GlobalHotkeysEnabled       { get ; set ; }

    [ ObservableProperty ] public partial string StandingName      { get ; set ; }
    [ ObservableProperty ] public partial string StandingKey       { get ; set ; }
    [ ObservableProperty ] public partial string StandingModifiers { get ; set ; }
    [ ObservableProperty ] public partial string SeatingName       { get ; set ; }
    [ ObservableProperty ] public partial string SeatingKey        { get ; set ; }
    [ ObservableProperty ] public partial string SeatingModifiers  { get ; set ; }
    [ ObservableProperty ] public partial string Custom1Key        { get ; set ; }
    [ ObservableProperty ] public partial string Custom1Modifiers  { get ; set ; }
    [ ObservableProperty ] public partial string Custom2Key        { get ; set ; }
    [ ObservableProperty ] public partial string Custom2Modifiers  { get ; set ; }

    public void Dispose ( )
    {
        Dispose ( true ) ;
        GC.SuppressFinalize ( this ) ;
    }

    partial void OnStandingModifiersChanged ( string value )
    {
        NotifyModifierProperties ( value ,
                                   nameof ( StandingControl ) ,
                                   nameof ( StandingAlt ) ,
                                   nameof ( StandingShift ) ) ;
    }

    partial void OnSeatingModifiersChanged ( string value )
    {
        NotifyModifierProperties ( value ,
                                   nameof ( SeatingControl ) ,
                                   nameof ( SeatingAlt ) ,
                                   nameof ( SeatingShift ) ) ;
    }

    partial void OnCustom1ModifiersChanged ( string value )
    {
        NotifyModifierProperties ( value ,
                                   nameof ( Custom1Control ) ,
                                   nameof ( Custom1Alt ) ,
                                   nameof ( Custom1Shift ) ) ;
    }

    partial void OnCustom2ModifiersChanged ( string value )
    {
        NotifyModifierProperties ( value ,
                                   nameof ( Custom2Control ) ,
                                   nameof ( Custom2Alt ) ,
                                   nameof ( Custom2Shift ) ) ;
    }

    private void NotifyModifierProperties ( string value ,
                                            params string [ ] propertyNames )
    {
        _logger.Debug ( "Hotkey modifiers changed: {Value}" ,
                        value ) ;

        foreach ( var propertyName in propertyNames )
            OnPropertyChanged ( propertyName ) ;
    }

    protected virtual void Dispose ( bool disposing )
    {
        if ( _disposed )
            return ;

        if ( disposing )
            _persistenceCoordinator.Dispose ( ) ;

        _disposed = true ;
    }

    public async Task InitializeAsync ( CancellationToken token )
    {
        _isLoadingSettings = true ;

        try
        {
            await LoadAndApplySettings ( token ) ;

            SettingsFileFullPath = _settingsService.SettingsManager.SettingsFileName ;
            LogFolderPath        = LoggingFile.Path ;

            _persistenceCoordinator.Start ( this ,
                                            this ) ;
        }
        finally
        {
            _isLoadingSettings = false ;
        }
    }

    private async Task LoadAndApplySettings ( CancellationToken token )
    {
        await _settingsService.Synchronizer.LoadSettingsAsync ( this ,
                                                                token ) ;

        await _themeManager.ApplyAsync ( CurrentTheme ) ;
    }

    private async Task InitializeViewModelAsync ( )
    {
        // Keep continuation on UI thread to safely update bindable properties
        CurrentTheme = await Task.Run ( ApplicationThemeManager.GetAppTheme ) ;
        AppVersion   = $"{GetAssemblyVersion ( )}" ;

        _isInitialized = true ;
    }

    private static string GetAssemblyVersion ( )
    {
        return Assembly.GetExecutingAssembly ( ).GetName ( ).Version?.ToString ( ) ?? string.Empty ;
    }

    [ RelayCommand ]
    internal void OnChangeTheme ( string parameter )
    {
        _settingsService.Synchronizer.ChangeTheme ( parameter ) ;
    }

    [ RelayCommand ]
    internal Task OnResetSettings ( )
    {
        return _resetCoordinator.ResetAsync ( ConfirmResetAsync ) ;
    }

    private async Task < bool > ConfirmResetAsync ( )
    {
        var dispatcher = Application.Current?.Dispatcher ;
        if ( dispatcher is null )
            return true ;

        var uiMessageBox = new UiMessageBox
        {
            Title             = "Reset settings?" ,
            Content           = "Do you want to reset all settings to their default values?" ,
            PrimaryButtonText = "Reset" ,
            CloseButtonText   = "Cancel"
        } ;

        var result = dispatcher.CheckAccess ( )
                         ? await uiMessageBox.ShowDialogAsync ( )
                         : await dispatcher.Invoke ( ( ) => uiMessageBox.ShowDialogAsync ( ) ) ;

        return result == UiMessageBoxResult.Primary ;
    }

    partial void OnMinHeightChanged ( uint value )
    {
        _validationCoordinator.ValidateMinMax ( _isLoadingSettings ,
                                                value ,
                                                MaxHeight ) ;
    }

    partial void OnMaxHeightChanged ( uint value )
    {
        _validationCoordinator.ValidateMinMax ( _isLoadingSettings ,
                                                MinHeight ,
                                                value ) ;
    }

    partial void OnStandingChanged ( uint value )
    {
        _validationCoordinator.ValidateHeight ( _isLoadingSettings ,
                                                value ,
                                                MinHeight ,
                                                MaxHeight ,
                                                "standing" ) ;
    }

    partial void OnSeatingChanged ( uint value )
    {
        _validationCoordinator.ValidateHeight ( _isLoadingSettings ,
                                                value ,
                                                MinHeight ,
                                                MaxHeight ,
                                                "seating" ) ;
    }

    partial void OnCustom1Changed ( uint value )
    {
        _validationCoordinator.ValidateHeight ( _isLoadingSettings ,
                                                value ,
                                                MinHeight ,
                                                MaxHeight ,
                                                "custom 1" ) ;
    }

    partial void OnCustom2Changed ( uint value )
    {
        _validationCoordinator.ValidateHeight ( _isLoadingSettings ,
                                                value ,
                                                MinHeight ,
                                                MaxHeight ,
                                                "custom 2" ) ;
    }

    partial void OnStandingNameChanged ( string value )
    {
        _validationCoordinator.ValidatePresetName ( _isLoadingSettings ,
                                                    value ,
                                                    "standing" ) ;
    }

    partial void OnSeatingNameChanged ( string value )
    {
        _validationCoordinator.ValidatePresetName ( _isLoadingSettings ,
                                                    value ,
                                                    "seating" ) ;
    }

    partial void OnCustom1NameChanged ( string value )
    {
        _validationCoordinator.ValidatePresetName ( _isLoadingSettings ,
                                                    value ,
                                                    "custom 1" ) ;
    }

    partial void OnCustom2NameChanged ( string value )
    {
        _validationCoordinator.ValidatePresetName ( _isLoadingSettings ,
                                                    value ,
                                                    "custom 2" ) ;
    }

    /// <summary>
    ///     Validates all settings before saving to ensure consistency.
    /// </summary>
    /// <returns>Validation result with any errors.</returns>
    public ValidationResult ValidateAllSettings ( )
    {
        return _validationCoordinator.ValidateAll ( this ) ;
    }
}
