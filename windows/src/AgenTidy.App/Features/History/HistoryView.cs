using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class HistoryView : LiveView
{
    public HistoryView() => Content = Part(() => Store.History.Count == 0, isEmpty =>
    {
        if (isEmpty) return new EmptyPage("Art/plates", "No changes yet", "AgenTidy’s changes show up here. You can undo each one.");
        var rows = new ItemsRepeater { Layout = new StackLayout(), Margin = new Thickness(Metrics.Page, Metrics.Small, Metrics.Page, Metrics.Page), ItemTemplate = new Factory() };
        // Read by the rows: the last one has no line under it.
        Follow(() => Store.History, history => rows.ItemsSource = history);
        // What the agents read before the first fix, and with every fix that hasn't been undone.
        var summary = Part(() => LoadChart.Key(Lines), _ => Lines is { Count: > 0 } lines ? Summary(lines) : null);
        var scroll = Ui.Scroll(Ui.Column(0, summary, rows));
        Grid.SetRow(scroll, 1);
        return new Grid
        {
            RowDefinitions = { new() { Height = GridLength.Auto }, new() },
            Children = { new PageHeader("History", "Every change AgenTidy has made. You can undo each one."), scroll }
        };
    });

    private static IReadOnlyList<LoadChange> Lines => LoadChange.Lines(Store.Shown(Store.Baseline), Store.Shown(Store.Loads()));

    /// As wide as the text of a page, at the start of the line.
    private static Grid Summary(IReadOnlyList<LoadChange> lines) => new()
    {
        ColumnDefinitions = { new() { MaxWidth = Metrics.ReadingWidth + 2 * Metrics.Page } },
        Children =
        {
            Ui.Card(Ui.Column(12,
                new LoadChart("What your agents read", lines, "Now"),
                Ui.Text(LoadChart.Basis(lines) + " Before is how AgenTidy found it.", Fonts.Detail, Palette.Secondary)
            ), padding: new Thickness(Metrics.Medium)).Pad(Metrics.Page, Metrics.Small, Metrics.Page, Metrics.Medium)
        }
    };

    /// Makes only the rows that are on screen: there may be hundreds.
    private sealed partial class Factory : IElementFactory
    {
        public UIElement GetElement(ElementFactoryGetArgs args) => new HistoryRow((HistoryEntry)args.Data, ReferenceEquals(args.Data, Store.History[^1]));
        public void RecycleElement(ElementFactoryRecycleArgs args) { }
    }
}
