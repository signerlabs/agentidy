using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace AgenTidy.App;

/// A bar as long as a share of the width it is given.
public sealed partial class LoadBar : Grid
{
    private readonly Border bar;
    private readonly double share;
    /// The share the bar had before. It moves from there the first time it is laid out.
    private double? from;
    private Storyboard? moving;

    public LoadBar(double share, Brush fill, double height, double? from = null)
    {
        this.share = share;
        this.from = from;
        Height = height;
        bar = new Border { Width = 0, Height = height, CornerRadius = new CornerRadius(height / 2), Background = fill, HorizontalAlignment = HorizontalAlignment.Left };
        Children.Add(bar);
        SizeChanged += (_, _) => Fit();
    }

    private void Fit()
    {
        // An animation that has ended still holds the width it ended on.
        moving?.Stop();
        moving = null;
        var start = from;
        from = null;
        bar.Width = Length(share);
        if (start is not { } old || old == share || !Motion.IsOn) return;
        var board = new Storyboard();
        board.Animate(bar, "Width", Length(old), Length(share), 0.35).EnableDependentAnimation = true;
        board.Completed += (_, _) =>
        {
            if (moving != board) return;
            board.Stop();
            moving = null;
        };
        moving = board;
        board.Begin();
    }

    /// Never shorter than a dot, so a small number still shows.
    private double Length(double share) => share > 0 ? Math.Max(Height, ActualWidth * Math.Min(share, 1)) : 0;
}
