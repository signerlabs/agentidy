namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Gemini CLI kept its skills in a folder that Antigravity doesn't look in.</summary>
    private IEnumerable<Finding> UnseenSkills()
    {
        if (!Has(AITool.Gemini) || programs.Find("gemini") is not null) return [];
        string folder = home[".gemini/config/skills"], shared = home[".agents/skills"];
        List<string> skills = [.. home.Children(home[".gemini/skills"]).Where(skill =>
            home.Exists(Paths.Join(skill, "SKILL.md")) && !Links.IsTaken(Paths.Join(folder, Paths.Name(skill))) && !home.Exists(Paths.Join(shared, Paths.Name(skill))))];
        if (skills.Count == 0) return [];
        return [new("unseen-skills", FindingGroup.Broken, AssetKind.Skill, [AITool.Gemini], skills.Count == 1 ? "Gemini can’t find a skill" : $"Gemini can’t find {skills.Count} skills",
            [new(@"~\.gemini\skills", string.Join(", ", skills.Select(Paths.Name)), AITool.Gemini)], "They’re in the old Gemini CLI folder. Antigravity looks somewhere else.",
            [new("fix", "Link them where Gemini looks", [.. skills.Select(skill =>
            {
                string link = Paths.Join(folder, Paths.Name(skill)), target = Links.Resolve(skill);
                return FileChange.Single(home.ShortPath(link), DiffLineKind.Added, "→ " + home.ShortPath(target), new FileAction.AddLink(link, target));
            })])],
            "Antigravity docs", new("https://antigravity.google/docs/skills"))];
    }
}
