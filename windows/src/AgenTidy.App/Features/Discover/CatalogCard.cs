using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class CatalogCard : UserControl
{
    public CatalogCard(CatalogItem item)
    {
        IsTabStop = false;
        var note = item.Reason is { } reason ? Ui.Label("sparkles", reason, Palette.Link, Fonts.Detail)
            : item.SimilarTo is { } similar ? Ui.Label("equal.circle", $"Similar to {similar}, which you already have", Palette.Secondary, Fonts.Detail)
            : null;
        var open = Open(item, Ui.Column(12,
            new Row(13, new CatalogIcon(item), Ui.Column(2,
                Ui.Text(item.Name, Fonts.ItemTitle, weight: Ui.SemiBold).OneLine(),
                Ui.Text($"{item.Kind.Name} by {item.Publisher}", Fonts.Detail, Palette.Secondary).OneLine()).Fill()),
            Ui.Text(item.Summary).Spaced(21), note));
        var card = Ui.Card(Stack(open, Footer(item, PillButton.Look.Quiet)), 18, new Thickness(18));
        card.MinHeight = 204;
        Content = card;
    }

    /// Everything above the last line opens the details.
    public static Button Open(CatalogItem item, UIElement content)
    {
        var open = new Button { Style = (Style)Application.Current.Resources["BareButton"], HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top, Content = content };
        open.Click += (_, _) => App.Store.Sheet = new AppSheet.ForCatalogItem(item);
        return open.Id($"discover.open.{item.Id}").Named(item.Name);
    }

    public static Row Footer(CatalogItem item, PillButton.Look look) =>
        new(6, [.. item.Tools.Select(tool => new ToolBadge(tool, 22)), Row.Gap, new InstallButton(item, look)]) { Height = 36 };

    public static Grid Stack(FrameworkElement open, FrameworkElement footer)
    {
        Grid.SetRow(footer, 1);
        return new Grid { RowSpacing = 14, RowDefinitions = { new(), new() { Height = GridLength.Auto } }, Children = { open, footer } };
    }
}
