using System.Windows.Threading ;
using Idasen.SystemTray.Win11.Interfaces ;

namespace Idasen.SystemTray.Win11.Utils ;

public sealed class WpfUiDispatcher : IUiDispatcher
{
    private static Dispatcher ? CurrentDispatcher => Application.Current?.Dispatcher ;

    public bool IsAvailable => CurrentDispatcher is not null ;

    public async Task InvokeAsync ( Action action )
    {
        ArgumentNullException.ThrowIfNull ( action ) ;

        var dispatcher = CurrentDispatcher ??
                         throw new InvalidOperationException ( "The UI dispatcher is unavailable." ) ;
        await dispatcher.InvokeAsync ( action ).Task.ConfigureAwait ( false ) ;
    }

    public void Invoke ( Action action )
    {
        ArgumentNullException.ThrowIfNull ( action ) ;

        var dispatcher = CurrentDispatcher ??
                         throw new InvalidOperationException ( "The UI dispatcher is unavailable." ) ;
        dispatcher.Invoke ( action ) ;
    }
}
