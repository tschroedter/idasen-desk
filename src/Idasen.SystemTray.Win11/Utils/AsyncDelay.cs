using Idasen.SystemTray.Win11.Interfaces ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class AsyncDelay : IAsyncDelay
{
    public Task DelayAsync ( TimeSpan delay ,
                             CancellationToken token )
    {
        return Task.Delay ( delay ,
                            token ) ;
    }
}
