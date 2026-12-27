using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace AgenTidy.App;

/// Shared layout for sheets: title, scrolling content and a row of buttons.
/// The main button comes first and Cancel after it, as in Windows' own dialogs.
public sealed partial class SheetFrame : UserControl
{
    private readonly TextBlock title = Ui.Heading("", 25);
    private readonly TextBlock subtitle = Ui.Text("", brush: Palette.Secondary).Spaced(21);

    public SheetFrame(string title, string? subtitle, UIElement? content, FrameworkElement? leading, FrameworkElement?[] actions, double width = 580)
    {
        IsTabStop = false;
        Width = width;
        Show(title, subtitle);
        var header = Ui.Column(Metrics.Small, this.title, this.subtitle).Pad(28, 26, 28, content is null ? Metrics.Large : Metrics.Medium + 2);
        var scroll = Ui.Scroll(new Border { Child = content, Padding = new Thickness(28, 0, 28, Metrics.Large) });
        scroll.MaxHeight = 480;
        if (content is null) scroll.Visibility = Visibility.Collapsed;
        var footer = new Row(Metrics.Small, [leading, Row.Gap, .. actions]).Pad(28, Metrics.Tiny, 28, Metrics.Large);

        var layout = new Grid
        {
            RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = new GridLength(1, GridUnitType.Star) }, new() { Height = GridLength.Auto } },
            Children = { header, scroll, footer }
        };
        Grid.SetRow(scroll, 1);
        Grid.SetRow(footer, 2);
        Content = layout;
        Loaded += (_, _) => TakeFocus();
    }

    /// Typed into first. Without one, the main button has the focus.
    public Control? FirstField { get; init; }

    public void Show(string title, string? subtitle)
    {
        this.title.Text = title;
        this.subtitle.Text = subtitle ?? "";
        this.subtitle.Visibility = subtitle is null ? Visibility.Collapsed : Visibility.Visible;
        this.Named(title);
    }

    private void TakeFocus()
    {
        var buttons = PillButton.Inside(this).ToList();
        var target = FirstField ?? buttons.FirstOrDefault(button => button is { IsDefault: true, IsEnabled: true })
            ?? buttons.FirstOrDefault(button => button.IsCancel) ?? FocusManager.FindFirstFocusableElement(this) as Control;
        target?.Focus(FocusState.Programmatic);
    }
}
