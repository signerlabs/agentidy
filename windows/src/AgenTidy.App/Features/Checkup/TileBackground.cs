using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using RadialGradientBrush = Microsoft.UI.Xaml.Media.RadialGradientBrush;

namespace AgenTidy.App;

/// Tinted glass for tiles on the green window. The light comes from the corner with the picture.
public sealed partial class TileBackground : UserControl
{
    private readonly Border glass, light;
    private readonly RadialGradientBrush glow = new() { Center = new Point(1, 0), GradientOrigin = new Point(1, 0) };

    public TileBackground()
    {
        IsTabStop = false;
        var corner = new CornerRadius(Metrics.TileCorner);
        glass = new Border { CornerRadius = corner };
        light = new Border { CornerRadius = corner, Background = glow };
        Content = Ui.Layers(glass, light, new Border { CornerRadius = corner, BorderBrush = Palette.OnGreen(0.14), BorderThickness = new Thickness(1) });
        // The light reaches equally far in tiles of any size.
        SizeChanged += (_, args) => (glow.RadiusX, glow.RadiusY) = (340 / args.NewSize.Width, 340 / args.NewSize.Height);
    }

    public void Show(Color tint, bool isHovered)
    {
        glass.Background = Palette.Glass(isHovered ? 0.12 : 0.08);
        light.Visibility = Palette.IsContrast ? Visibility.Collapsed : Visibility.Visible;
        glow.GradientStops.Clear();
        glow.GradientStops.Add(new GradientStop { Color = tint.With(isHovered ? 0.52 : 0.40), Offset = 0 });
        glow.GradientStops.Add(new GradientStop { Color = tint.With(0), Offset = 1 });
    }
}
