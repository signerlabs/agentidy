using AgenTidy.Core;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class WelcomePanel : LiveView
{
    public WelcomePanel()
    {
        var scan = new PillButton("Scan", () => _ = Store.Scan(), PillButton.Look.Light, isLarge: true) { IsDefault = true, MinWidth = 144 }.Id("welcome.scan");
        var signIn = Part(() => Store.IsSignedIn, isSignedIn => isSignedIn ? null
            : new PillButton("Sign In", () => Store.Sheet = new AppSheet.SignIn(), PillButton.Look.Glass, isLarge: true).Id("welcome.signIn"));
        Content = Ui.Column(Metrics.Large,
            new IntroHeading("Tidy up your agent", "Check how Claude Code, Codex and Gemini are set up on this PC. Fix what’s broken in a few clicks."),
            Ui.Line(Metrics.Small, scan, signIn),
            Ui.Label("lock", "Stays on this PC", Palette.OnGreen(0.72), 14)
        );
        Loaded += (_, _) => scan.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
    }
}
