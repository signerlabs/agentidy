using AgenTidy.Core;
using Microsoft.UI.Xaml;

namespace AgenTidy.App;

/// After Auto-Fix: what the agents read now, counted again from the files as they are.
public sealed partial class FixedStep : LiveView
{
    private readonly IReadOnlyList<ContextEffect> effects;
    /// What the agents read before the fixes.
    private readonly IReadOnlyList<ContextLoad> before;
    /// The lines the user saw before agreeing.
    private readonly IReadOnlyList<LoadChange> planned;

    /// `count` is how many fixes were made, and `effects` what they did to what the agents read, fix by fix.
    /// `problem` is why some of them could not be made.
    public FixedStep(int count, IReadOnlyList<ContextEffect> effects, ChangeProblem? problem, IReadOnlyList<ContextLoad> before, IReadOnlyList<LoadChange> planned)
    {
        this.effects = effects;
        this.before = before;
        this.planned = planned;
        // What the agents can read or use now and couldn't before.
        List<string> gains = [.. effects.Select(effect => effect.Gain).OfType<string>().Distinct()];
        Content = new SheetFrame(
            count == 1 ? "Fixed" : $"Fixed {count}",
            "AgenTidy looked again, now that the files have changed. New conversations pick this up.",
            Ui.Column(Metrics.Medium,
                gains.Count == 0 ? null : Ui.Column(9, [.. gains.Select(gain => Ui.Ticked(gain))]),
                problem is null ? null : new Problem($"{problem.Title}. {problem.Message}", "fixAll.problem"),
                Part(() => LoadChart.Key(Lines), _ => Outcome(Lines))),
            Ui.Label("arrow.uturn.backward", "Undo anytime in History", Palette.Secondary),
            [new PillButton("Done", () => Store.Sheet = null, PillButton.Look.Primary) { IsDefault = true }.Id("fixAll.done")]);
    }

    private IReadOnlyList<LoadChange> Lines => LoadChange.Lines(Store.Shown(before), Store.Shown(Store.Loads()));

    private UIElement? Outcome(IReadOnlyList<LoadChange> lines) => lines.Count == 0
        ? ContextEffect.Joining(effects)?.SameSize is { } sameSize ? Ui.Text(sameSize) : null
        : Ui.Card(Ui.Column(12,
            new LoadChart("What your agents read", lines, "Now"),
            Ui.Text((lines.SequenceEqual(planned) ? "Same as planned. " : "Not quite as planned: these are the numbers after the change. ") + LoadChart.Basis(lines), Fonts.Detail, Palette.Secondary)
        ), padding: new Thickness(Metrics.Medium));
}
