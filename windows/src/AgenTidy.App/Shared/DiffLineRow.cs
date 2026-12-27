using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.Text;

namespace AgenTidy.App;

public sealed partial class DiffLineRow : UserControl
{
    public DiffLineRow(DiffLine line)
    {
        IsTabStop = false;
        var (mark, name, background) = line.Kind switch
        {
            DiffLineKind.Removed => ("−", "Removed", Palette.Removed),
            DiffLineKind.Added => ("+", "Added", Palette.Added),
            _ => ("", "", Palette.Clear)
        };
        var isContext = line.Kind == DiffLineKind.Context;
        var text = Ui.Code(line.Text, isContext ? Palette.Secondary : Palette.Text).Selectable();
        if (line.Kind == DiffLineKind.Removed) text.TextDecorations = TextDecorations.Strikethrough;
        var marker = Ui.Code(mark).Sized(10).Top();
        if (isContext) marker.Silent(); else marker.Named(name);
        Content = new Border { Background = background, Padding = new Thickness(Metrics.Medium, 5, Metrics.Medium, 5), Child = new Row(Metrics.Small, marker, text.Fill()) };
    }
}
