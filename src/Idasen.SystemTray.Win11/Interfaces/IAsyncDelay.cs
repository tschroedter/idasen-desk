namespace Idasen.SystemTray.Win11.Interfaces ;

public interface IAsyncDelay
{
    Task DelayAsync ( TimeSpan delay ,
                      CancellationToken token ) ;
}
