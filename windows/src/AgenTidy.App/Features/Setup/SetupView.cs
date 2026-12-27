using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class SetupView : LiveView
{
    private const double ToolColumn = 92;
    private AssetKind? kind;

    public SetupView() => Content = Part(() => Store.SetupItems.Count == 0, isEmpty => isEmpty
        ? new EmptyPage("Art/kind-rules", "Nothing set up yet", "Answer a few questions so your agents know how you work.",
            new PillButton("Set Up", Store.OpenFirstSetup, PillButton.Look.Primary, isLarge: true).Id("setup.getStarted"))
        : Page());

    private Grid Page()
    {
        var picker = new CapsulePicker<AssetKind?>(Kinds, kind, "setup", choice =>
        {
            kind = choice;
            Refresh();
        });
        Follow(() => Store.SetupItems.Count, _ => picker.Show(Kinds, kind));
        var rows = Part(() => (kind, Key(Items, item => item.Id)), _ => Ui.Column(0, [.. Items.SelectMany<SetupItem, UIElement>(item =>
            [Row(item), new Border { Height = 1, Background = Palette.Line }.Pad(left: 60)])]));
        var page = new Grid();
        foreach (var (view, height) in new (FrameworkElement, GridLength)[]
        {
            (new PageHeader("My Setup", "Everything your agents use. Switch an item on to share it with another agent."), GridLength.Auto),
            (picker.Pad(Metrics.Page, 0, Metrics.Page, Metrics.Small), GridLength.Auto),
            (Header().Pad(Metrics.Page, 0, Metrics.Page), GridLength.Auto),
            (Ui.Scroll(rows.Pad(Metrics.Page, 0, Metrics.Page, Metrics.Page)), new GridLength(1, GridUnitType.Star))
        })
        {
            Grid.SetRow(view, page.RowDefinitions.Count);
            page.RowDefinitions.Add(new RowDefinition { Height = height });
            page.Children.Add(view);
        }
        return page;
    }

    private IEnumerable<SetupItem> Items => Store.SetupItems.Where(item => kind is null || item.Kind == kind);

    private static Row Header() => new Row(0, [AgenTidy.App.Row.Gap, .. AITool.AllCases.Select(tool =>
    {
        var name = Ui.Text(tool.Name, Fonts.Detail, Palette.Secondary).OneLine();
        name.HorizontalAlignment = HorizontalAlignment.Center;
        var column = Ui.Column(5, new ToolBadge(tool, 30).Centered().Silent(), name);
        column.Width = ToolColumn;
        return column.Pad(top: 10, bottom: 10);
    })]);

    private Row Row(SetupItem item)
    {
        var icon = new KindIcon(item.Kind, 44).Pad(right: Metrics.Medium);
        var name = Ui.Column(2, Ui.Text(item.Name, Fonts.ItemTitle, weight: Ui.SemiBold).OneLine(), Ui.Text(item.Location, Fonts.Detail, Palette.Secondary).OneLine()).Pad(right: Metrics.Medium).Fill();
        return new Row(0, [icon, name, .. AITool.AllCases.Select(tool => Ui.Layers(Toggle(item, tool).Centered()).Sized(ToolColumn))]) { Height = 68 };
    }

    private FrameworkElement Toggle(SetupItem item, AITool tool)
    {
        if (!item.Supported.Contains(tool)) return None($"{tool.Name} can’t use this");
        if (!Store.FoundTools.Contains(tool)) return None($"{tool.Name} isn’t on this PC");
        var toggle = Fields.Switch($"{item.Name} in {tool.Name}", isOn => Store.SetOn(item.Id, tool, isOn)).Id($"setup.{item.Id}.{tool.RawValue}");
        Follow(() => Store.IsOn(item.Id, tool), isOn => toggle.IsOn = isOn);
        return toggle;
    }

    private static FrameworkElement None(string reason) => Ui.Text("—", brush: Palette.Faint).Tip(reason).Named(reason);

    private static List<CapsuleOption<AssetKind?>> Kinds =>
    [
        new(null, "All", Store.SetupItems.Count),
        .. AssetKind.AllCases.Select(kind => new CapsuleOption<AssetKind?>(kind, kind.PluralName, Store.SetupItems.Count(item => item.Kind == kind)))
    ];
}
