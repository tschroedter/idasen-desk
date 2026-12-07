using System.ComponentModel ;
using System.Reactive.Subjects ;
using System.Windows ;
using FluentAssertions ;
using Idasen.SystemTray.Win11.Interfaces ;
using Idasen.SystemTray.Win11.TraySettings ;
using Idasen.SystemTray.Win11.Utils ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;
using Idasen.TestLogger ;
using Microsoft.Reactive.Testing ;
using NSubstitute ;

namespace Idasen.SystemTray.Win11.Tests.ViewModels.Pages ;

public sealed class SettingsPersistenceCoordinatorTests : IDisposable
{
    private readonly InMemoryLogger          _logger                = new( ) ;
    private readonly IMainWindow             _mainWindow            = Substitute.For < IMainWindow > ( ) ;
    private readonly PropertyChangedSource   _propertyChangedSource = new( ) ;
    private readonly TestScheduler           _scheduler             = new( ) ;
    private readonly ISettingsViewModel      _settings              = Substitute.For < ISettingsViewModel > ( ) ;
    private readonly ILoggingSettingsManager _settingsManager       = Substitute.For < ILoggingSettingsManager > ( ) ;
    private readonly Subject < ISettings >   _settingsSaved         = new( ) ;
    private readonly ISettingsSynchronizer   _synchronizer          = Substitute.For < ISettingsSynchronizer > ( ) ;
    private readonly Subject < Visibility >  _visibilityChanges     = new( ) ;
    private          bool                    _isLoadingSettings ;

    public SettingsPersistenceCoordinatorTests ( )
    {
        _settingsManager.SettingsSaved.Returns ( _settingsSaved ) ;
        _mainWindow.VisibilityChanged.Returns ( _visibilityChanges ) ;
        _synchronizer.StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                           Arg.Any < CancellationToken > ( ) )
                     .Returns ( Task.CompletedTask ) ;
    }

    public void Dispose ( )
    {
        _settingsSaved.Dispose ( ) ;
        _visibilityChanges.Dispose ( ) ;
        _logger.Dispose ( ) ;
    }

    [ Fact ]
    public async Task PropertyChange_AutoSavesAfterDebounce ( )
    {
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _propertyChangedSource.NotifyChanged ( ) ;
        _scheduler.AdvanceBy ( TimeSpan.FromMilliseconds ( 350 ).Ticks ) ;
        await Task.Yield ( ) ;

        await _synchronizer.Received ( 1 )
                           .StoreSettingsAsync ( _settings ,
                                                 Arg.Any < CancellationToken > ( ) ) ;
    }

    [ Fact ]
    public async Task PropertyChangeWhileLoading_DoesNotAutoSave ( )
    {
        _isLoadingSettings = true ;
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _propertyChangedSource.NotifyChanged ( ) ;
        _scheduler.AdvanceBy ( TimeSpan.FromMilliseconds ( 350 ).Ticks ) ;
        await Task.Yield ( ) ;

        await _synchronizer.DidNotReceive ( )
                           .StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                                 Arg.Any < CancellationToken > ( ) ) ;
    }

    [ Fact ]
    public async Task HiddenWindow_StoresSettings ( )
    {
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _visibilityChanges.OnNext ( Visibility.Hidden ) ;
        await Task.Yield ( ) ;

        await _synchronizer.Received ( 1 )
                           .StoreSettingsAsync ( _settings ,
                                                 CancellationToken.None ) ;
    }

    [ Fact ]
    public async Task VisibleWindow_DoesNotStoreSettings ( )
    {
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _visibilityChanges.OnNext ( Visibility.Visible ) ;
        await Task.Yield ( ) ;

        await _synchronizer.DidNotReceive ( )
                           .StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                                 Arg.Any < CancellationToken > ( ) ) ;
    }

    [ Fact ]
    public void SettingsSaved_UpdatesLastKnownHeight ( )
    {
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _settingsSaved.OnNext ( new Settings { HeightSettings = { LastKnownDeskHeight = 125 } } ) ;
        _scheduler.Start ( ) ;

        _settings.Received ( ).LastKnownDeskHeight = 125 ;
    }

    [ Fact ]
    public async Task Dispose_PreventsFurtherSettingsSavesAndHeightUpdates ( )
    {
        var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;
        sut.Dispose ( ) ;
        _visibilityChanges.OnNext ( Visibility.Hidden ) ;
        _propertyChangedSource.NotifyChanged ( ) ;
        _settingsSaved.OnNext ( new Settings { HeightSettings = { LastKnownDeskHeight = 125 } } ) ;
        _scheduler.AdvanceBy ( TimeSpan.FromMilliseconds ( AppConfiguration.Timeouts
                                                                           .SettingsAutoSaveThrottleMilliseconds + 1 )
                                       .Ticks ) ;
        await Task.Yield ( ) ;

        await _synchronizer.DidNotReceive ( )
                           .StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                                 Arg.Any < CancellationToken > ( ) ) ;
        _settings.DidNotReceive ( ).LastKnownDeskHeight = Arg.Any < uint > ( ) ;
    }

    [ Fact ]
    public void Start_CalledTwice_SubscribesOnlyOnce ( )
    {
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _visibilityChanges.OnNext ( Visibility.Hidden ) ;

        _synchronizer.Received ( 1 ).StoreSettingsAsync ( _settings ,
                                                          CancellationToken.None ) ;
    }

    [ Fact ]
    public void Start_AfterDispose_ThrowsObjectDisposedException ( )
    {
        var sut = CreateSut ( ) ;
        sut.Dispose ( ) ;

        var act = ( ) => sut.Start ( _settings ,
                                     _propertyChangedSource ) ;

        act.Should ( ).Throw < ObjectDisposedException > ( ) ;
    }

    [ Fact ]
    public void Start_WithNullArguments_ThrowsArgumentNullException ( )
    {
        using var sut = CreateSut ( ) ;

        var nullSettings = ( ) => sut.Start ( null! ,
                                              _propertyChangedSource ) ;
        var nullPropertyChangedSource = ( ) => sut.Start ( _settings ,
                                                           null! ) ;

        nullSettings.Should ( ).Throw < ArgumentNullException > ( ).WithParameterName ( "settings" ) ;
        nullPropertyChangedSource.Should ( ).Throw < ArgumentNullException > ( )
                                 .WithParameterName ( "propertyChangedSource" ) ;
    }

    [ Fact ]
    public void PropertyChange_AutoSaveFailure_IsLogged ( )
    {
        _synchronizer.StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                           Arg.Any < CancellationToken > ( ) )
                     .Returns ( Task.FromException ( new IOException ( "write failed" ) ) ) ;
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _propertyChangedSource.NotifyChanged ( ) ;
        _scheduler.AdvanceBy ( TimeSpan.FromMilliseconds ( AppConfiguration.Timeouts
                                                                           .SettingsAutoSaveThrottleMilliseconds + 1 )
                                       .Ticks ) ;

        _logger.Contains ( "Failed to auto-save settings" ).Should ( ).BeTrue ( ) ;
        _logger.Contains ( "write failed" ).Should ( ).BeTrue ( ) ;
    }

    [ Fact ]
    public void HiddenWindow_SaveCanceled_LogsInformation ( )
    {
        _synchronizer.StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                           Arg.Any < CancellationToken > ( ) )
                     .Returns ( Task.FromException ( new OperationCanceledException ( "save canceled" ) ) ) ;
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _visibilityChanges.OnNext ( Visibility.Hidden ) ;

        _logger.Contains ( "Settings save operation was cancelled during visibility change" ).Should ( ).BeTrue ( ) ;
    }

    [ Fact ]
    public void HiddenWindow_InvalidOperationDuringSave_LogsError ( )
    {
        _synchronizer.StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                           Arg.Any < CancellationToken > ( ) )
                     .Returns ( Task.FromException ( new InvalidOperationException ( "invalid save" ) ) ) ;
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _visibilityChanges.OnNext ( Visibility.Hidden ) ;

        _logger.Contains ( "Invalid operation while saving settings on visibility change" ).Should ( ).BeTrue ( ) ;
    }

    [ Fact ]
    public void HiddenWindow_UnexpectedSaveFailure_LogsError ( )
    {
        _synchronizer.StoreSettingsAsync ( Arg.Any < ISettingsViewModel > ( ) ,
                                           Arg.Any < CancellationToken > ( ) )
                     .Returns ( Task.FromException ( new IOException ( "unexpected save failure" ) ) ) ;
        using var sut = CreateSut ( ) ;
        sut.Start ( _settings ,
                    _propertyChangedSource ) ;

        _visibilityChanges.OnNext ( Visibility.Hidden ) ;

        _logger.Contains ( "Failed to save settings when visibility changed" ).Should ( ).BeTrue ( ) ;
        _logger.Contains ( "unexpected save failure" ).Should ( ).BeTrue ( ) ;
    }

    private SettingsPersistenceCoordinator CreateSut ( )
    {
        return new SettingsPersistenceCoordinator ( _synchronizer ,
                                                    _settingsManager ,
                                                    _mainWindow ,
                                                    _scheduler ,
                                                    _logger.Logger ,
                                                    ( ) => _isLoadingSettings ) ;
    }

    private sealed class PropertyChangedSource : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler ? PropertyChanged ;

        public void NotifyChanged ( )
        {
            PropertyChanged?.Invoke ( this ,
                                      new PropertyChangedEventArgs ( "Value" ) ) ;
        }
    }
}
