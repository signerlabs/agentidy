using System.Globalization;
using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media.Animation;

namespace AgenTidy.App;

/// Offers the deeper check, shows it running, then says what it found.
public sealed partial class AICheckTile : LiveView
{
    private readonly Storyboard sway = new() { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };

    /// A wide one fills the whole row, with a larger picture.
    public AICheckTile(bool isWide)
    {
        var background = new TileBackground();
        background.Show(Palette.Violet, false);
        var art = new Picture("Art/magnifier") { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center }.Pad(right: isWide ? 24 : 14);
        // The picture is taller than wide. `side` is its height.
        SizeChanged += (_, args) =>
        {
            var side = Math.Min(args.NewSize.Height - (isWide ? 8 : 28), args.NewSize.Width * 0.43);
            (art.Width, art.Height) = (Math.Max(0, side * 0.8), Math.Max(0, side));
        };
        var transform = Motion.Transform(art);
        sway.Animate(transform, "Rotation", -7, 7, 0.9, 0, new SineEase { EasingMode = EasingMode.EaseInOut });
        sway.Animate(transform, "TranslateX", 20, -20, 0.9, 0, new SineEase { EasingMode = EasingMode.EaseInOut });
        Follow(() => Store.IsRunningAICheck, isRunning => { if (isRunning && Motion.IsOn) sway.Begin(); else sway.Stop(); });

        var detail = Live(Ui.Text("", brush: Palette.OnGreen(0.86)).Spaced(21), () => Detail).Leading();
        detail.MaxWidth = isWide ? 420 : 210;
        AutomationProperties.SetLiveSetting(detail, AutomationLiveSetting.Polite);
        var action = Part(() => (Store.IsRunningAICheck, Store.HasRunAICheck, HasProblem: Store.AIProblem is not null), state => state.IsRunningAICheck
            ? Ui.Spinner(20).Leading()
            : new PillButton(state.HasRunAICheck ? "Check Again…" : state.HasProblem ? "Try Again…" : "Start…", () => Store.Sheet = new AppSheet.AISetup(), state.HasRunAICheck ? PillButton.Look.Glass : PillButton.Look.Light).Leading().Id("checkup.ai"));
        action.Height = 36;
        var bottom = Ui.Column(14, detail, action);
        bottom.VerticalAlignment = VerticalAlignment.Bottom;
        Content = Ui.Layers(background, art, Ui.Layers(Live(Ui.Text("", 18, Palette.OnGreen(), Ui.SemiBold), () => Title).Top(), bottom).Pad(20, 18, 20, 20));
    }

    private static string Title =>
        Store.IsRunningAICheck ? "Reading your setup…"
            : Store.AIProblem is not null ? "The check didn’t finish"
            : Store.HasRunAICheck ? "Checked with AI" : "Check with AI";

    private static string Detail
    {
        get
        {
            if (Store.IsRunningAICheck) return Store.IsDemo ? "Usually under a minute." : "This can take a minute or two.";
            if (Store.AIProblem is { } problem) return problem.Message;
            if (!Store.HasRunAICheck) return "Finds what’s unclear, outdated or in conflict.";
            // The check runs on the user's key, so it says what it spent.
            var spent = Store.AICheckTokens is { } tokens ? $" It used {tokens.ToString("N0", CultureInfo.InvariantCulture)} tokens." : "";
            if (Store.IsDemo) return (Store.NewFromAI == 0 ? "Nothing new." : $"{Store.NewFromAI} more found.") + spent;
            return (Store.NewFromAI == 0 ? "Nothing to fix." : $"{Store.NewFromAI} found.") + spent;
        }
    }
}
