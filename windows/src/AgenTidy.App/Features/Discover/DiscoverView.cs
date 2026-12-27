using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class DiscoverView : LiveView
{
    private CatalogCategory? category;
    private string search = "";

    public DiscoverView()
    {
        var box = new AutoSuggestBox { PlaceholderText = "Search", QueryIcon = new SymbolIcon(Symbol.Find), Width = 230, CornerRadius = new CornerRadius(16) }.Id("discover.search").Named("Search");
        box.TextChanged += (_, _) =>
        {
            search = box.Text.Trim();
            Refresh();
        };
        List<CapsuleOption<CatalogCategory?>> categories = [new(null, "Everything"), .. Enum.GetValues<CatalogCategory>().Select(value => new CapsuleOption<CatalogCategory?>(value, value.ToString()))];
        var picker = new CapsulePicker<CatalogCategory?>(categories, category, "discover", choice =>
        {
            category = choice;
            Refresh();
        });
        var scroll = Ui.Scroll(Ui.Column(34,
            Part(() => IsBrowsing && Store.Picks.Count > 0, shows => !shows ? null : Ui.Column(14,
                Heading("Picked for you", $"{(Store.Findings.Count == 0 ? "Based on your answers." : "Based on your checkup.")} Never more than three at a time."),
                Ui.Even(Metrics.Medium, Store.Picks.Select(item => new PickCard(item))))),
            Part(() => IsBrowsing, shows => !shows ? null : Ui.Column(14, Heading("New this week"), Cards(Store.Catalog.Where(item => item.IsNew && !Store.Picks.Contains(item))))),
            Ui.Column(14,
                Part(() => IsBrowsing, shows => shows ? Heading("Browse the rest") : null),
                picker,
                Part(() => Key(Results, item => item.Id), _ => Results.Any() ? Cards(Results) : Ui.Text("Nothing found. Try another word.", Fonts.Reading, Palette.Secondary).Centered().Pad(top: 40)))
        ).Pad(Metrics.Page, Metrics.Small, Metrics.Page, Metrics.Page));
        Grid.SetRow(scroll, 1);
        Content = new Grid
        {
            RowDefinitions = { new() { Height = GridLength.Auto }, new() },
            Children = { new PageHeader("Discover", "Skills, MCP servers and plugins for your agents", box), scroll }
        };
    }

    /// True until the user searches or picks a category.
    private bool IsBrowsing => search.Length == 0 && category is null;

    private IEnumerable<CatalogItem> Results => IsBrowsing
        ? Store.Catalog.Where(item => !Store.Picks.Contains(item) && !item.IsNew)
        : Store.Catalog.Where(item => (category is null || item.Category == category)
            && (item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || item.Summary.Contains(search, StringComparison.CurrentCultureIgnoreCase)));

    private static StackPanel Heading(string title, string? detail = null) =>
        Ui.Column(3, Ui.Heading(title, Fonts.SectionTitle, weight: Ui.SemiBold), detail is null ? null : Ui.Text(detail, brush: Palette.Secondary));

    /// As many columns as there is room for.
    private static Grid Cards(IEnumerable<CatalogItem> items)
    {
        List<CatalogCard> cards = [.. items.Select(item => new CatalogCard(item))];
        var grid = new Grid { ColumnSpacing = Metrics.Medium, RowSpacing = Metrics.Medium };
        foreach (var card in cards) grid.Children.Add(card);
        grid.SizeChanged += (_, args) =>
        {
            var columns = Math.Max(1, (int)((args.NewSize.Width + Metrics.Medium) / (280 + Metrics.Medium)));
            if (columns == grid.ColumnDefinitions.Count) return;
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (var column = 0; column < columns; column++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var row = 0; row * columns < cards.Count; row++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            foreach (var (index, card) in cards.Index())
            {
                Grid.SetColumn(card, index % columns);
                Grid.SetRow(card, index / columns);
            }
        };
        return grid;
    }
}
