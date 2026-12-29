using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;

namespace AgenTidy.App;

/// Short ways to put views together.
public static class Ui
{
    // Segoe UI on Windows 10 has nothing between normal and semibold.
    public static readonly FontWeight Medium = FontWeights.SemiBold, SemiBold = FontWeights.SemiBold, Bold = FontWeights.Bold;

    // MARK: Text

    public static TextBlock Text(string text, double size = Fonts.Content, Brush? brush = null, FontWeight? weight = null) => new()
    {
        Text = text, FontSize = size, Foreground = brush ?? Palette.Text, FontWeight = weight ?? FontWeights.Normal,
        FontFamily = size >= Fonts.SectionTitle ? Fonts.Display : FontFamily.XamlAutoFontFamily, TextWrapping = TextWrapping.Wrap
    };

    /// A heading, which screen readers can jump to.
    public static TextBlock Heading(string text, double size, Brush? brush = null, FontWeight? weight = null)
    {
        var heading = Text(text, size, brush, weight ?? Bold);
        AutomationProperties.SetHeadingLevel(heading, size >= Fonts.PageTitle ? AutomationHeadingLevel.Level1 : AutomationHeadingLevel.Level2);
        return heading;
    }

    public static TextBlock Code(string text, Brush? brush = null)
    {
        var code = Text(text, Fonts.Code, brush);
        code.FontFamily = Fonts.Mono;
        return code;
    }

    /// Cut off at the end when it doesn't fit. The whole of it is in the tooltip.
    public static TextBlock OneLine(this TextBlock text)
    {
        text.TextWrapping = TextWrapping.NoWrap;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.IsTextTrimmedChanged += (_, _) => ToolTipService.SetToolTip(text, text.IsTextTrimmed ? text.Text : null);
        return text;
    }

    public static TextBlock Selectable(this TextBlock text)
    {
        text.IsTextSelectionEnabled = true;
        return text;
    }

    public static TextBlock Spaced(this TextBlock text, double lineHeight)
    {
        text.LineHeight = lineHeight;
        return text;
    }

    // MARK: Layout

    public static StackPanel Column(double spacing, params UIElement?[] children) => Stack(Orientation.Vertical, spacing, children);

    public static StackPanel Line(double spacing, params UIElement?[] children) => Stack(Orientation.Horizontal, spacing, children);

    private static StackPanel Stack(Orientation orientation, double spacing, UIElement?[] children)
    {
        var stack = new StackPanel { Orientation = orientation, Spacing = spacing };
        foreach (var child in children) if (child is not null) stack.Children.Add(child);
        return stack;
    }

    /// Side by side, all as wide as each other.
    public static Grid Even(double spacing, IEnumerable<UIElement> children)
    {
        var grid = new Grid { ColumnSpacing = spacing };
        foreach (var child in children)
        {
            Grid.SetColumn((FrameworkElement)child, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(child);
        }
        return grid;
    }

    /// Two views side by side, the first taking a fixed share of the width.
    public static Grid Split(double share, UIElement first, UIElement second)
    {
        var grid = Even(14, [first, second]);
        grid.ColumnDefinitions[0].Width = new GridLength(share, GridUnitType.Star);
        grid.ColumnDefinitions[1].Width = new GridLength(1 - share, GridUnitType.Star);
        return grid;
    }

    /// On top of each other, the last one in front.
    public static Grid Layers(params UIElement?[] children)
    {
        var grid = new Grid();
        foreach (var child in children) if (child is not null) grid.Children.Add(child);
        return grid;
    }

    /// A symbol and a text, which may take several lines.
    public static Row Label(string symbol, string text, Brush? brush = null, double size = Fonts.Content, FontWeight? weight = null, Brush? symbolBrush = null)
    {
        var icon = Icons.Icon(symbol, size + 1, symbolBrush ?? brush ?? Palette.Text);
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, size * 0.18, 0, 0);
        return new Row(9, icon, Text(text, size, brush, weight).Fill());
    }

    /// A tick and a text, for what a change brought.
    public static Row Ticked(string text, double size = Fonts.Content, Brush? brush = null, FontWeight? weight = null)
    {
        var tick = Icons.Disc("checkmark", size + 2, Palette.Tint, Palette.OnTint);
        tick.VerticalAlignment = VerticalAlignment.Top;
        tick.Margin = new Thickness(0, size * 0.1, 0, 0);
        return new Row(9, tick, Text(text, size, brush, weight).Fill());
    }

    public static Border Card(UIElement? child, double corner = Metrics.Corner, Thickness? padding = null, Brush? background = null) => new()
    {
        Child = child, CornerRadius = new CornerRadius(corner), Padding = padding ?? default, Background = background ?? Palette.Card,
        BorderBrush = Palette.Edge, BorderThickness = new Thickness(1)
    };

    /// Half circles at both ends. The radius is a whole number of pixels: with half a pixel, as in a 50 high button
    /// at 150%, WinUI leaves a thin line where the curve begins.
    public static T RoundEnds<T>(this T view, Action<CornerRadius> use) where T : FrameworkElement
    {
        XamlRoot? root = null;
        void Fit()
        {
            var scale = view.XamlRoot?.RasterizationScale ?? 1;
            use(new CornerRadius(Math.Floor(view.Height / 2 * scale) / scale));
        }
        void Changed(XamlRoot sender, XamlRootChangedEventArgs args) => Fit();
        view.Loaded += (_, _) =>
        {
            Fit();
            // Another screen can have another scale.
            if (root is null && view.XamlRoot is { } now) (root = now).Changed += Changed;
        };
        view.Unloaded += (_, _) =>
        {
            if (root is not null) root.Changed -= Changed;
            root = null;
        };
        Fit();
        return view;
    }

    public static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    public static ProgressRing Spinner(double size = 18) => new() { IsActive = true, Width = size, Height = size, MinWidth = 0, MinHeight = 0 };

    /// Text that works as a button.
    public static Button TextButton(string title, Brush brush, Action click, FontWeight? weight = null)
    {
        var button = new Button { Style = (Style)Application.Current.Resources["BareButton"], Content = Text(title, Fonts.Content, brush, weight), Padding = new Thickness(2) };
        button.Click += (_, _) => click();
        return button.Named(title);
    }

    /// For a button from TextButton whose text changes.
    public static void Retitle(this Button button, string title)
    {
        ((TextBlock)button.Content).Text = title;
        button.Named(title);
    }

    /// Opens a web page.
    public static Button WebLink(string title, Uri page)
    {
        var button = TextButton(title, Palette.Link, () => Shell.Open(page.AbsoluteUri));
        button.Content = Line(8, Icons.Icon("arrow.up.right", 14, Palette.Link), (UIElement)button.Content);
        return button.Tip(page.AbsoluteUri);
    }

    // MARK: Modifiers

    public static T Fill<T>(this T element) where T : FrameworkElement
    {
        Row.SetFills(element, true);
        return element;
    }

    public static T Pad<T>(this T element, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    public static T Middle<T>(this T element) where T : FrameworkElement
    {
        element.VerticalAlignment = VerticalAlignment.Center;
        return element;
    }

    public static T Top<T>(this T element) where T : FrameworkElement
    {
        element.VerticalAlignment = VerticalAlignment.Top;
        return element;
    }

    public static T Leading<T>(this T element) where T : FrameworkElement
    {
        element.HorizontalAlignment = HorizontalAlignment.Left;
        return element;
    }

    public static T Centered<T>(this T element) where T : FrameworkElement
    {
        element.HorizontalAlignment = HorizontalAlignment.Center;
        element.VerticalAlignment = VerticalAlignment.Center;
        return element;
    }

    public static T Sized<T>(this T element, double width = double.NaN, double height = double.NaN) where T : FrameworkElement
    {
        element.Width = width;
        element.Height = height;
        return element;
    }

    /// The name tests look for.
    public static T Id<T>(this T element, string id) where T : FrameworkElement
    {
        AutomationProperties.SetAutomationId(element, id);
        return element;
    }

    /// What a screen reader says.
    public static T Named<T>(this T element, string name) where T : FrameworkElement
    {
        AutomationProperties.SetName(element, name);
        return element;
    }

    public static T Tip<T>(this T element, string? tip) where T : FrameworkElement
    {
        ToolTipService.SetToolTip(element, tip);
        return element;
    }

    /// Only for show: screen readers skip it.
    public static T Silent<T>(this T element) where T : FrameworkElement
    {
        AutomationProperties.SetAccessibilityView(element, AccessibilityView.Raw);
        return element;
    }

    // MARK: Words

    /// "a", "a and b", "a, b, and c", like the Mac writes them.
    public static string Listed(this IEnumerable<string> parts) => parts.ToList() switch
    {
        [] => "",
        [var only] => only,
        [var first, var second] => $"{first} and {second}",
        [.. var start, var last] => $"{string.Join(", ", start)}, and {last}"
    };

    /// Runs with their own size, for text whose lines differ.
    public static Run Run(string text, double size, FontWeight weight) => new() { Text = text, FontSize = size, FontWeight = weight };
}
