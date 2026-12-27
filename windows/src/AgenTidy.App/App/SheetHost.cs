using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// Shows one sheet in the middle of the window and keeps the rest of it out of reach.
public sealed partial class SheetHost : UserControl
{
    private readonly Grid layer = new() { Background = new SolidColorBrush(Palette.Rgb(0, 0.5)) };
    private DependencyObject? focusedBefore;

    public SheetHost()
    {
        IsTabStop = false;
        Visibility = Visibility.Collapsed;
        TabFocusNavigation = KeyboardNavigationMode.Cycle;
        Content = layer;
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    public void Show(FrameworkElement? sheet)
    {
        if (sheet is null)
        {
            if (!IsOpen) return;
            Visibility = Visibility.Collapsed;
            layer.Children.Clear();
            if (focusedBefore is Control { IsLoaded: true, IsEnabled: true } control) control.Focus(FocusState.Programmatic); else Navigation.FocusSidebar();
            focusedBefore = null;
            return;
        }
        if (!IsOpen)
        {
            focusedBefore = XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;
            Visibility = Visibility.Visible;
            layer.FadeIn(0.15);
        }
        layer.Children.Clear();
        var frame = new Border
        {
            Child = sheet, Background = Palette.Panel, CornerRadius = new CornerRadius(Metrics.PanelCorner),
            BorderBrush = Palette.Line, BorderThickness = new Thickness(1), Margin = new Thickness(24, Metrics.TitleBar + 4, 24, 16)
        }.Centered();
        AutomationProperties.SetIsDialog(frame, true);
        layer.Children.Add(frame.Rise(10, 0.22));
    }
}
