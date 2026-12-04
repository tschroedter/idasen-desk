using System.Diagnostics.CodeAnalysis ;
using System.Windows.Controls ;
using System.Windows.Controls.Primitives ;
using System.Windows.Input ;
using System.Windows.Media ;
using Idasen.SystemTray.Win11.ViewModels.Pages ;
using Serilog ;
using Serilog.Events ;
using Wpf.Ui.Abstractions.Controls ;
using Wpf.Ui.Controls ;

namespace Idasen.SystemTray.Win11.Views.Pages ;

[ ExcludeFromCodeCoverage ]
public partial class SettingsPage : INavigableView < SettingsViewModel >
{
    private readonly ILogger _logger ;

    public SettingsPage ( SettingsViewModel viewModel ,
                          ILogger logger )
    {
        _logger     = logger ;
        ViewModel   = viewModel ;
        DataContext = this ;

        InitializeComponent ( ) ;

        // Capture mouse wheel events even if already handled by child controls
        AddHandler ( PreviewMouseWheelEvent ,
                     new MouseWheelEventHandler ( OnPreviewMouseWheel ) ,
                     true ) ;
    }

    public SettingsViewModel ViewModel { get ; }

    private void OnPreviewMouseWheel ( object sender ,
                                       MouseWheelEventArgs e )
    {
        var elementUnderMouse = Mouse.DirectlyOver as DependencyObject ;
        var originalSource    = e.OriginalSource as DependencyObject ;

        LogMouseWheelDiagnostics ( elementUnderMouse ,
                                   originalSource ) ;

        var insideComboBox = IsInsideComboBox ( elementUnderMouse ) || IsInsideComboBox ( originalSource ) ;
        LogComboBoxState ( insideComboBox ) ;

        if ( insideComboBox )
            return ;

        var hostScrollViewer = FindParentScrollViewer ( this ) ?? MainScrollViewer ;
        if ( hostScrollViewer is null )
            return ;

        ScrollHost ( hostScrollViewer ,
                     originalSource ,
                     e.Delta ) ;
        e.Handled = true ;
    }

    private void LogMouseWheelDiagnostics ( DependencyObject ? elementUnderMouse ,
                                            DependencyObject ? originalSource )
    {
        if ( ! _logger.IsEnabled ( LogEventLevel.Debug ) )
            return ;

        _logger.Debug ( "Mouse wheel: ElementUnderMouse={ElementType}, OriginalSource={SourceType}" ,
                        elementUnderMouse?.GetType ( ).Name ?? "null" ,
                        originalSource?.GetType ( ).Name    ?? "null" ) ;

        LogPopupPlacementTarget ( FindAssociatedPopup ( elementUnderMouse ) ,
                                  "Mouse" ) ;
        LogPopupPlacementTarget ( FindAssociatedPopup ( originalSource ) ,
                                  "Source" ) ;
    }

    private void LogPopupPlacementTarget ( Popup ? popup ,
                                           string  source )
    {
        if ( popup is null )
            return ;

        _logger.Debug ( "{Source} popup found: PlacementTarget={TargetType}" ,
                        source ,
                        popup.PlacementTarget?.GetType ( ).Name ?? "null" ) ;
    }

    private void LogComboBoxState ( bool insideComboBox )
    {
        if ( ! _logger.IsEnabled ( LogEventLevel.Debug ) )
            return ;

        _logger.Debug ( "InsideComboBox={Inside}" ,
                        insideComboBox ) ;

        if ( insideComboBox )
            _logger.Debug ( "Returning early - inside ComboBox" ) ;
    }

    private static void ScrollHost ( ScrollViewer      hostScrollViewer ,
                                     DependencyObject ? originalSource ,
                                     int               delta )
    {
        var steps = IsOverExpander ( originalSource )
                        ? 3
                        : 1 ;

        if ( delta > 0 )
            for ( var i = 0 ; i < steps ; i ++ )
                hostScrollViewer.LineUp ( ) ;
        else if ( delta < 0 )
            for ( var i = 0 ; i < steps ; i ++ )
                hostScrollViewer.LineDown ( ) ;
    }

    private static bool IsOverExpander ( DependencyObject ? originalSource )
    {
        return FindParentOfType < CardExpander > ( originalSource ) is not null ||
               FindParentOfType < Expander > ( originalSource ) is not null ;
    }

    private static ScrollViewer ? FindParentScrollViewer ( DependencyObject start )
    {
        var current = start ;
        while ( current != null )
        {
            current = VisualTreeHelper.GetParent ( current ) ;
            if ( current is ScrollViewer sv ) return sv ;
        }

        return null ;
    }

    private static T ? FindParentOfType < T > ( DependencyObject ? start )
        where T : DependencyObject
    {
        var current = start ;
        while ( current != null )
        {
            if ( current is T t ) return t ;
            current = VisualTreeHelper.GetParent ( current ) ;
        }

        return null ;
    }

    private static Popup ? FindAssociatedPopup ( DependencyObject ? element )
    {
        if ( element is null ) return null ;

        // Try to find Popup in visual tree first
        var popup = FindParentOfType < Popup > ( element ) ;
        if ( popup is not null ) return popup ;

        // For elements inside PopupRoot (separate visual tree), we need to walk up to the root
        // then check the logical parent which should be the Popup
        var                current    = element ;
        DependencyObject ? visualRoot = null ;

        var maxDepth = 0 ; // Prevent infinite loops in case of malformed visual trees

        // Walk up the visual tree to find the root
        while ( maxDepth < 100 )
        {
            visualRoot = current ;
            var parent = VisualTreeHelper.GetParent ( current ) ;
            if ( parent is null )
                // We've reached the visual root
                break ;

            current = parent ;
            maxDepth ++ ;
        }

        // Check if the visual root has a Popup as its logical parent
        if ( visualRoot is FrameworkElement { Parent: Popup popupParent1 } ) return popupParent1 ;

        // Try LogicalTreeHelper
        var logicalParent = LogicalTreeHelper.GetParent ( visualRoot! ) ;

        if ( logicalParent is Popup popupParent2 )
            return popupParent2 ;

        return null ;
    }

    private static bool IsInsideComboBox ( DependencyObject ? element )
    {
        if ( element is null ) return false ;

        // Direct check if element is a ComboBox
        if ( element is ComboBox ) return true ;

        // Check if element is inside a ComboBox or ComboBoxItem in the main visual tree
        if ( FindParentOfType < ComboBox > ( element ) is not null ) return true ;
        if ( FindParentOfType < ComboBoxItem > ( element ) is not null ) return true ;

        // Check if we're inside a Popup that belongs to a ComboBox
        // dropdowns are rendered in a Popup (separate visual tree)
        var popup = FindAssociatedPopup ( element ) ;
        if ( popup is not null )
        {
            // The PlacementTarget might be a Border or other element inside the ComboBox
            // So we need to check if the PlacementTarget itself is inside a ComboBox
            if ( popup.PlacementTarget is ComboBox ) return true ;
            if ( FindParentOfType < ComboBox > ( popup.PlacementTarget ) is not null ) return true ;
        }

        return false ;
    }
}
