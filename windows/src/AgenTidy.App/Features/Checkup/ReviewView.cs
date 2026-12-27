using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// The problems on the left, the selected one on the right.
public sealed partial class ReviewView : LiveView
{
    public ReviewView()
    {
        var picker = new CapsulePicker<CheckupTab>(Tabs, Tab, "checkup", Store.Review);
        Follow(() => (Tab, Counts: Key(Tabs, tab => tab)), key => picker.Show(Tabs, key.Tab));
        var bar = Ui.Layers(
            new PillButton("Overview", Store.CloseReview, symbol: "chevron.left") { IsCancel = true }.Leading().Id("checkup.back"),
            picker.Centered()
        ).Pad(Metrics.Medium, 0, Metrics.Medium, 0);
        bar.Height = 66;
        var list = new FindingList();
        var detail = Part(() => Store.SelectedFinding?.Id, _ => Store.SelectedFinding is { } finding ? new FindingDetail(finding).FadeIn(0.15) : null);
        Grid.SetColumn(detail, 1);
        var body = new Grid { ColumnDefinitions = { new() { Width = new GridLength(330) }, new() }, Children = { list, detail } };
        Grid.SetRow(body, 1);
        Content = new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { bar, body } };
    }

    private static CheckupTab Tab => Store.CheckupTab ?? new CheckupTab.All();

    private static List<CapsuleOption<CheckupTab>> Tabs =>
    [
        new(new CheckupTab.All(), "All", Store.OpenCount(new CheckupTab.All())),
        .. Store.Groups.Select(group => new CapsuleOption<CheckupTab>(new CheckupTab.Group(group), group.Title, Store.OpenCount(new CheckupTab.Group(group))))
    ];
}
