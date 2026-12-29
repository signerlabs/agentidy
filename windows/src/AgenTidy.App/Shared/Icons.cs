using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// The symbols, by the names the shared code uses for them. Only glyphs that both Segoe Fluent Icons
/// (Windows 11) and Segoe MDL2 Assets (Windows 10) have.
public static class Icons
{
    /// Neither font has one.
    private const string Sparkles = "M7,0 C7.6,4.4 9.6,6.4 14,7 C9.6,7.6 7.6,9.6 7,14 C6.4,9.6 4.4,7.6 0,7 C4.4,6.4 6.4,4.4 7,0 Z M13,0 C13.25,1.75 14.25,2.75 16,3 C14.25,3.25 13.25,4.25 13,6 C12.75,4.25 11.75,3.25 10,3 C11.75,2.75 12.75,1.75 13,0 Z";

    private static string Glyph(string symbol) => symbol switch
    {
        "checklist" => "\uE9D5",
        "square.grid.2x2" => "\uECA5",
        "slider.horizontal.3" => "\uE9E9",
        "clock.arrow.circlepath" => "\uE81C",
        "icloud" => "\uE753",
        "person.crop.circle" => "\uE77B",
        "person" => "\uE77B",
        "gearshape" => "\uE713",
        "arrow.clockwise" => "\uE72C",
        "arrow.uturn.backward" => "\uE7A7",
        "arrow.up.right" => "\uE8A7",
        "arrow.down" => "\uE74B",
        "arrow.down.app" => "\uE896",
        "arrow.right" or "arrow.turn.down.right" => "\uE72A",
        "chevron.left" => "\uE76B",
        "chevron.right" => "\uE76C",
        "chevron.down" => "\uE70D",
        "checkmark" => "\uE73E",
        "plus" => "\uE710",
        "minus" => "\uE738",
        "xmark" => "\uE711",
        "switch.2" => "\uE8AB",
        "exclamationmark.circle" => "\uE783",
        "info.circle" or "theatermasks" => "\uE946",
        "equal.circle" => "\uE94E",
        "key" or "person.badge.key" => "\uE8D7",
        "lock" or "eye.slash" => "\uE72E",
        "lock.open" => "\uE785",
        "text.page" or "doc.badge.ellipsis" => "\uE8A5",
        "doc.on.doc" => "\uE8C8",
        "folder.badge.questionmark" => "\uE8B7",
        "shippingbox" => "\uE7B8",
        "wand.and.stars" => "\uE735",
        "powerplug" => "\uE703",
        "puzzlepiece.extension" => "\uEA86",
        "laptopcomputer.and.arrow.down" => "\uE7F8",
        "desktopcomputer" => "\uE7F4",
        "terminal" => "\uE756",
        "macwindow" => "\uE737",
        "magnifyingglass" => "\uE721",
        _ => "\uE946"
    };

    public static FrameworkElement Icon(string symbol, double size, Brush brush)
    {
        if (symbol == "sparkles")
        {
            var geometry = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), Sparkles);
            return new Viewbox { Width = size, Height = size, Child = new PathIcon { Data = geometry, Foreground = brush }, VerticalAlignment = VerticalAlignment.Center };
        }
        return new FontIcon { Glyph = Glyph(symbol), FontFamily = Fonts.Symbols, FontSize = size, Foreground = brush, VerticalAlignment = VerticalAlignment.Center };
    }

    /// A symbol on a filled circle.
    public static FrameworkElement Disc(string symbol, double size, Brush fill, Brush mark) => new Border
    {
        Width = size, Height = size, CornerRadius = new(size / 2), Background = fill, VerticalAlignment = VerticalAlignment.Center,
        Child = Icon(symbol, size * 0.5, mark).Centered()
    };
}
