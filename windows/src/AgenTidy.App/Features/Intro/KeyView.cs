using AgenTidy.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace AgenTidy.App;

/// One key. The dark and lit pictures share a frame, so lighting up is a cross-fade.
public sealed partial class KeyView : UserControl
{
    private readonly Image lit;

    /// `beat` is extra seconds per float, so the keys drift out of step.
    public KeyView(AssetKind kind, double beat)
    {
        IsTabStop = false;
        lit = Picture.Image($"Art/key-{kind.RawValue}");
        var key = Ui.Layers(new Picture($"Art/key-{kind.RawValue}-off", blur: 40, drop: 26, opacity: 0.32), lit);
        Content = key;
        this.Silent();
        if (!Motion.IsOn) return;
        var floating = new Storyboard { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = true };
        floating.Animate(Motion.Transform(key), "TranslateY", -5, 7, 2.1 + beat, 0, new SineEase { EasingMode = EasingMode.EaseInOut });
        Loaded += (_, _) => floating.Begin();
        Unloaded += (_, _) => floating.Stop();
    }

    public void Light(bool isLit) => Motion.Glide(lit, 0.45, null, ("Opacity", isLit ? 1 : 0));

    /// Rises while the scan looks for its kind.
    public void Lift(bool isActive) =>
        Motion.Glide(Motion.Transform(this), 0.5, new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut }, ("TranslateY", isActive ? -26 : 0));
}
