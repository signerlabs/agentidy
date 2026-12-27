namespace AgenTidy.Core;

/// <summary>Takes a skill out of use. Its folder moves into the history, so it is never lost.</summary>
public static class SkillShelf
{
    /// <summary>One change per place that leads to the skill, or only for the places where these agents look.</summary>
    public static IReadOnlyList<FileChange> SettingAside(Skill skill, HomeFolder home, ToolSet? agents = null) =>
    [
        // Links first: afterwards they would lead nowhere.
        .. skill.Places.Where(place => agents is not { } some || place.Value.Overlaps(some)).Select(place => place.Key)
            .OrderBy(place => Links.IsLink(place) ? 0 : 1).ThenBy(place => place, StringComparer.Ordinal).DistinctBy(Spot, Paths.Comparer).Select(place =>
            {
                if (Links.Target(place) is { } target) return FileChange.Single(home.ShortPath(place), DiffLineKind.Removed, "→ " + home.ShortPath(skill.Url), new FileAction.RemoveLink(place, target));
                List<string> files = [.. home.Children(place).Select(Paths.Name).Where(name => !name.Starts("."))];
                List<DiffLine> lines = [.. files.Take(6).Select((name, index) => new DiffLine(index, DiffLineKind.Removed, name))];
                if (files.Count > 6) lines.Add(new(6, DiffLineKind.Context, $"and {files.Count - 6} more"));
                return new FileChange(home.ShortPath(place), lines, new FileAction.SetAside(place));
            })
    ];

    /// <summary>Where a place really is. Two places are one when a whole folder of skills is a link to another.</summary>
    public static string Spot(string place) => Paths.Join(Links.Resolve(Paths.Parent(place)), Paths.Name(place));
}
