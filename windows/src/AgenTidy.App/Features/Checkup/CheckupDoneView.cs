using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Fills the overview once nothing is left to fix.
public sealed partial class CheckupDoneView : LiveView
{
    public CheckupDoneView()
    {
        var art = Part(() => Store.NeedsFirstRules, needsRules => new Picture(needsRules ? "Art/kind-rules" : "Art/check", blur: 48, drop: 22, opacity: 0.35) { MaxHeight = 230 });
        var result = Live(Ui.Text("", 18, Palette.OnGreen(0.86)), () => Result).Centered();
        Follow(() => Store.ClosedFindings.Count > 0, hasAny => result.Visibility = hasAny ? Visibility.Visible : Visibility.Collapsed);
        var actions = Part(() => (Store.NeedsFirstRules, HasClosed: Store.ClosedFindings.Count > 0), state => Ui.Line(Metrics.Small,
            state.NeedsFirstRules ? new PillButton("Set Up", Store.OpenFirstSetup, PillButton.Look.Light, isLarge: true).Id("checkup.toFirstSetup")
                : MainSection.ShowsDiscover ? new PillButton("See Picks", () => Store.Section = MainSection.Discover, PillButton.Look.Light, isLarge: true).Id("checkup.toDiscover") : null,
            state.HasClosed ? new PillButton("Review", () => Store.Review(new CheckupTab.All()), PillButton.Look.Glass, isLarge: true).Id("checkup.lookBack") : null
        ).Centered());
        Grid.SetRow(result, 1);
        Grid.SetRow(actions, 2);
        // The picture gives way when the window is low.
        Content = new Grid
        {
            RowSpacing = Metrics.Large,
            RowDefinitions = { new() { Height = new GridLength(1, GridUnitType.Star), MaxHeight = 230 }, new() { Height = GridLength.Auto }, new() { Height = GridLength.Auto } },
            Children = { art, result, actions },
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private static string Result
    {
        get
        {
            var skipped = Store.SkippedCount;
            var isFixed = $"{Store.ClosedFindings.Count - skipped} fixed";
            return skipped == 0 ? isFixed : $"{isFixed}, {skipped} skipped";
        }
    }
}
