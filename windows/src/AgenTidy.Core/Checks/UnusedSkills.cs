using System.Globalization;

namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Skills that weren't used for a long time. Only Claude Code notes when it uses one.</summary>
    internal IEnumerable<Finding> UnusedSkills(DateTimeOffset now)
    {
        var old = now.AddDays(-90);
        List<(Skill Skill, string Place)> own = [.. scan.Skills.Select(skill => (skill, skill.Places.Keys.FirstOrDefault(place => Paths.Same(Paths.Parent(place), home[".claude/skills"])))).Where(one => one.Item2 is not null).Select(one => (one.skill, one.Item2!))];
        // Without enough notes, "never used" may only mean "never noted".
        if (own.Count < 10 || scan.SkillUse.Count < 5 || !scan.SkillUse.Values.Any(use => use > now.AddDays(-14))) return [];

        var quiet = Claude.QuietSkills;
        // The notes don't tell a personal skill from a project's with the same name.
        var inProjects = scan.Skills.Where(skill => skill.Agents.Contains(AITool.Claude)).SelectMany(skill => skill.Places.Keys.Where(place => !IsPersonal(place))).Select(Paths.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<(Skill Skill, string Name, DateTimeOffset? Use, IReadOnlyList<FileChange> Changes)> unused = [];
        foreach (var (skill, place) in own)
        {
            var name = Paths.Name(place);
            // These take no room, as Claude Code doesn't list their descriptions.
            if (quiet.Contains(name) || inProjects.Contains(name) || skill.FrontMatter.Values.GetValueOrDefault("disable-model-invocation") == "true") continue;
            DateTimeOffset? use = new[] { name, ShownName(skill) }.Where(scan.SkillUse.ContainsKey).Select(known => (DateTimeOffset?)scan.SkillUse[known]).Max();
            if ((use ?? NewestDate(skill, place) ?? now) >= old) continue;
            // Another agent may use it, and doesn't note that.
            if (Taking(skill, [AITool.Claude], [AITool.Claude]) is { } changes) unused.Add((skill, name, use, changes));
        }
        if (unused.Count == 0) return [];
        return [new("unused-skills", FindingGroup.Tidy, AssetKind.Skill, [AITool.Claude], unused.Count == 1 ? $"You may not need the skill {unused[0].Name}" : $"You may not need {unused.Count} skills",
            [.. unused.Select(one => new Evidence(one.Skill.Path, one.Use is { } use ? $"Last used {use.ToLocalTime().ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)}" : "No use noted", AITool.Claude))],
            "Just a hint, nothing is wrong. Claude Code has little room for skill descriptions, and drops those of the skills you use least first.",
            [.. unused.Select(one => new FixOption(one.Name, $"Set {one.Name} aside", one.Changes))],
            "Claude Code docs", new("https://code.claude.com/docs/en/skills#skill-descriptions-are-cut-short"), IsClearCut: false, IsHint: true, AllowsSeveral: true)];
    }

    /// <summary>When something about it last changed: the folder, its link or its text.</summary>
    private static DateTimeOffset? NewestDate(Skill skill, string place)
    {
        List<DateTimeOffset> dates = [];
        foreach (var url in new[] { place, skill.Url, Paths.Join(skill.Url, "SKILL.md") })
        {
            try
            {
                if (Links.IsTaken(url)) dates.AddRange([File.GetCreationTimeUtc(url), File.GetLastWriteTimeUtc(url)]);
            }
            catch (Exception error) when (Files.IsExpected(error)) { }
        }
        return dates.Count == 0 ? null : dates.Max();
    }
}
