using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace AgenTidy.App;

/// One group of problems on the overview.
public sealed partial class FindingTile : LiveView
{
    private readonly FindingGroup group;
    private readonly TileBackground background = new();
    private readonly Border arrow;
    private readonly ContentControl art;

    public FindingTile(FindingGroup group)
    {
        this.group = group;
        arrow = new Border { Width = 34, Height = 34, BorderBrush = Palette.Edge, BorderThickness = new Thickness(1), Child = Icons.Icon("chevron.right", 13, Palette.OnGreen()).Centered() };
        arrow.RoundEnds(radius => arrow.CornerRadius = radius);
        art = Part(() => Open.Count == 0 ? "Art/check" : group.Art, name => new Picture(name));
        art.HorizontalAlignment = HorizontalAlignment.Right;
        art.VerticalAlignment = VerticalAlignment.Top;
        art.Margin = new Thickness(0, 14, 12, 0);

        var number = Part(() => (Problems: Problems.Count, Open: Open.Count), count => count switch
        {
            { Open: 0 } => Large("All done", 30),
            // Nothing is wrong, so no large number.
            { Problems: 0 } => Large(count.Open == 1 ? "1 suggestion" : $"{count.Open} suggestions", 30),
            _ => Large(count.Problems.ToString(), NumberSize)
        });
        var first = Live(Ui.Text("", brush: Palette.OnGreen(0.86)), () => First?.Title ?? "");
        first.MaxLines = 2;
        first.TextTrimming = TextTrimming.CharacterEllipsis;
        first.VerticalAlignment = VerticalAlignment.Bottom;
        arrow.VerticalAlignment = VerticalAlignment.Bottom;
        var bottom = Ui.Column(4, number, new Row(Metrics.Medium, first.Fill(), arrow) { MinHeight = 40 });
        bottom.VerticalAlignment = VerticalAlignment.Bottom;

        var button = new Button
        {
            Style = (Style)Application.Current.Resources["BareButton"], CornerRadius = new CornerRadius(Metrics.TileCorner),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            Content = Ui.Layers(background, art, Ui.Layers(Ui.Text(group.Title, 18, Palette.OnGreen(), Ui.SemiBold).Top(), bottom).Pad(20, 18, 20, 20))
        }.Id($"checkup.tile.{group.RawValue}");
        button.Click += (_, _) => Store.Review(new CheckupTab.Group(group));
        button.PointerEntered += (_, _) => Hover(true);
        button.PointerExited += (_, _) => Hover(false);
        Follow(() => Findings.Count > 0, hasAny => button.IsEnabled = hasAny);
        Follow(() => $"{group.Title}, {(Problems.Count > 0 ? $"{Problems.Count} to fix, {First?.Title}" : Open.Count > 0 ? $"{Open.Count} suggested, {First?.Title}" : "all done")}", name => button.Named(name));
        Follow(() => Open.Count == 0, _ => Hover(false));
        // Shrinks with the tile so it never covers the title.
        SizeChanged += (_, args) =>
        {
            art.Width = art.Height = Math.Min(168, Math.Min(args.NewSize.Width * 0.4, args.NewSize.Height - 28));
            if (number.Content is TextBlock { FontSize: > 30 } text) Resize(text, NumberSize);
        };
        Content = button;
    }

    private IReadOnlyList<Finding> Findings => Store.FindingsIn(new CheckupTab.Group(group));
    private List<Finding> Open => [.. Findings.Where(finding => Store.StateOf(finding).IsOpen)];
    private List<Finding> Problems => [.. Open.Where(finding => !finding.IsHint)];
    private Finding? First => Problems.FirstOrDefault() ?? Open.FirstOrDefault();

    /// A full-size number runs into the title in a low window, such as on a small laptop at 150%.
    private double NumberSize => ActualHeight is > 0 and < 178 ? 40 : 60;

    private static TextBlock Large(string text, double size)
    {
        var number = Ui.Text(text, size, Palette.OnGreen(), Ui.Bold);
        // Sits close to the line under it.
        number.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        Resize(number, size);
        return number;
    }

    private static void Resize(TextBlock number, double size)
    {
        number.FontSize = size;
        number.LineHeight = size * 1.1;
    }

    private void Hover(bool isHovered)
    {
        background.Show(Open.Count == 0 ? Palette.MintColor : group switch { FindingGroup.Broken => Palette.Coral, FindingGroup.Conflict => Palette.Amber, _ => Palette.Aqua }, isHovered);
        arrow.Background = Palette.Glass(isHovered ? 0.28 : 0.15);
        if (!Motion.IsOn) return;
        var size = isHovered ? 1.07 : 1;
        Motion.Glide(Motion.Transform(art), 0.4, new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut }, ("ScaleX", size), ("ScaleY", size), ("Rotation", isHovered ? -4 : 0));
    }
}
