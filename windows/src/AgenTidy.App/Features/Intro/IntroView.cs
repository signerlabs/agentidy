using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Welcome, scan and next step share one screen so the picture on the right never jumps.
public sealed partial class IntroView : LiveView
{
    private enum Panel { Welcome, Scanning, NoTools, Summary }

    public IntroView()
    {
        RequestedTheme = ElementTheme.Dark;
        var panel = Part(() => Store.Stage switch
        {
            AppStage.Scanning => Panel.Scanning,
            AppStage.Summary => Store.FoundTools.Count == 0 ? Panel.NoTools : Panel.Summary,
            _ => Panel.Welcome
        }, value => (value switch
        {
            Panel.Scanning => (FrameworkElement)new ScanProgressPanel(),
            Panel.NoTools => new NoToolsPanel(),
            Panel.Summary => new ScanSummaryPanel(),
            _ => new WelcomePanel()
        }).Middle().FadeIn(delay: 0.14)).Pad(72, 0, 0, Metrics.TitleBar);
        var keys = new KeysView { MaxWidth = 620, MaxHeight = 620 }.Pad(0, 0, Metrics.Large, Metrics.TitleBar / 2);
        Grid.SetColumn(keys, 1);
        Content = new Grid
        {
            ColumnDefinitions = { new() { Width = new GridLength(564) }, new() },
            Children = { panel, keys }
        };
    }
}
