using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// A recommendation on a deep green card. The reason comes first, since that is why it is here.
public sealed partial class PickCard : UserControl
{
    private static readonly Brush green = new LinearGradientBrush
    {
        StartPoint = new(1, 0), EndPoint = new(0, 1),
        GradientStops = { new GradientStop { Color = Palette.Rgb(0x0D735C), Offset = 0 }, new GradientStop { Color = Palette.Rgb(0x054036), Offset = 1 } }
    };

    public PickCard(CatalogItem item)
    {
        IsTabStop = false;
        RequestedTheme = ElementTheme.Dark;
        var open = CatalogCard.Open(item, Ui.Column(4,
            new CatalogIcon(item, 52).Leading().Pad(bottom: 10),
            item.Reason is null ? null : Ui.Text(item.Reason, 14, Palette.Mint, Ui.Medium).Pad(bottom: 2),
            Ui.Text(item.Name, 20, Palette.OnGreen(), Ui.Bold),
            Ui.Text(item.Summary, brush: Palette.OnGreen(0.84)).Spaced(21)));
        Content = Ui.Card(CatalogCard.Stack(open, CatalogCard.Footer(item, PillButton.Look.Light)), Metrics.TileCorner, new Thickness(20), Palette.IsContrast ? Palette.Panel : green);
    }
}
