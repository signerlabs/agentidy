using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace AgenTidy.App;

/// Every color in the app. The brushes are shared, and change in place when Windows goes from light to dark
/// or to a contrast theme, so everything drawn with them follows.
public static class Palette
{
    private sealed record Role(SolidColorBrush Brush, Color Light, Color Dark, UIElementType? Contrast);

    private static readonly List<Role> roles = [];
    private static readonly Dictionary<double, SolidColorBrush> onGreen = [], glass = [];
    private static readonly UISettings settings = new();

    // The pages, which are light or dark like the rest of Windows.
    public static SolidColorBrush Panel { get; } = Add(Rgb(0xFFFFFF), Rgb(0x151C19), UIElementType.Window);
    public static SolidColorBrush Card { get; } = Add(Rgb(0xF2F6F4), Rgb(0x202925), UIElementType.Window);
    public static SolidColorBrush Raised { get; } = Add(Rgb(0xFFFFFF), Rgb(0x2C3733), UIElementType.Window);
    public static SolidColorBrush Text { get; } = Add(Rgb(0, 0.88), Rgb(0xFFFFFF, 0.92), UIElementType.WindowText);
    public static SolidColorBrush Secondary { get; } = Add(Rgb(0, 0.6), Rgb(0xFFFFFF, 0.66), UIElementType.WindowText);
    public static SolidColorBrush Faint { get; } = Add(Rgb(0, 0.3), Rgb(0xFFFFFF, 0.32), UIElementType.GrayText);
    public static SolidColorBrush Tint { get; } = Add(Rgb(0x0A6E5A), Rgb(0x2E9E84), UIElementType.Highlight);
    public static SolidColorBrush OnTint { get; } = Add(Rgb(0xFFFFFF), Rgb(0xFFFFFF), UIElementType.HighlightText);
    /// The tint as text: links and symbols.
    public static SolidColorBrush Link { get; } = Add(Rgb(0x0A6E5A), Rgb(0x4DBFA3), UIElementType.Hotlight);
    public static SolidColorBrush TintFill { get; } = Add(Rgb(0x0A6E5A, 0.13), Rgb(0x2E9E84, 0.2), UIElementType.Window);
    public static SolidColorBrush Fill { get; } = Add(Rgb(0, 0.07), Rgb(0xFFFFFF, 0.09), UIElementType.ButtonFace);
    public static SolidColorBrush Hover { get; } = Add(Rgb(0, 0.04), Rgb(0xFFFFFF, 0.05), UIElementType.Window);
    public static SolidColorBrush Line { get; } = Add(Rgb(0, 0.1), Rgb(0xFFFFFF, 0.12), UIElementType.WindowText);
    public static SolidColorBrush Alert { get; } = Add(Rgb(0xC42B1C), Rgb(0xFF99A4), UIElementType.WindowText);
    public static SolidColorBrush Removed { get; } = Add(Rgb(0xFF3B30, 0.13), Rgb(0xFF453A, 0.18), UIElementType.Window);
    public static SolidColorBrush Added { get; } = Add(Rgb(0x34C759, 0.15), Rgb(0x32D74B, 0.16), UIElementType.Window);
    /// Invisible, except in a contrast theme, where fills don't tell things apart.
    public static SolidColorBrush Edge { get; } = Add(Rgb(0, 0), Rgb(0, 0), UIElementType.WindowText);

    // The green window, which looks the same in light and dark.
    public static SolidColorBrush Mint { get; } = Add(Rgb(0x8FF2C9), UIElementType.Highlight);
    public static SolidColorBrush DeepGreen { get; } = Add(Rgb(0x053D33), UIElementType.HighlightText);
    public static SolidColorBrush Bright { get; } = Add(Rgb(0xFFFFFF, 0.94), UIElementType.Highlight);
    public static SolidColorBrush Clear { get; } = new(Color.FromArgb(0, 0, 0, 0));

    public static Color Coral { get; } = Rgb(0xFF6B57);
    public static Color Amber { get; } = Rgb(0xFABD4A);
    public static Color Aqua { get; } = Rgb(0x3DC2D6);
    public static Color Violet { get; } = Rgb(0x8F7AFF);
    public static Color MintColor { get; } = Rgb(0x8FF2C9);

    public static bool IsContrast { get; private set; }
    public static bool IsContrastForced { get; set; }
    /// After the colors changed. Pictures and gradients have to follow by themselves.
    public static event Action? Changed;

    /// White text on the green window.
    public static SolidColorBrush OnGreen(double opacity = 1) => Shared(onGreen, opacity, UIElementType.WindowText);

    /// A light pane on the green window.
    public static SolidColorBrush Glass(double opacity) => Shared(glass, opacity, UIElementType.Window);

    public static Color Rgb(uint value, double opacity = 1) => Color.FromArgb((byte)Math.Round(opacity * 255), (byte)(value >> 16), (byte)(value >> 8), (byte)value);

    public static Color With(this Color color, double opacity) => Color.FromArgb((byte)Math.Round(opacity * 255), color.R, color.G, color.B);

    public static void Use(ElementTheme theme, bool isContrast)
    {
        IsDark = theme == ElementTheme.Dark;
        IsContrast = isContrast;
        foreach (var role in roles) Paint(role);
        Changed?.Invoke();
    }

    private static bool IsDark { get; set; }

    private static void Paint(Role role) =>
        role.Brush.Color = IsContrast && role.Contrast is { } contrast ? settings.UIElementColor(contrast) : IsDark ? role.Dark : role.Light;

    private static SolidColorBrush Add(Color light, Color dark, UIElementType? contrast)
    {
        var role = new Role(new SolidColorBrush(light), light, dark, contrast);
        roles.Add(role);
        Paint(role);
        return role.Brush;
    }

    private static SolidColorBrush Add(Color color, UIElementType contrast) => Add(color, color, contrast);

    private static SolidColorBrush Shared(Dictionary<double, SolidColorBrush> brushes, double opacity, UIElementType contrast)
    {
        if (!brushes.TryGetValue(opacity, out var brush)) brushes[opacity] = brush = Add(Rgb(0xFFFFFF, opacity), contrast);
        return brush;
    }
}
