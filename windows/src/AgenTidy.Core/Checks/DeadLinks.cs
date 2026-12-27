namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Links to rules and skills that were moved or deleted.</summary>
    private IEnumerable<Finding> DeadLinks() => RulesThatLeadNowhere().Concat(SkillsThatLeadNowhere());

    private IEnumerable<Finding> RulesThatLeadNowhere()
    {
        List<(string Url, AITool Agent)> places = [(home[".claude/CLAUDE.md"], AITool.Claude), (home[".codex/AGENTS.md"], AITool.Codex), (home[".gemini/GEMINI.md"], AITool.Gemini)];
        foreach (var folder in Folders) places.AddRange([(Paths.Join(folder, "CLAUDE.md"), AITool.Claude), (Paths.Join(folder, "AGENTS.md"), AITool.Codex), (Paths.Join(folder, "GEMINI.md"), AITool.Gemini)]);
        foreach (var (link, agent) in places)
        {
            if (!Has(agent) || DeadTarget(link) is not { } target) continue;
            // The rules it stood for are missing, which is worth knowing.
            yield return LeadingNowhere([(link, target)], FindingGroup.Broken, AssetKind.Rules, [agent],
                $"{Paths.Name(link)} in {Paths.Name(Paths.Parent(link))} leads nowhere", $"It’s a link to a file that was moved or deleted, so {agent.Name} gets no rules from it.", false);
        }
    }

    private IEnumerable<Finding> SkillsThatLeadNowhere()
    {
        List<(string Folder, ToolSet Readers)> places =
        [
            (home[".claude/skills"], [AITool.Claude]), (home[".codex/skills"], [AITool.Codex]), (home[".gemini/config/skills"], [AITool.Gemini]), (home[".agents/skills"], [AITool.Codex, AITool.Gemini])
        ];
        foreach (var folder in Folders) places.AddRange([(Paths.Join(folder, ".claude/skills"), [AITool.Claude]), (Paths.Join(folder, ".agents/skills"), [AITool.Codex, AITool.Gemini])]);
        // Left behind by Gemini CLI. Nothing is missing without them.
        var old = home[".gemini/skills"];
        places.Add((old, [AITool.Gemini]));
        foreach (var (folder, readers) in places)
        {
            var agents = readers.Shared(scan.Tools);
            List<(string Url, string Target)> links = [.. home.Children(folder).Select(link => (link, DeadTarget(link))).Where(one => one.Item2 is not null).Select(one => (one.link, one.Item2!))];
            if (agents.IsEmpty || links.Count == 0) continue;
            yield return LeadingNowhere(links, folder == old ? FindingGroup.Tidy : FindingGroup.Broken, AssetKind.Skill, agents,
                links.Count == 1 ? $"The skill {Paths.Name(links[0].Url)} leads nowhere" : $"{links.Count} skills lead nowhere",
                links.Count == 1 ? "It’s a link to a folder that was moved or deleted." : "They’re links to folders that were moved or deleted.", true);
        }
    }

    /// <summary>Null for a drive that isn't plugged in right now, where nobody can tell.</summary>
    private string? DeadTarget(string link)
    {
        if (Links.Target(link) is not { } target) return null;
        var place = Path.IsPathRooted(target) ? target : Paths.Full(Paths.Join(Paths.Parent(link), target));
        return place is null || HomeFolder.IsAway(place) ? null : home.DeadTarget(link);
    }

    private Finding LeadingNowhere(IReadOnlyList<(string Url, string Target)> links, FindingGroup group, AssetKind kind, ToolSet agents, string title, string why, bool isClearCut)
    {
        string Shown(string target) => "→ " + home.ShortPath(target);
        return new("link:" + string.Join(':', links.Select(link => home.ShortPath(link.Url))), group, kind, [.. agents], title,
            [.. links.Select(link => new Evidence(home.ShortPath(link.Url), Shown(link.Target), agents.Only))], why,
            [new("fix", links.Count == 1 ? "Remove the link" : $"Remove the {links.Count} links",
                [.. links.Select(link => FileChange.Single(home.ShortPath(link.Url), DiffLineKind.Removed, Shown(link.Target), new FileAction.RemoveLink(link.Url, link.Target)))])],
            IsClearCut: isClearCut);
    }
}
