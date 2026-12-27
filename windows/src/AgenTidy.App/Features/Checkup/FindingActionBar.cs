using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// Floats over the bottom of the detail page.
public sealed partial class FindingActionBar : LiveView
{
    private readonly Finding finding;
    private readonly Func<FixOption?> option;

    public FindingActionBar(Finding finding, Func<FixOption?> option)
    {
        this.finding = finding;
        this.option = option;
        var bar = Ui.Card(Part(() => (State: Store.StateOf(finding), IsLast: Store.OpenFindings.Count == 0), key => Actions(key.State, key.IsLast)), 28, new Thickness(20, 0, 9, 0), Palette.Raised);
        bar.Height = 56;
        bar.BorderBrush = Palette.Line;
        bar.MaxWidth = Metrics.ReadingWidth + 16;
        bar.Shadow = new ThemeShadow();
        bar.Translation = new System.Numerics.Vector3(0, 0, 24);
        Content = bar.Pad(24, 10, 24, 18);
    }

    private Row Actions(FindingState state, bool isLast)
    {
        switch (state)
        {
            case FindingState.Fixed:
                return new Row(Metrics.Small, Ui.Line(9, Icons.Disc("checkmark", 18, Palette.Tint, Palette.OnTint), Ui.Text("Fixed", brush: Palette.Link, weight: Ui.SemiBold).Middle()), Row.Gap, Next(isLast), Reopen("Undo"));
            case FindingState.Skipped:
                return new Row(Metrics.Small, Ui.Line(9, Icons.Disc("minus", 18, Palette.Fill, Palette.Secondary), Ui.Text("Skipped", brush: Palette.Secondary).Middle()), Row.Gap, Next(isLast), Reopen("Reopen"));
            default:
                var fix = new PillButton("Fix", () => { if (option() is { } chosen) Store.Apply(chosen, finding); }, PillButton.Look.Primary) { IsDefault = true }.Id("finding.fix");
                Follow(() => option() is not null, isReady => fix.IsEnabled = isReady);
                return new Row(Metrics.Small, Ui.Label("arrow.uturn.backward", "Undo anytime", Palette.Secondary), Row.Gap, fix, new PillButton("Skip", () => Store.Skip(finding)).Id("finding.skip"));
        }
    }

    private static PillButton Next(bool isLast) =>
        new PillButton(isLast ? "Done" : "Next", Store.SelectNextOpenFinding, PillButton.Look.Primary) { IsDefault = true }.Id("finding.next");

    private PillButton Reopen(string title) => new PillButton(title, () => Store.Reopen(finding)).Id("finding.undo");

    /// After the user chose or typed something.
    public void Update() => Refresh();
}
