using Idasen.SystemTray.Win11.Interfaces ;

namespace Idasen.SystemTray.Win11.ViewModels.Windows ;

public sealed class DeskActionCoordinator
{
    private readonly IUiDeskManager _uiDeskManager ;

    public DeskActionCoordinator ( IUiDeskManager uiDeskManager )
    {
        _uiDeskManager = uiDeskManager ?? throw new ArgumentNullException ( nameof ( uiDeskManager ) ) ;
    }

    public bool IsActionInProgress { get ; private set ; }

    public bool CanStartAction => ! IsActionInProgress && _uiDeskManager.IsInitialize ;

    public bool IsReady ( bool mustBeConnected )
    {
        return ! IsActionInProgress                                                  &&
               _uiDeskManager is { IsInitialize: true , IsConnected: var connected } &&
               connected == mustBeConnected ;
    }

    public bool TryBeginAction ( )
    {
        if ( IsActionInProgress || ! _uiDeskManager.IsInitialize )
            return false ;

        IsActionInProgress = true ;
        return true ;
    }

    public void EndAction ( )
    {
        IsActionInProgress = false ;
    }
}
