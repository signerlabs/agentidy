using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// The round-ended button used everywhere in the app.
public sealed partial class PillButton : Button
{
    public enum Look
    {
        /// The main action on a light page.
        Primary,
        /// Everything else on a light page.
        Quiet,
        /// The main action on the green window.
        Light,
        /// Everything else on the green window.
        Glass
    }

    private readonly bool isLarge;
    private readonly string? symbol;

    /// Pressed with Enter, wherever the focus is.
    public bool IsDefault { get; init; }
    /// Pressed with Escape.
    public bool IsCancel { get; init; }

    public PillButton(string title, Action click, Look look = Look.Quiet, bool isLarge = false, string? symbol = null, bool isDestructive = false)
    {
        this.isLarge = isLarge;
        this.symbol = symbol;
        Style = (Style)Application.Current.Resources["PillButton"];
        Height = isLarge ? 50 : 36;
        this.RoundEnds(radius => CornerRadius = radius);
        Padding = new Thickness(isLarge ? 26 : 16, 0, isLarge ? 26 : 16, 0);
        FontSize = isLarge ? Fonts.Reading : 14.5;
        VerticalAlignment = VerticalAlignment.Center;
        BorderBrush = Palette.Edge;
        Use(look, isDestructive);
        Title = title;
        Click += (_, _) => click();
    }

    public string Title
    {
        get;
        set
        {
            field = value;
            var text = new TextBlock { Text = value, TextWrapping = TextWrapping.NoWrap };
            Content = symbol is null ? text : Ui.Line(8, Icons.Icon(symbol, FontSize, Foreground), text);
            this.Named(value);
        }
    } = "";

    public void Use(Look look, bool isDestructive = false)
    {
        (Brush background, Brush foreground) = look switch
        {
            Look.Primary => (Palette.Tint, Palette.OnTint),
            Look.Light => (Palette.Bright, Palette.DeepGreen),
            Look.Glass => (Palette.Glass(0.1), Palette.OnGreen()),
            _ => (Palette.Fill, isDestructive ? Palette.Alert : Palette.Text)
        };
        Background = background;
        Foreground = foreground;
    }

    /// The buttons on show in a part of the window.
    public static IEnumerable<PillButton> Inside(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is UIElement { Visibility: Visibility.Collapsed }) continue;
            if (child is PillButton button) yield return button;
            foreach (var inner in Inside(child)) yield return inner;
        }
    }

    /// Runs the action, as a click would.
    public void Press() => new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(this).Invoke();
}
