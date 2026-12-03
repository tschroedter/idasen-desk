using FluentAssertions ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;

namespace Idasen.SystemTray.Win11.Tests.ViewModels.Pages ;

public sealed class HotkeyModifierControllerTests
{
    [ Theory ]
    [ InlineData ( "control, ALT, sHiFt" ,
                   "Control" ,
                   true ) ]
    [ InlineData ( "Control Shift" ,
                   "Shift" ,
                   true ) ]
    [ InlineData ( "" ,
                   "Alt" ,
                   false ) ]
    [ InlineData ( "   " ,
                   "Alt" ,
                   false ) ]
    public void Contains_ParsesSeparatorsAndIgnoresCase ( string modifiers ,
                                                          string modifier ,
                                                          bool expected )
    {
        HotkeyModifierController.Contains ( modifiers ,
                                            modifier ).Should ( ).Be ( expected ) ;
    }

    [ Fact ]
    public void Update_AddsModifierWithoutDuplicate ( )
    {
        HotkeyModifierController.Update ( "Control, Alt" ,
                                          "Alt" ,
                                          true ).Should ( ).Be ( "Control, Alt" ) ;
    }

    [ Fact ]
    public void Update_AddsModifierToEmptyValue ( )
    {
        HotkeyModifierController.Update ( string.Empty ,
                                          "Shift" ,
                                          true ).Should ( ).Be ( "Shift" ) ;
    }

    [ Fact ]
    public void Update_RemovesModifier ( )
    {
        HotkeyModifierController.Update ( "Control, Alt, Shift" ,
                                          "Alt" ,
                                          false ).Should ( ).Be ( "Control, Shift" ) ;
    }

    [ Fact ]
    public void Update_RemovingLastModifierReturnsEmptyValue ( )
    {
        HotkeyModifierController.Update ( "Control" ,
                                          "Control" ,
                                          false ).Should ( ).BeEmpty ( ) ;
    }
}
