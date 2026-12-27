using AgenTidy.Core;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class ScanProgressPanel : LiveView
{
    public ScanProgressPanel()
    {
        var steps = Ui.Column(20, [.. ScanStep.AllCases.Select(step => Part(
            () => (IsDone: Store.HasFinishedScan || step < Store.ScanStep, IsCurrent: step == Store.ScanStep, Count: Store.Count(step)),
            state => new ScanStepRow(step, state.IsDone, state.IsCurrent, state.Count)))]);
        var path = Ui.Code("", Palette.OnGreen(0.6)).OneLine().Silent();
        Content = Ui.Column(30,
            new IntroHeading("Scanning…", "Looking at how your agents are set up. This doesn’t change anything."),
            steps,
            Live(path, () => Store.ScanPath)
        );
    }
}
