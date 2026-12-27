using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Lists everything that would leave this PC. Whatever isn't ticked stays.
public sealed partial class AIConfirmStep : LiveView
{
    private static readonly string[] sampleFiles =
        [@"~\.claude\CLAUDE.md", @"~\.codex\AGENTS.md", @"~\Projects\newsletter\CLAUDE.md", @"~\Projects\newsletter\AGENTS.md", @"~\Projects\shop-site\CLAUDE.md"];

    private readonly CheckInput input = Store.CheckInput;
    private readonly IReadOnlyList<string> files;
    /// The files to leave out. Everything else is sent.
    private readonly HashSet<string> heldBack = [];
    private bool sendsSkills = true, sendsServers = true;
    private AssetKind? opened;

    public AIConfirmStep()
    {
        files = Store.Scenario switch
        {
            null => [.. Store.RuleFiles.Select(file => file.Path)],
            DemoScenario.Experienced => sampleFiles,
            // People who are just starting out only have their personal rules.
            _ => sampleFiles[..2]
        };
        List<string> skills = [.. input.Skills.Select(skill =>
        {
            var about = SecretRemover.Clean(skill.FrontMatter.Values.GetValueOrDefault("description") ?? "");
            return about.Length == 0 ? skill.Name : $"{skill.Name}: {about}";
        })];
        List<string> servers = [.. input.Servers.Select(CheckInput.Line)];

        var send = new PillButton("Send", Send, PillButton.Look.Primary) { IsDefault = true }.Id("ai.start");
        Follow(() => Store.IsDemo ? heldBack.Count < files.Count : !Chosen.IsEmpty && !Chosen.IsTooMuch, isReady => send.IsEnabled = isReady);
        Content = new SheetFrame(
            "Send this?", Store.AIProvider is { } provider ? $"It goes straight to {provider.Company}, using your key." : null,
            Ui.Column(Metrics.Medium,
                // Above the files, where a long list can't push it out of sight.
                Part(() => Chosen.IsTooMuch, isTooMuch => isTooMuch ? new Problem("Too much for one check. Turn some off.", "ai.tooMuch") : null),
                Ui.Label("eye.slash", "Keys and passwords we spot are removed first", Palette.Secondary),
                Ui.Column(4, [.. files.Select(File)]),
                skills.Count == 0 ? null : Group(AssetKind.Skill, skills.Count == 1 ? "Name and description of 1 skill" : $"Names and descriptions of {skills.Count} skills", skills, isOn => sendsSkills = isOn),
                servers.Count == 0 ? null : Group(AssetKind.Mcp, servers.Count == 1 ? "Command of 1 MCP server" : $"Commands of {servers.Count} MCP servers", servers, isOn => sendsServers = isOn)
            ),
            null, [send, new PillButton("Cancel", () => Store.Sheet = null) { IsCancel = true }]);
    }

    private CheckBox File(string file) => Fields.Tick(Ui.Code(file).OneLine(), file, true, isOn =>
    {
        if (isOn) heldBack.Remove(file); else heldBack.Add(file);
        Refresh();
    });

    private StackPanel Group(AssetKind kind, string title, IReadOnlyList<string> lines, Action<bool> send)
    {
        var include = Fields.Tick(Ui.Text(title), title, true, isOn =>
        {
            send(isOn);
            Refresh();
        }).Id($"ai.include.{kind.RawValue}");
        var show = Ui.TextButton("Show", Palette.Link, () =>
        {
            opened = opened == kind ? null : kind;
            Refresh();
        }).Id($"ai.show.{kind.RawValue}");
        Follow(() => opened == kind, isOpen => show.Retitle(isOpen ? "Hide" : "Show"));
        return Ui.Column(9,
            new Row(Metrics.Small, include.Fill(), show),
            Part(() => opened == kind, isOpen => !isOpen ? null
                : Ui.Card(Ui.Column(6, [.. lines.Select(Line)]), 10, new Thickness(12))));
    }

    private static TextBlock Line(string text)
    {
        var line = Ui.Code(text, Palette.Secondary);
        line.MaxLines = 3;
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        return line;
    }

    private CheckInput Chosen => new([.. input.Files.Where(file => !heldBack.Contains(file.Path))], sendsSkills ? input.Skills : [], sendsServers ? input.Servers : []);

    private void Send()
    {
        if (Store.IsDemo) Store.RunSampleAICheck(); else Store.RunAICheck(Chosen);
    }
}
