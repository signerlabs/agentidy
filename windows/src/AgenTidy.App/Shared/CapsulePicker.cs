using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace AgenTidy.App;

/// Tabs in one rounded track. `name` is the prefix for automation ids.
public sealed partial class CapsulePicker<T> : UserControl
{
    private readonly string name;
    private readonly Action<T> choose;
    private readonly StackPanel track = new() { Orientation = Orientation.Horizontal, Spacing = 2, XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Enabled };
    private IReadOnlyList<CapsuleOption<T>> options = [];
    private bool isShowing;
    private readonly List<(RadioButton Button, TextBlock Title, TextBlock Count, T Value)> tabs = [];

    public CapsulePicker(IReadOnlyList<CapsuleOption<T>> options, T selection, string name, Action<T> choose)
    {
        this.name = name;
        this.choose = choose;
        IsTabStop = false;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        Content = new Border { Child = track, Padding = new Thickness(3), CornerRadius = new CornerRadius(18), Background = Palette.Fill, BorderBrush = Palette.Edge, BorderThickness = new Thickness(1) };
        Show(options, selection);
    }

    /// Changes titles, counts and the selection in place.
    public void Show(IReadOnlyList<CapsuleOption<T>> options, T selection)
    {
        this.options = options;
        // Checking a tab here isn't the user's choice.
        isShowing = true;
        if (!options.Select(option => option.Value).SequenceEqual(tabs.Select(tab => tab.Value)))
        {
            track.Children.Clear();
            tabs.Clear();
            foreach (var option in options) Add(option);
        }
        foreach (var (option, tab) in options.Zip(tabs))
        {
            var isSelected = EqualityComparer<T>.Default.Equals(option.Value, selection);
            tab.Title.Text = option.Title;
            tab.Title.FontWeight = isSelected ? Ui.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
            tab.Count.Text = option.Count?.ToString() ?? "";
            tab.Count.Visibility = option.Count is null ? Visibility.Collapsed : Visibility.Visible;
            tab.Button.Background = isSelected ? Palette.Raised : Palette.Clear;
            tab.Button.BorderBrush = isSelected ? Palette.Edge : Palette.Clear;
            tab.Button.IsChecked = isSelected;
            tab.Button.Named(option.Count is { } count ? $"{option.Title}, {count}" : option.Title);
        }
        isShowing = false;
    }

    private void Add(CapsuleOption<T> option)
    {
        TextBlock title = Ui.Text("", 14).Middle(), count = Ui.Text("", 14, Palette.Secondary).Middle();
        var button = new RadioButton
        {
            Style = (Style)Application.Current.Resources["BareChoice"], GroupName = name, Height = 30,
            BorderThickness = new Thickness(1), Padding = new Thickness(12, 0, 12, 0), Content = Ui.Line(6, title, count)
        }.Id($"{name}.tab.{tabs.Count}");
        button.RoundEnds(radius => button.CornerRadius = radius);
        // Checked, not Click, so that the arrow keys count too.
        button.Checked += (_, _) =>
        {
            if (isShowing) return;
            Show(options, option.Value);
            choose(option.Value);
        };
        tabs.Add((button, title, count, option.Value));
        track.Children.Add(button);
    }
}
