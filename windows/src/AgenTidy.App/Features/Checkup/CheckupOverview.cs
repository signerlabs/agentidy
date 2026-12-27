using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class CheckupOverview : LiveView
{
    private enum Tiles { Clear, Done, Few, All }

    public CheckupOverview()
    {
        RequestedTheme = ElementTheme.Dark;
        var news = Part(() => (Item: Store.News.Count > 0 ? Store.News[0] : null, Store.News.Count), key => key.Item is null ? null : new NewsBar(key.Item, key.Count - 1).Pad(bottom: 14));
        var tiles = Part(() => (Layout, Groups: Layout == Tiles.Few ? Key(Store.Groups, group => group) : "", CanAskAI: Store.CanAskAI && Store.HasSetup), key => Make(key.Layout, key.CanAskAI));
        var tools = Part(() => Key(Store.FoundTools, tool => tool), _ =>
        {
            var row = Ui.Even(14, Store.FoundTools.Select(tool => new ToolStatusTile(tool)));
            // Decided once for the row, so the tiles never differ from each other.
            row.SizeChanged += (_, args) => { foreach (var tile in row.Children.Cast<ToolStatusTile>()) tile.ShowPlaceNames(args.NewSize.Width > 800); };
            return Store.FoundTools.Count == 0 ? null : row.Rise(22, delay: 0.25);
        });
        tools.Height = 96;

        var layout = new Grid { Padding = new Thickness(Metrics.Medium, 2, 28, 20) };
        foreach (var (view, isTall) in new (FrameworkElement, bool)[] { (Header().Pad(bottom: 20), false), (news, false), (tiles.Pad(bottom: 14), true), (tools, false) })
        {
            Grid.SetRow(view, layout.RowDefinitions.Count);
            layout.RowDefinitions.Add(new RowDefinition { Height = isTall ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            layout.Children.Add(view);
        }
        Content = layout;
    }

    private static bool IsDone => Store.OpenFindings.Count == 0;

    private static Tiles Layout =>
        // The scan found nothing, and AI hasn't looked yet.
        Store.HasSetup && !Store.NeedsFirstRules && Store.VisibleFindings.Count == 0 && !Store.HasRunAICheck && Store.CanAskAI ? Tiles.Clear
            : IsDone ? Tiles.Done
            : Store.Groups.Count < 3 ? Tiles.Few
            : Tiles.All;

    private static FrameworkElement Make(Tiles layout, bool canAskAI) => layout switch
    {
        Tiles.Clear => new AICheckTile(isWide: true).Rise(22, delay: 0.05),
        Tiles.Done => Rows(new CheckupDoneView().FadeIn(), canAskAI ? new AICheckTile(isWide: true) { Height = 150 } : null, isSecondFixed: true),
        Tiles.Few => Rows(
            Ui.Even(14, Store.Groups.Select(group => new FindingTile(group).Rise(22, delay: 0.05))),
            Store.CanAskAI ? new AICheckTile(isWide: true).Rise(22, delay: 0.1) : null),
        _ => Rows(
            Ui.Split(0.54, new FindingTile(FindingGroup.Broken).Rise(22, delay: 0.05), new FindingTile(FindingGroup.Conflict).Rise(22, delay: 0.1)),
            Ui.Split(0.46, new FindingTile(FindingGroup.Tidy).Rise(22, delay: 0.15), new AICheckTile(isWide: false).Rise(22, delay: 0.2)))
    };

    private static Grid Rows(FrameworkElement first, FrameworkElement? second, bool isSecondFixed = false)
    {
        var rows = new Grid { RowSpacing = 14, RowDefinitions = { new RowDefinition() }, Children = { first } };
        if (second is null) return rows;
        rows.RowDefinitions.Add(new RowDefinition { Height = isSecondFixed ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(second, 1);
        rows.Children.Add(second);
        return rows;
    }

    private Row Header()
    {
        var scan = new PillButton("Scan Again", () => _ = Store.Scan(), PillButton.Look.Glass, symbol: "arrow.clockwise") { HorizontalAlignment = HorizontalAlignment.Right }
            .Id("main.scanAgain").Tip("Ctrl+R");
        var fix = Part(() => Store.OpenProblems.Count, count => count == 0 ? null
            : new PillButton(count == 1 ? "Auto-Fix…" : $"Auto-Fix {count}…", () => Store.Sheet = new AppSheet.FixAll(), PillButton.Look.Light, isLarge: true) { HorizontalAlignment = HorizontalAlignment.Right }.Id("checkup.fixAll"));
        return new Row(Metrics.Medium,
            Ui.Column(6, Live(Ui.Heading("", 42, Palette.OnGreen()), () => Title), Live(Ui.Text("", Fonts.Reading, Palette.OnGreen(0.82)), () => Subtitle)).Pad(top: 16).Fill().Top(),
            Ui.Column(Metrics.Medium, scan, fix).Top());
    }

    private static string Title
    {
        get
        {
            if (!Store.HasSetup) return "Nothing set up yet";
            if (IsDone && Store.NeedsFirstRules) return "No rules yet";
            return Store.OpenProblems.Count switch
            {
                0 => Store.HasRunAICheck || !Store.CanAskAI ? "All good" : "Nothing broken",
                1 => "1 thing to fix",
                var count => $"{count} things to fix"
            };
        }
    }

    private static string Subtitle
    {
        get
        {
            if (IsDone && Store.NeedsFirstRules) return "Tell your agents how you like to work. A few questions are enough.";
            if (Store.OpenProblems.Count == 0 && !IsDone) return "Everything works. There’s a suggestion below, if you want it.";
            if (IsDone && !Store.HasRunAICheck && Store.CanAskAI) return "Everything your agents need is in place. AI can check if your rules still make sense.";
            if (IsDone) return "Your agents are in good shape. Scan again after you change something.";
            return $"AgenTidy can fix {(Store.OpenProblems.Count == 1 ? "it" : "them")} for you. You see every change first.";
        }
    }
}
