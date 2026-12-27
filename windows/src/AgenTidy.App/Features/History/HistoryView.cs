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
        var scroll = Ui.Scroll(rows);
        Grid.SetRow(scroll, 1);
        return new Grid
        {
            RowDefinitions = { new() { Height = GridLength.Auto }, new() },
            Children = { new PageHeader("History", "Every change AgenTidy has made. You can undo each one."), scroll }
        };
    });

    /// Makes only the rows that are on screen: there may be hundreds.
    private sealed partial class Factory : IElementFactory
    {
        public UIElement GetElement(ElementFactoryGetArgs args) => new HistoryRow((HistoryEntry)args.Data, ReferenceEquals(args.Data, Store.History[^1]));
        public void RecycleElement(ElementFactoryRecycleArgs args) { }
    }
}
