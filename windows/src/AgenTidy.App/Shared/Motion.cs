using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace AgenTidy.App;

/// Small animations. None of them run when Windows' animation effects are off.
public static class Motion
{
    private static readonly UISettings settings = new();

    public static bool IsOn => settings.AnimationsEnabled || IsForced;
    /// For trying them out over Remote Desktop, which turns them off.
    public static bool IsForced { get; set; }

    /// Appears after a beat, so its text never overlaps the old screen's.
    public static T FadeIn<T>(this T element, double seconds = 0.28, double delay = 0) where T : FrameworkElement => element.Rise(0, seconds, delay);

    /// Fades in while moving up into place.
    public static T Rise<T>(this T element, double distance, double seconds = 0.45, double delay = 0) where T : FrameworkElement
    {
        if (!IsOn) return element;
        element.Opacity = 0;
        var board = new Storyboard();
        board.Animate(element, "Opacity", 0, 1, seconds, delay);
        if (distance != 0) board.Animate(Transform(element), "TranslateY", distance, 0, seconds, delay);
        // Once only: views are loaded again when they move.
        void Start(object sender, RoutedEventArgs args)
        {
            element.Loaded -= Start;
            board.Begin();
        }
        element.Loaded += Start;
        return element;
    }

    /// The transform the animations share.
    public static CompositeTransform Transform(UIElement element)
    {
        if (element.RenderTransform is CompositeTransform transform) return transform;
        transform = new CompositeTransform();
        element.RenderTransform = transform;
        element.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        return transform;
    }

    public static DoubleAnimation Animate(this Storyboard board, DependencyObject target, string property, double? from, double to, double seconds, double delay = 0, EasingFunctionBase? ease = null)
    {
        var animation = new DoubleAnimation
        {
            From = from, To = to, Duration = TimeSpan.FromSeconds(seconds), BeginTime = TimeSpan.FromSeconds(delay),
            EasingFunction = ease ?? new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        board.Children.Add(animation);
        return animation;
    }

    /// From where it is now to `to`.
    public static void Glide(DependencyObject target, double seconds, EasingFunctionBase? ease, params (string Property, double To)[] goals)
    {
        var board = new Storyboard();
        foreach (var (property, to) in goals) board.Animate(target, property, null, to, IsOn ? seconds : 0, 0, ease);
        board.Begin();
    }
}
