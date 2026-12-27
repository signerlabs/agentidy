using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

public sealed partial class FindingDetail : LiveView
{
    private readonly string id;
    private readonly HashSet<string> chosen = [];
    private readonly FindingActionBar bar;
    /// The same problem after a new scan, which may have moved its lines.
    private Finding finding;
    /// What the user typed for the chosen fix.
    private string typed = "";

    public FindingDetail(Finding finding)
    {
        this.finding = finding;
        id = finding.Id;
        if (Store.StateOf(finding) is FindingState.Fixed done) chosen.UnionWith(done.OptionID.Split('\n'));
        bar = new FindingActionBar(finding, () => ReadyOption) { VerticalAlignment = VerticalAlignment.Bottom };
        var page = Part(() => Current, current =>
        {
            this.finding = current;
            return Page();
        });
        page.MaxWidth = Metrics.ReadingWidth;
        page.HorizontalAlignment = HorizontalAlignment.Left;
        var column = new Grid { ColumnDefinitions = { new() { MaxWidth = Metrics.ReadingWidth + 64 } }, Children = { page.Pad(32, 10, 32, 96) } };
        page.HorizontalAlignment = HorizontalAlignment.Stretch;
        var scroll = Ui.Scroll(column);
        Content = Ui.Layers(scroll, Fade(), new Grid { ColumnDefinitions = { new() { MaxWidth = Metrics.ReadingWidth + 64 } }, Children = { bar }, VerticalAlignment = VerticalAlignment.Bottom });
    }

    /// Text runs out under the bar.
    private static Border Fade()
    {
        var brush = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
        var fade = new Border { Height = 84, VerticalAlignment = VerticalAlignment.Bottom, Background = brush, IsHitTestVisible = false, Margin = new Thickness(0, 0, 14, 0) };
        void Paint()
        {
            var color = Palette.Panel.Color;
            brush.GradientStops.Clear();
            brush.GradientStops.Add(new GradientStop { Color = color.With(0), Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = color, Offset = 0.5 });
        }
        Paint();
        fade.Loaded += (_, _) => Palette.Changed += Paint;
        fade.Unloaded += (_, _) => Palette.Changed -= Paint;
        return fade;
    }

    private Finding Current => Store.SelectedFinding is { } selected && selected.Id == id ? selected : finding;
    private bool IsOpen => Store.StateOf(finding).IsOpen;

    private FixOption? ChosenOption => finding.NeedsDecision
        ? FixOption.Joining([.. finding.Options.Where(option => chosen.Contains(option.Id))])
        : finding.Options.FirstOrDefault();

    /// Null until everything the fix needs is there.
    private FixOption? ReadyOption =>
        ChosenOption?.Input is null ? ChosenOption : string.IsNullOrWhiteSpace(typed) ? null : ChosenOption.Filled(typed);

    private StackPanel Page() => Ui.Column(28,
        Ui.Column(12,
            Ui.Line(14, [.. finding.Tools.Select(tool => Ui.Line(7, new ToolBadge(tool, 24), Ui.Text(tool.Name, brush: Palette.Secondary).Middle()))]),
            Ui.Heading(finding.Title, Fonts.PageTitle),
            Ui.Text(finding.Why, Fonts.Reading, Palette.Text).Spaced(26),
            finding is { SourceTitle: { } title, SourceURL: { } page } ? Ui.WebLink(title, page) : null
        ),
        Section("Now", [.. finding.Evidence.Select(evidence => new EvidenceRow(evidence))]),
        Section(finding.AllowsSeveral ? "Choose any" : finding.NeedsDecision ? "Choose one" : "Fix",
            finding.NeedsDecision ? Part(() => IsOpen, Options) : null,
            Part(() => (IsOpen, Option: Key(finding.Options.Where(option => chosen.Contains(option.Id)), option => option.Id)), _ => Changes()))
    );

    private StackPanel Options(bool isOpen) => Ui.Column(10, [.. finding.Options.Select(option =>
    {
        var row = new FixOptionRow(option, $"fix {id}", !isOpen, finding.AllowsSeveral, () => Choose(option));
        Follow(() => chosen.Contains(option.Id), row.Show);
        return row;
    })]);

    private StackPanel? Changes() => ChosenOption is not { } option ? null : Ui.Column(10,
        [IsOpen && option.Input is { } input ? new FixInputField(input, typed, Type) : null, .. option.Changes.Select(change => new DiffView(change))]);

    private static StackPanel Section(string title, params UIElement?[] content) =>
        Ui.Column(10, [Ui.Heading(title, 18, weight: Ui.SemiBold), .. content]);

    private void Choose(FixOption option)
    {
        if (finding.AllowsSeveral) { if (!chosen.Remove(option.Id)) chosen.Add(option.Id); }
        else
        {
            chosen.Clear();
            chosen.Add(option.Id);
        }
        Refresh();
        bar.Update();
    }

    private void Type(string text)
    {
        typed = text;
        bar.Update();
    }
}
