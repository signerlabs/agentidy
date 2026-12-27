using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Shown when the scan found agents but nothing set up in them.
/// A new user and an existing user on a new PC look the same here, so both ways on are offered.
public sealed partial class ScanSummaryPanel : LiveView
{
    public ScanSummaryPanel()
    {
        Content = Ui.Column(Metrics.Large,
            Part(() => Subtitle, subtitle => new IntroHeading("Nothing set up yet", subtitle)),
            Part(() => (Store.HasSetupInCloud, Store.IsSignedIn), key => Actions(key.HasSetupInCloud, key.IsSignedIn)),
            Ui.TextButton("Skip", Palette.OnGreen(0.72), Store.OpenResults).Id("summary.skip")
        );
    }

    private static StackPanel Actions(bool hasSetupInCloud, bool isSignedIn)
    {
        PillButton first, second;
        if (hasSetupInCloud)
        {
            first = new PillButton("Restore My Setup", () => Store.Sheet = new AppSheet.Restore(null), PillButton.Look.Light, isLarge: true) { IsDefault = true }.Id("summary.restore");
            second = new PillButton("Start Fresh", Store.OpenFirstSetup, PillButton.Look.Glass, isLarge: true).Id("summary.questions");
        }
        else
        {
            first = new PillButton("Set Up", Store.OpenFirstSetup, PillButton.Look.Light, isLarge: true) { IsDefault = true, MinWidth = 144 }.Id("summary.questions");
            second = new PillButton("Restore My Setup", () => Store.Sheet = new AppSheet.SignIn(), PillButton.Look.Glass, isLarge: true).Id("summary.signIn");
        }
        first.Loaded += (_, _) => { if (Store.Sheet is null) first.Focus(FocusState.Programmatic); };
        return Ui.Line(Metrics.Small, first, isSignedIn && !hasSetupInCloud ? null : second);
    }

    private static string Subtitle
    {
        get
        {
            if (Store.AccountEmail is not { } email) return "Your agents don’t know how you like to work. Answer a few questions, or restore a setup you saved before.";
            if (Store.Cloud?.Latest is { } backup) return $"Your setup from {backup.Device} is ready. Restore it, or start fresh on this PC.";
            return Store.Cloud is null or { Status: null, Problem: null }
                ? "Looking for a setup you saved before…"
                : $"There’s no saved setup for {email}. Answer a few questions to make one.";
        }
    }
}
