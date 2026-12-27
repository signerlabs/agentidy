using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace AgenTidy.App;

public sealed partial class FindingList : LiveView
{
    private readonly ListView list = new() { SelectionMode = ListViewSelectionMode.Single, Padding = new Thickness(12, 0, 12, Metrics.Medium), ItemContainerTransitions = [] };

    public FindingList()
    {
        list.Named("Problems");
        foreach (var (key, brush) in new[]
        {
            ("ListViewItemBackgroundSelected", Palette.TintFill), ("ListViewItemBackgroundSelectedPointerOver", Palette.TintFill), ("ListViewItemBackgroundSelectedPressed", Palette.TintFill),
            ("ListViewItemBackgroundPointerOver", Palette.Hover), ("ListViewItemBackgroundPressed", Palette.Hover)
        }) list.Resources[key] = brush;
        // The fill is enough, except in a contrast theme, which has none.
        list.Resources["ListViewItemSelectionIndicatorVisualEnabled"] = Palette.IsContrast;
        list.Resources["ListViewItemSelectionIndicatorBrush"] = Palette.Tint;
        list.Resources["ListViewItemCornerRadius"] = new CornerRadius(10);
        // Finished rows stay where they are, so the list never jumps.
        Follow(() => Key(Findings, finding => finding.Id), _ =>
        {
            list.Items.Clear();
            foreach (var finding in Findings) list.Items.Add(Item(finding));
            Select();
        });
        Follow(() => Store.SelectedFindingID, _ => Select());
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is ListViewItem { Tag: string id }) Store.SelectedFindingID = id; };
        // The list would keep Enter for itself. Here it goes to the button that fixes the problem.
        list.PreviewKeyDown += (_, args) => args.Handled = args.Key == VirtualKey.Enter && App.Window.Root.Press(args.Key);
        Loaded += (_, _) => (list.SelectedItem as Control)?.Focus(FocusState.Programmatic);
        Content = list;
    }

    private static IReadOnlyList<Finding> Findings => Store.CheckupTab is { } tab ? Store.FindingsIn(tab) : [];

    private static ListViewItem Item(Finding finding) => new ListViewItem
    {
        Content = new FindingRow(finding), Tag = finding.Id, Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 4), MinHeight = 0,
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    }.Id($"checkup.row.{finding.Id}").Named(finding.Title);

    private void Select()
    {
        var item = list.Items.Cast<ListViewItem>().FirstOrDefault(item => (string)item.Tag == Store.SelectedFindingID);
        if (item is null || ReferenceEquals(item, list.SelectedItem)) return;
        list.SelectedItem = item;
        list.ScrollIntoView(item);
    }
}
