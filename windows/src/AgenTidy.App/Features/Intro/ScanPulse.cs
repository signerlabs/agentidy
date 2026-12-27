using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;

namespace AgenTidy.App;

/// Rings that spread out from the keys while the scan runs.
public sealed partial class ScanPulse : UserControl
{
    private const int Rings = 3;
    private const double Seconds = 3.2;

    public ScanPulse()
    {
        IsTabStop = false;
        this.Silent();
        var layer = new Grid();
        var board = new Storyboard();
        for (var index = 0; index < Rings; index++)
        {
            var ring = new Ellipse { Width = 756, Height = 756, Stroke = Palette.Mint, StrokeThickness = 2, Opacity = 0 }.Centered();
            ring.Margin = new Thickness(-68);
            layer.Children.Add(ring);
            var transform = Motion.Transform(ring);
            foreach (var (target, property, from, to) in new (DependencyObject, string, double, double)[] { (transform, "ScaleX", 0.37, 1), (transform, "ScaleY", 0.37, 1), (ring, "Opacity", 0.4, 0) })
            {
                var animation = board.Animate(target, property, from, to, Seconds, index * Seconds / Rings, new PowerEase { Power = 1 });
                animation.RepeatBehavior = RepeatBehavior.Forever;
            }
        }
        Content = layer;
        Loaded += (_, _) => board.Begin();
        Unloaded += (_, _) => board.Stop();
    }
}
