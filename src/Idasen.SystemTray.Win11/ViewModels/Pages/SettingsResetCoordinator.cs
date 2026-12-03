using Idasen.SystemTray.Win11.Interfaces ;
using Serilog ;

namespace Idasen.SystemTray.Win11.ViewModels.Pages ;

public sealed class SettingsResetCoordinator
{
    private readonly Func < CancellationToken , Task > _loadSettings ;
    private readonly ILogger                           _logger ;
    private readonly Action < bool >                   _setLoading ;
    private readonly ILoggingSettingsManager           _settingsManager ;

    public SettingsResetCoordinator (
        ILoggingSettingsManager settingsManager ,
        ILogger logger ,
        Func < CancellationToken , Task > loadSettings ,
        Action < bool > setLoading )
    {
        _settingsManager = settingsManager ?? throw new ArgumentNullException ( nameof ( settingsManager ) ) ;
        _logger          = logger          ?? throw new ArgumentNullException ( nameof ( logger ) ) ;
        _loadSettings    = loadSettings    ?? throw new ArgumentNullException ( nameof ( loadSettings ) ) ;
        _setLoading      = setLoading      ?? throw new ArgumentNullException ( nameof ( setLoading ) ) ;
    }

    public async Task ResetAsync ( Func < Task < bool > > confirmReset )
    {
        ArgumentNullException.ThrowIfNull ( confirmReset ) ;

        try
        {
            if ( ! await confirmReset ( ) )
                return ;

            _setLoading ( true ) ;
            await _settingsManager.ResetSettingsAsync ( CancellationToken.None ) ;
            await _loadSettings ( CancellationToken.None ) ;
        }
        catch ( Exception ex )
        {
            _logger.Error ( ex ,
                            "Failed to reset settings" ) ;
        }
        finally
        {
            _setLoading ( false ) ;
        }
    }
}
