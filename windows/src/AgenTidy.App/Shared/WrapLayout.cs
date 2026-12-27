using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace AgenTidy.App;

/// Places views in rows and starts a new row when one is full.
public sealed partial class WrapLayout : Panel
{
    private readonly double spacing;

    public WrapLayout(double spacing = 10) => this.spacing = spacing;

    protected override Size MeasureOverride(Size available)
    {
        foreach (var child in Children) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var places = Places(available.Width);
        return places.Count == 0 ? default : new Size(places.Max(place => place.Right), places.Max(place => place.Bottom));
    }

    protected override Size ArrangeOverride(Size final)
    {
        foreach (var (child, place) in Children.Zip(Places(final.Width))) child.Arrange(place);
        return final;
    }

    private List<Rect> Places(double width)
    {
        double x = 0, y = 0, rowHeight = 0;
        List<Rect> places = [];
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            // Hidden ones take no spacing either.
            if (size.Width == 0)
            {
                places.Add(default);
                continue;
            }
            if (x > 0 && x + size.Width > width + 0.5)
            {
                x = 0;
                y += rowHeight + spacing;
                rowHeight = 0;
            }
            places.Add(new Rect(x, y, size.Width, size.Height));
            x += size.Width + spacing;
            rowHeight = Math.Max(rowHeight, size.Height);
        }
        return places;
    }
}
