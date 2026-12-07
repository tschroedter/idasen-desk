namespace Idasen.SystemTray.Win11.Interfaces ;

public interface IUiDispatcher
{
    bool IsAvailable { get ; }
    Task InvokeAsync ( Action action ) ;
    void Invoke ( Action action ) ;
}
