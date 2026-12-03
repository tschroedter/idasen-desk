using Idasen.BluetoothLE.Linak.Control ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.TraySettings ;
using Serilog ;
using Wpf.Ui.Appearance ;

namespace Idasen.SystemTray.Win11.Utils ;

public class SettingsSynchronizer (
    ILogger logger ,
    ILoggingSettingsManager settingsManager ,
    IConverters converters ,
    INotifySettingsChanges settingsChanges ,
    IThemeSwitcher themeSwitcher ,
    IHeightSettingsValidator heightValidator ) : ISettingsSynchronizer
{
    public async Task LoadSettingsAsync ( ISettingsViewModel model ,
                                          CancellationToken token )
    {
        ArgumentNullException.ThrowIfNull ( model ) ;

        try
        {
            logger.Debug ( "LoadSettingsAsync settings" ) ;

            await settingsManager.LoadAsync ( token ).ConfigureAwait ( false ) ;

            ApplySettingsToModel ( model ,
                                   settingsManager.CurrentSettings ) ;

            // Theme application moved to the UI layer (SettingsViewModel) to ensure it runs on the UI thread.

            StoppingHeightCalculatorSettings.MaxSpeedToStopMovement = model.MaxSpeedToStopMovement ;

            // Notify subscribers that height settings have been loaded
            HeightChanged ( settingsManager.CurrentSettings ) ;
        }
        catch ( Exception ex )
        {
            logger.Error ( ex ,
                           "Failed to load settings! Using default settings." ) ;

            await settingsManager.ResetSettingsAsync ( token ) ;

            ApplySettingsToModel ( model ,
                                   settingsManager.CurrentSettings ) ;

            // Notify subscribers that height settings have been loaded
            HeightChanged ( settingsManager.CurrentSettings ) ;
        }
    }

    public async Task StoreSettingsAsync ( ISettingsViewModel model ,
                                           CancellationToken token )
    {
        ArgumentNullException.ThrowIfNull ( model ) ;

        var snapshot = CreateSnapshot ( model ) ;
        var changes = DetectChanges ( settingsManager.CurrentSettings ,
                                      snapshot ) ;

        logger.Debug ( "Settings change check - Lock: {LockChanged}, Advanced: {AdvancedChanged}, Hotkey: {HotkeyChanged}, Height: {HeightChanged}, Any: {AnyChanged}" ,
                       changes.LockChanged ,
                       changes.AdvancedChanged ,
                       changes.HotkeyChanged ,
                       changes.HeightChanged ,
                       changes.AnyChanged ) ;

        if ( ! changes.AnyChanged )
        {
            logger.Debug ( "No settings changes detected. Skipping save and notifications." ) ;

            return ;
        }

        var validationResult = heightValidator.ValidateAllHeights (
                                                                   model.Standing ,
                                                                   model.Seating ,
                                                                   model.Custom1 ,
                                                                   model.Custom2 ,
                                                                   model.MinHeight ,
                                                                   model.MaxHeight ) ;

        if ( ! validationResult.IsValid )
        {
            logger.Error ( "Settings validation failed. Errors: {Errors}" ,
                           string.Join ( ", " ,
                                         validationResult.Errors ) ) ;

            foreach ( var error in validationResult.Errors )
                logger.Warning ( "Validation error: {Error}" ,
                                 error ) ;
        }

        ApplySnapshotToSettings ( settingsManager.CurrentSettings ,
                                  snapshot ) ;

        await DoStoreSettingsAsync ( changes ,
                                     token ).ConfigureAwait ( false ) ;
    }

    public void ChangeTheme ( string parameter )
    {
        themeSwitcher.ChangeTheme ( parameter ) ;
    }

    private void ApplySettingsToModel ( ISettingsViewModel model ,
                                        ISettings current )
    {
        ApplyHeightSettingsToModel ( model ,
                                     current.HeightSettings ) ;
        ApplyDeviceSettingsToModel ( model ,
                                     current.DeviceSettings ) ;
        ApplyHotkeySettingsToModel ( model ,
                                     current.HotkeySettings ) ;
        model.CurrentTheme = ParseThemeName ( current.AppearanceSettings.ThemeName ) ;
    }

    private static void ApplyHeightSettingsToModel ( ISettingsViewModel model ,
                                                     HeightSettings settings )
    {
        model.MinHeight           = settings.DeskMinHeightInCm ;
        model.MaxHeight           = settings.DeskMaxHeightInCm ;
        model.Standing            = settings.StandingHeightInCm ;
        model.StandingName        = settings.StandingName ;
        model.Seating             = settings.SeatingHeightInCm ;
        model.SeatingName         = settings.SeatingName ;
        model.Custom1             = settings.Custom1HeightInCm ;
        model.Custom1Name         = settings.Custom1Name ;
        model.Custom2             = settings.Custom2HeightInCm ;
        model.Custom2Name         = settings.Custom2Name ;
        model.LastKnownDeskHeight = settings.LastKnownDeskHeight ;

        model.StandingIsVisibleInContextMenu = settings.StandingIsVisibleInContextMenu ;
        model.SeatingIsVisibleInContextMenu  = settings.SeatingIsVisibleInContextMenu ;
        model.Custom1IsVisibleInContextMenu  = settings.Custom1IsVisibleInContextMenu ;
        model.Custom2IsVisibleInContextMenu  = settings.Custom2IsVisibleInContextMenu ;
    }

    private void ApplyDeviceSettingsToModel ( ISettingsViewModel model ,
                                              DeviceSettings settings )
    {
        model.StopIsVisibleInContextMenu = settings.StopIsVisibleInContextMenu ;
        model.DeskName = converters.DeviceNameConverter.EmptyIfDefault ( settings.DeviceName ) ;
        model.DeskAddress = converters.DeviceAddressToULongConverter.EmptyIfDefault ( settings.DeviceAddress ) ;
        model.ParentalLock = settings.DeviceLocked ;
        model.Notifications = settings.NotificationsEnabled ;
        model.MaxSpeedToStopMovement = settings.MaxSpeedToStopMovement > 0
                                           ? settings.MaxSpeedToStopMovement
                                           : StoppingHeightCalculatorSettings.MaxSpeedToStopMovement ;
    }

    private static void ApplyHotkeySettingsToModel ( ISettingsViewModel model ,
                                                     HotkeySettings settings )
    {
        model.GlobalHotkeysEnabled = settings.GlobalHotkeysEnabled ;
        model.StandingKey          = settings.StandingKey ;
        model.StandingModifiers    = settings.StandingModifiers ;
        model.SeatingKey           = settings.SeatingKey ;
        model.SeatingModifiers     = settings.SeatingModifiers ;
        model.Custom1Key           = settings.Custom1Key ;
        model.Custom1Modifiers     = settings.Custom1Modifiers ;
        model.Custom2Key           = settings.Custom2Key ;
        model.Custom2Modifiers     = settings.Custom2Modifiers ;
    }

    public bool HasParentalLockChanged ( ISettingsViewModel model )
    {
        return DetectChanges ( settingsManager.CurrentSettings ,
                               CreateSnapshot ( model ) ).LockChanged ;
    }

    public bool HaveAdvancedSettingsChanged ( ISettingsViewModel model )
    {
        return DetectChanges ( settingsManager.CurrentSettings ,
                               CreateSnapshot ( model ) ).AdvancedChanged ;
    }

    public bool HaveHotkeySettingsChanged ( ISettingsViewModel model )
    {
        return DetectChanges ( settingsManager.CurrentSettings ,
                               CreateSnapshot ( model ) ).HotkeyChanged ;
    }

    public bool HaveHeightSettingsChanged ( ISettingsViewModel model )
    {
        return DetectChanges ( settingsManager.CurrentSettings ,
                               CreateSnapshot ( model ) ).HeightChanged ;
    }

    public void UpdateCurrentSettings ( ISettingsViewModel model )
    {
        ApplySnapshotToSettings ( settingsManager.CurrentSettings ,
                                  CreateSnapshot ( model ) ) ;
    }

    private SettingsSnapshot CreateSnapshot ( ISettingsViewModel model )
    {
        var (deviceName , deviceAddress) = GetNormalizedDevice ( model ) ;
        var heights = new HeightSnapshot (
                                          converters.DoubleToUIntConverter.ConvertToUInt ( model.Standing ,
                                                                                           AppConfiguration.Defaults
                                                                                                           .HeightStandingInCm ) ,
                                          NormalizePresetName ( model.StandingName ,
                                                                AppConfiguration.Hotkeys.StandingName ) ,
                                          converters.DoubleToUIntConverter.ConvertToUInt ( model.Seating ,
                                                                                           AppConfiguration.Defaults
                                                                                                           .HeightSeatingInCm ) ,
                                          NormalizePresetName ( model.SeatingName ,
                                                                AppConfiguration.Hotkeys.SeatingName ) ,
                                          converters.DoubleToUIntConverter.ConvertToUInt ( model.Custom1 ,
                                                                                           AppConfiguration.Defaults
                                                                                                           .HeightStandingInCm ) ,
                                          NormalizePresetName ( model.Custom1Name ,
                                                                AppConfiguration.Hotkeys.Custom1Name ) ,
                                          converters.DoubleToUIntConverter.ConvertToUInt ( model.Custom2 ,
                                                                                           AppConfiguration.Defaults
                                                                                                           .HeightSeatingInCm ) ,
                                          NormalizePresetName ( model.Custom2Name ,
                                                                AppConfiguration.Hotkeys.Custom2Name ) ,
                                          model.MinHeight ,
                                          model.MaxHeight ,
                                          model.LastKnownDeskHeight ,
                                          model.StandingIsVisibleInContextMenu ,
                                          model.SeatingIsVisibleInContextMenu ,
                                          model.Custom1IsVisibleInContextMenu ,
                                          model.Custom2IsVisibleInContextMenu ) ;
        var device = new DeviceSnapshot ( deviceName ,
                                          deviceAddress ,
                                          model.ParentalLock ,
                                          model.Notifications ,
                                          model.StopIsVisibleInContextMenu ,
                                          model.MaxSpeedToStopMovement ) ;
        var hotkeys = new HotkeySnapshot ( model.GlobalHotkeysEnabled ,
                                           model.StandingKey ,
                                           model.StandingModifiers ,
                                           model.SeatingKey ,
                                           model.SeatingModifiers ,
                                           model.Custom1Key ,
                                           model.Custom1Modifiers ,
                                           model.Custom2Key ,
                                           model.Custom2Modifiers ) ;

        return new SettingsSnapshot ( heights ,
                                      device ,
                                      hotkeys ,
                                      themeSwitcher.CurrentThemeName ) ;
    }

    private static string NormalizePresetName ( string name ,
                                                string defaultName )
    {
        return string.IsNullOrWhiteSpace ( name )
                   ? defaultName
                   : name ;
    }

    private static SettingsChangeSet DetectChanges ( ISettings settings ,
                                                     SettingsSnapshot snapshot )
    {
        var advancedChanged = settings.DeviceSettings.DeviceName    != snapshot.Device.Name ||
                              settings.DeviceSettings.DeviceAddress != snapshot.Device.Address ;
        var lockChanged = settings.DeviceSettings.DeviceLocked != snapshot.Device.Locked ;
        var hotkeyChanged = HaveHotkeysChanged ( settings.HotkeySettings ,
                                                 snapshot.Hotkeys ) ;
        var heightChanged = HaveHeightsChanged ( settings.HeightSettings ,
                                                 snapshot.Heights ) ;
        var otherChanged = settings.DeviceSettings.NotificationsEnabled != snapshot.Device.NotificationsEnabled ||
                           settings.DeviceSettings.StopIsVisibleInContextMenu != snapshot.Device.StopVisible ||
                           settings.DeviceSettings.MaxSpeedToStopMovement != snapshot.Device.MaxSpeedToStopMovement ||
                           ! string.Equals ( settings.AppearanceSettings.ThemeName ,
                                             snapshot.ThemeName ,
                                             StringComparison.Ordinal ) ;

        return new SettingsChangeSet ( advancedChanged ,
                                       lockChanged ,
                                       hotkeyChanged ,
                                       heightChanged ,
                                       otherChanged ) ;
    }

    private static bool HaveHotkeysChanged ( HotkeySettings settings ,
                                             HotkeySnapshot snapshot )
    {
        return settings.GlobalHotkeysEnabled != snapshot.GlobalHotkeysEnabled ||
               settings.StandingKey          != snapshot.StandingKey          ||
               settings.StandingModifiers    != snapshot.StandingModifiers    ||
               settings.SeatingKey           != snapshot.SeatingKey           ||
               settings.SeatingModifiers     != snapshot.SeatingModifiers     ||
               settings.Custom1Key           != snapshot.Custom1Key           ||
               settings.Custom1Modifiers     != snapshot.Custom1Modifiers     ||
               settings.Custom2Key           != snapshot.Custom2Key           ||
               settings.Custom2Modifiers     != snapshot.Custom2Modifiers ;
    }

    private static bool HaveHeightsChanged ( HeightSettings settings ,
                                             HeightSnapshot snapshot )
    {
        return settings.DeskMinHeightInCm              != snapshot.MinHeight       ||
               settings.DeskMaxHeightInCm              != snapshot.MaxHeight       ||
               settings.StandingHeightInCm             != snapshot.Standing        ||
               settings.StandingName                   != snapshot.StandingName    ||
               settings.SeatingHeightInCm              != snapshot.Seating         ||
               settings.SeatingName                    != snapshot.SeatingName     ||
               settings.Custom1HeightInCm              != snapshot.Custom1         ||
               settings.Custom1Name                    != snapshot.Custom1Name     ||
               settings.Custom2HeightInCm              != snapshot.Custom2         ||
               settings.Custom2Name                    != snapshot.Custom2Name     ||
               settings.LastKnownDeskHeight            != snapshot.LastKnownHeight ||
               settings.StandingIsVisibleInContextMenu != snapshot.StandingVisible ||
               settings.SeatingIsVisibleInContextMenu  != snapshot.SeatingVisible  ||
               settings.Custom1IsVisibleInContextMenu  != snapshot.Custom1Visible  ||
               settings.Custom2IsVisibleInContextMenu  != snapshot.Custom2Visible ;
    }

    private static void ApplySnapshotToSettings ( ISettings settings ,
                                                  SettingsSnapshot snapshot )
    {
        ApplyHeightSettings ( settings.HeightSettings ,
                              snapshot.Heights ) ;
        ApplyDeviceSettings ( settings.DeviceSettings ,
                              snapshot.Device ) ;
        ApplyHotkeySettings ( settings.HotkeySettings ,
                              snapshot.Hotkeys ) ;
        settings.AppearanceSettings.ThemeName                   = snapshot.ThemeName ;
        StoppingHeightCalculatorSettings.MaxSpeedToStopMovement = snapshot.Device.MaxSpeedToStopMovement ;
    }

    private static void ApplyHeightSettings ( HeightSettings settings ,
                                              HeightSnapshot snapshot )
    {
        settings.StandingHeightInCm             = snapshot.Standing ;
        settings.StandingName                   = snapshot.StandingName ;
        settings.SeatingHeightInCm              = snapshot.Seating ;
        settings.SeatingName                    = snapshot.SeatingName ;
        settings.Custom1HeightInCm              = snapshot.Custom1 ;
        settings.Custom1Name                    = snapshot.Custom1Name ;
        settings.Custom2HeightInCm              = snapshot.Custom2 ;
        settings.Custom2Name                    = snapshot.Custom2Name ;
        settings.DeskMinHeightInCm              = snapshot.MinHeight ;
        settings.DeskMaxHeightInCm              = snapshot.MaxHeight ;
        settings.LastKnownDeskHeight            = snapshot.LastKnownHeight ;
        settings.StandingIsVisibleInContextMenu = snapshot.StandingVisible ;
        settings.SeatingIsVisibleInContextMenu  = snapshot.SeatingVisible ;
        settings.Custom1IsVisibleInContextMenu  = snapshot.Custom1Visible ;
        settings.Custom2IsVisibleInContextMenu  = snapshot.Custom2Visible ;
    }

    private static void ApplyDeviceSettings ( DeviceSettings settings ,
                                              DeviceSnapshot snapshot )
    {
        settings.DeviceName                 = snapshot.Name ;
        settings.DeviceAddress              = snapshot.Address ;
        settings.DeviceLocked               = snapshot.Locked ;
        settings.NotificationsEnabled       = snapshot.NotificationsEnabled ;
        settings.StopIsVisibleInContextMenu = snapshot.StopVisible ;
        settings.MaxSpeedToStopMovement     = snapshot.MaxSpeedToStopMovement ;
    }

    private static void ApplyHotkeySettings ( HotkeySettings settings ,
                                              HotkeySnapshot snapshot )
    {
        settings.GlobalHotkeysEnabled = snapshot.GlobalHotkeysEnabled ;
        settings.StandingKey          = snapshot.StandingKey ;
        settings.StandingModifiers    = snapshot.StandingModifiers ;
        settings.SeatingKey           = snapshot.SeatingKey ;
        settings.SeatingModifiers     = snapshot.SeatingModifiers ;
        settings.Custom1Key           = snapshot.Custom1Key ;
        settings.Custom1Modifiers     = snapshot.Custom1Modifiers ;
        settings.Custom2Key           = snapshot.Custom2Key ;
        settings.Custom2Modifiers     = snapshot.Custom2Modifiers ;
    }

    private async Task DoStoreSettingsAsync ( SettingsChangeSet changes ,
                                              CancellationToken token )
    {
        try
        {
            logger.Debug ( "Storing new settings: {SettingsManagerCurrentSettings}" ,
                           settingsManager.CurrentSettings ) ;

            await settingsManager.SaveAsync ( token ).ConfigureAwait ( false ) ;

            if ( changes.AdvancedChanged ) AdvancedSettingsChanged ( changes.AdvancedChanged ) ;

            if ( changes.LockChanged ) LockChanged ( settingsManager.CurrentSettings ) ;

            if ( changes.HotkeyChanged ) HotkeyChanged ( settingsManager.CurrentSettings ) ;

            if ( changes.HeightChanged ) HeightChanged ( settingsManager.CurrentSettings ) ;
        }
        catch ( Exception e )
        {
            logger.Error ( e ,
                           "Failed to store settings" ) ;

            throw new InvalidOperationException ( "Failed to store settings" ) ;
        }
    }

    private void LockChanged ( ISettings settings )
    {
        logger.Information ( "Advanced Locked settings have changed..." ) ;

        settingsChanges.LockSettingsChanged.OnNext ( settings.DeviceSettings.DeviceLocked ) ;
    }

    private void HotkeyChanged ( ISettings settings )
    {
        logger.Information ( "Hotkey settings have changed. GlobalHotkeysEnabled: {Enabled}" ,
                             settings.HotkeySettings.GlobalHotkeysEnabled ) ;

        settingsChanges.HotkeySettingsChanged.OnNext ( settings.HotkeySettings.GlobalHotkeysEnabled ) ;

        logger.Debug ( "Published HotkeySettingsChanged notification with value: {Enabled}" ,
                       settings.HotkeySettings.GlobalHotkeysEnabled ) ;
    }

    private void HeightChanged ( ISettings settings )
    {
        logger.Information ( "Height settings have changed." ) ;

        settingsChanges.HeightSettingsChanged.OnNext ( true ) ;

        logger.Debug ( "Published HeightSettingsChanged notification. Settings = {Settings}" ,
                       settings ) ;
    }

    private void AdvancedSettingsChanged ( bool advancedChanged )
    {
        logger.Information ( "Advanced settings have changed, reconnecting..." ) ;

        settingsChanges.AdvancedSettingsChanged.OnNext ( advancedChanged ) ;
    }

    private static ApplicationTheme ParseThemeName ( string themeName )
    {
        return Enum.TryParse < ApplicationTheme > ( themeName ,
                                                    out var parsedTheme ) &&
               parsedTheme is ApplicationTheme.Light or ApplicationTheme.Dark or ApplicationTheme.HighContrast
                   ? parsedTheme
                   : ApplicationTheme.Light ;
    }

    private ( string Name , ulong Address ) GetNormalizedDevice ( ISettingsViewModel model )
    {
        return ( converters.DeviceNameConverter.DefaultIfEmpty ( model.DeskName ) ,
                 converters.DeviceAddressToULongConverter.DefaultIfEmpty ( model.DeskAddress ) ) ;
    }

    private sealed record HeightSnapshot (
        uint Standing ,
        string StandingName ,
        uint Seating ,
        string SeatingName ,
        uint Custom1 ,
        string Custom1Name ,
        uint Custom2 ,
        string Custom2Name ,
        uint MinHeight ,
        uint MaxHeight ,
        uint LastKnownHeight ,
        bool StandingVisible ,
        bool SeatingVisible ,
        bool Custom1Visible ,
        bool Custom2Visible ) ;

    private sealed record DeviceSnapshot (
        string Name ,
        ulong Address ,
        bool Locked ,
        bool NotificationsEnabled ,
        bool StopVisible ,
        uint MaxSpeedToStopMovement ) ;

    private sealed record HotkeySnapshot (
        bool GlobalHotkeysEnabled ,
        string StandingKey ,
        string StandingModifiers ,
        string SeatingKey ,
        string SeatingModifiers ,
        string Custom1Key ,
        string Custom1Modifiers ,
        string Custom2Key ,
        string Custom2Modifiers ) ;

    private sealed record SettingsSnapshot (
        HeightSnapshot Heights ,
        DeviceSnapshot Device ,
        HotkeySnapshot Hotkeys ,
        string ThemeName ) ;

    private readonly record struct SettingsChangeSet (
        bool AdvancedChanged ,
        bool LockChanged ,
        bool HotkeyChanged ,
        bool HeightChanged ,
        bool OtherChanged )
    {
        public bool AnyChanged => AdvancedChanged || LockChanged || HotkeyChanged || HeightChanged || OtherChanged ;
    }
}
