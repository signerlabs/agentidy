using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

public sealed partial class FindingRow : LiveView
{
    private readonly Finding finding;

    public FindingRow(Finding finding)
    {
        this.finding = finding;
        Content = Part(() => Store.StateOf(finding), Make);
    }

    private Row Make(FindingState state)
    {
        FrameworkElement icon = state switch
        {
            FindingState.Fixed => Icons.Disc("checkmark", 27, Palette.Tint, Palette.OnTint),
            FindingState.Skipped => Icons.Disc("minus", 27, Palette.Fill, Palette.Secondary),
            _ => new KindIcon(finding.Kind)
        };
        var tags = new WrapLayout(6);
        foreach (var tool in finding.Tools) tags.Children.Add(new ToolBadge(tool, 22));
        // It wasn't there at the last scan.
        if (Store.NewFindings.Contains(finding.Id) && state.IsOpen) tags.Children.Add(new Tag("New", Palette.Coral));
        tags.Children.Add(state switch
        {
            FindingState.Fixed => new Tag("Fixed", Palette.MintColor),
            FindingState.Skipped => new Tag("Skipped"),
            _ => finding.IsHint ? new Tag("Suggestion", Palette.Aqua) : finding.NeedsDecision ? new Tag("Your call", Palette.Amber) : new Tag(finding.Kind.Name)
        });
        if (finding.NeedsAI && state.IsOpen) tags.Children.Add(new Tag("AI", Palette.Violet, "sparkles"));
        return new Row(12,
            Ui.Layers(icon.Centered()).Sized(40, 40).Top(),
            Ui.Column(8, Ui.Text(finding.Title, 15, state.IsOpen ? Palette.Text : Palette.Secondary, Ui.Medium), tags).Pad(top: 1).Fill().Top());
    }
}
