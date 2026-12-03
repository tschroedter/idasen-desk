namespace Idasen.SystemTray.Win11.ViewModels.Pages ;

public static class HotkeyModifierController
{
    private static readonly char [ ] Separators = [',' , ' '] ;

    public static bool Contains ( string modifierString ,
                                  string modifier )
    {
        return Parse ( modifierString )
           .Any ( parsedModifier => string.Equals ( parsedModifier ,
                                                    modifier ,
                                                    StringComparison.OrdinalIgnoreCase ) ) ;
    }

    public static string Update ( string modifierString ,
                                  string modifier ,
                                  bool add )
    {
        var modifiers = Parse ( modifierString ) ;

        if ( add )
        {
            if ( ! modifiers.Contains ( modifier ) )
                modifiers.Add ( modifier ) ;
        }
        else
        {
            modifiers.Remove ( modifier ) ;
        }

        return string.Join ( ", " ,
                             modifiers ) ;
    }

    private static List < string > Parse ( string modifierString )
    {
        if ( string.IsNullOrWhiteSpace ( modifierString ) )
            return [] ;

        return
        [
            .. modifierString
              .Split ( Separators ,
                       StringSplitOptions.RemoveEmptyEntries )
              .Select ( modifier => modifier.Trim ( ) )
              .Where ( modifier => ! string.IsNullOrEmpty ( modifier ) )
        ] ;
    }
}
