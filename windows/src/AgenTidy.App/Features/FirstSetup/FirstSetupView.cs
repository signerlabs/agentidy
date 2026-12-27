using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// Questions on the left, the resulting rules on a sheet of paper on the right.
public sealed partial class FirstSetupView : LiveView
{
    private static readonly string[] languages = ["English", "Spanish", "Chinese", "Japanese", "German", "French"];
    private static readonly Brush ink = new SolidColorBrush(Palette.Rgb(0, 0.85)), paper = new SolidColorBrush(Palette.Rgb(0xFBFAF4));

    private FirstSetupAnswers answers = new();
    private ToolSet tools = ToolSet.Of(Store.ToolsWithoutRules);

    public FirstSetupView()
    {
        RequestedTheme = ElementTheme.Dark;
        var more = Fields.Text("Anything else", "In your own words", "", text => Set(answers with { More = text })).Id("firstSetup.more");
        more.AcceptsReturn = true;
        more.TextWrapping = TextWrapping.Wrap;
        more.MinHeight = 72;
        more.MaxHeight = 140;
        more.CornerRadius = new CornerRadius(Metrics.Corner);

        var questions = Ui.Scroll(Ui.Column(32,
            Ui.Column(Metrics.Small, Ui.Heading("About you", 40, Palette.OnGreen()), Ui.Text("Your answers become the rules your agents follow.", Fonts.Reading, Palette.OnGreen(0.82))),
            Question("I use my agent for", SetupWork.AllCases.Select(work => Choice(work.RawValue, () => answers.Work.Contains(work), () => Set(answers with { Work = Toggled(answers.Work, work) })))),
            Question("Reply in", languages.Select(language => Choice(language, () => answers.Language == language, () =>
                Set(answers with { Language = language, PublishLanguage = answers.PublishLanguage == language ? null : answers.PublishLanguage })))),
            Question("Write for others in", [
                Choice("The same", () => answers.PublishLanguage is null, () => Set(answers with { PublishLanguage = null })),
                .. languages.Select(language =>
                {
                    var choice = Choice(language, () => answers.PublishLanguage == language, () => Set(answers with { PublishLanguage = language })).Id($"firstSetup.publish.{language}");
                    Follow(() => answers.Language != language, isOther => choice.Visibility = isOther ? Visibility.Visible : Visibility.Collapsed);
                    return choice;
                })]),
            Question("Keep answers", SetupStyle.AllCases.Select(style => Choice(style.RawValue, () => answers.Style == style, () => Set(answers with { Style = style })))),
            Question("Ask me before", SetupBoundary.AllCases.Select(limit => Choice(limit.RawValue, () => answers.Boundaries.Contains(limit), () => Set(answers with { Boundaries = Toggled(answers.Boundaries, limit) })))),
            Ui.Column(13, Ui.Heading("Anything else", 19, Palette.OnGreen(), Ui.SemiBold), more)
        ).Pad(4, 36, Metrics.Medium, Metrics.Page));
        questions.MaxWidth = 580;

        var save = new PillButton("Save", () => _ = Store.SaveFirstSetup(answers, tools), PillButton.Look.Light, isLarge: true) { IsDefault = true, MinWidth = 144 }.Id("firstSetup.save");
        Follow(() => tools.IsEmpty, isEmpty => save.IsEnabled = !isEmpty);
        var agents = new WrapLayout(Metrics.Small);
        foreach (var tool in Store.ToolsWithoutRules) agents.Children.Add(Choice(tool.Name, () => tools.Contains(tool), () =>
        {
            tools = tools.Contains(tool) ? tools.Without([tool]) : tools.With([tool]);
            Refresh();
        }));
        var result = new Grid
        {
            RowSpacing = 20, MaxWidth = 560, Margin = new Thickness(0, 42, 0, 44),
            RowDefinitions = { new(), new() { Height = GridLength.Auto }, new() { Height = GridLength.Auto } },
            Children =
            {
                Paper(),
                At(1, Ui.Column(10, agents, Ui.Text("Saved as a new file for each agent. You can undo it in History.", Fonts.Detail, Palette.OnGreen(0.7)))),
                At(2, Ui.Line(Metrics.Small, save, new PillButton("Skip", Store.SkipFirstSetup, PillButton.Look.Glass, isLarge: true).Id("firstSetup.skip")))
            }
        };
        var page = Ui.Even(44, [questions, result]);
        page.MaxWidth = 1164;
        Content = page.Pad(52, 0, 56);
    }

    private void Set(FirstSetupAnswers value)
    {
        answers = value;
        Refresh();
    }

    private static HashSet<T> Toggled<T>(IReadOnlySet<T> set, T value) => set.Contains(value) ? [.. set.Where(other => !Equals(other, value))] : [.. set, value];

    private static FrameworkElement At(int row, FrameworkElement view)
    {
        Grid.SetRow(view, row);
        return view;
    }

    private static StackPanel Question(string title, IEnumerable<ChoicePill> choices)
    {
        var wrap = new WrapLayout(9);
        foreach (var choice in choices) wrap.Children.Add(choice);
        return Ui.Column(13, Ui.Heading(title, 19, Palette.OnGreen(), Ui.SemiBold), wrap);
    }

    private ChoicePill Choice(string title, Func<bool> isOn, Action choose)
    {
        ChoicePill pill = null!;
        // A click switches it before the answer is known.
        pill = new ChoicePill(title, () =>
        {
            choose();
            pill.Show(isOn());
        });
        Follow(isOn, pill.Show);
        return pill;
    }

    private Border Paper()
    {
        var text = Ui.Text("", 16, Palette.IsContrast ? Palette.Text : ink).Selectable().Spaced(26);
        // The real text, with its heading lines set larger.
        Follow(() => answers.RulesText, rules =>
        {
            text.Inlines.Clear();
            foreach (var line in rules.Split('\n'))
            {
                if (text.Inlines.Count > 0) text.Inlines.Add(new LineBreak());
                text.Inlines.Add(line.StartsWith('#') ? Ui.Run(line, 19, Ui.Bold) : Ui.Run(line, 16, Microsoft.UI.Text.FontWeights.Normal));
            }
        });
        var sheet = Ui.Card(Ui.Scroll(text.Pad(28, 26, 28, 28)), 18, background: Palette.IsContrast ? Palette.Panel : paper);
        sheet.RequestedTheme = ElementTheme.Light;
        sheet.Shadow = new ThemeShadow();
        sheet.Translation = new System.Numerics.Vector3(0, 0, 40);
        return sheet;
    }
}
