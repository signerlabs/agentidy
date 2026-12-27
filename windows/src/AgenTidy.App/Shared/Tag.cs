using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace AgenTidy.App;

/// A small colored label.
public sealed partial class Tag : UserControl
{
    public Tag(string title, Color? color = null, string? symbol = null)
    {
        IsTabStop = false;
        VerticalAlignment = VerticalAlignment.Center;
        var label = new Border
        {
            Height = 22, Padding = new Thickness(9, 0, 9, 0),
            Background = color is { } tint && !Palette.IsContrast ? new SolidColorBrush(tint.With(0.22)) : Palette.Fill,
            BorderBrush = Palette.Edge, BorderThickness = new Thickness(1),
            Child = Ui.Line(5, symbol is null ? null : Icons.Icon(symbol, 11, Palette.Text), Ui.Text(title, 12.5, Palette.Text, Ui.Medium).Middle())
        };
        Content = label.RoundEnds(radius => label.CornerRadius = radius);
    }
}
