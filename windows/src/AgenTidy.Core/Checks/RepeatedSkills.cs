namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Two skills with one name, where an agent finds both.</summary>
    private IEnumerable<Finding> RepeatedSkills()
    {
        for (var index = 0; index < scan.Skills.Count; index++)
        {
            var first = scan.Skills[index];
            foreach (var second in scan.Skills.Skip(index + 1))
            {
                if (!first.Name.Equals(second.Name, StringComparison.OrdinalIgnoreCase) && ShownName(first) != ShownName(second)) continue;
                List<Clash> clashes = [.. first.Agents.Shared(second.Agents).Select(agent => ClashOf(first, second, agent)).OfType<Clash>()];
                if (clashes.Count > 0 && Clashing(first, second, clashes) is { } finding) yield return finding;
            }
        }
    }

    /// <summary>The name in the skill itself. Agents use the name of its folder when there is none.</summary>
    private static string ShownName(Skill skill) => skill.FrontMatter.Values.GetValueOrDefault("name") is { Length: > 0 } name ? name : skill.Name;

    /// <summary>What takes a skill away from these agents. Null when an agent would lose it that isn't one of `others`.</summary>
    private IReadOnlyList<FileChange>? Taking(Skill skill, ToolSet agents, ToolSet others)
    {
        var spots = skill.Places.Where(place => place.Value.Overlaps(agents)).Select(place => SkillShelf.Spot(place.Key)).ToHashSet(Paths.Comparer);
        List<KeyValuePair<string, ToolSet>> places = [.. skill.Places.Where(place => spots.Contains(SkillShelf.Spot(place.Key)))];
        // When the folder itself goes, every link to it has to go too.
        var isMoved = !places.All(place => Links.IsLink(place.Key));
        var losing = isMoved ? skill.Agents : places.Aggregate(new ToolSet(), (all, place) => all.With(place.Value));
        return losing.IsSubsetOf(others) ? SkillShelf.SettingAside(skill, home, isMoved ? null : agents) : null;
    }

    /// <summary>True for the folders that every project gets its skills from.</summary>
    private bool IsPersonal(string place) => new[] { ".claude/skills", ".codex/skills", ".gemini/config/skills", ".agents/skills" }.Any(folder => Paths.Same(home[folder], Paths.Parent(place)));

    /// <summary>True when two folders hold the same files, byte for byte.</summary>
    private bool IsSame(string first, string second)
    {
        IEnumerable<string> FilesIn(string folder, string below) => home.Children(folder).Where(child => Paths.Name(child) is not (".DS_Store" or "desktop.ini" or "Thumbs.db")).SelectMany(child =>
            !Links.IsLink(child) && home.IsFolder(child) ? FilesIn(child, below + Paths.Name(child) + "\\").Prepend(below + Paths.Name(child) + "\\") : [below + Paths.Name(child)]);
        List<string> names = [.. FilesIn(first, "")];
        return names.SequenceEqual(FilesIn(second, "")) && names.All(name => name.Ends("\\") || SameFile(Paths.Join(first, name), Paths.Join(second, name)));
    }

    private bool SameFile(string first, string second)
    {
        if (Links.IsLink(first) || Links.IsLink(second)) return Paths.Same(Links.Resolve(first), Links.Resolve(second));
        return Files.Length(first) is { } length && length == Files.Length(second) && Files.Read(first) is { } data && Files.Read(second) is { } other && data.AsSpan().SequenceEqual(other);
    }

    // MARK: Pieces

    /// <summary>Two places in which one agent finds skills with the same name.</summary>
    /// <param name="Winner">The one the agent uses. Null when it takes either.</param>
    private sealed record Clash(AITool Agent, IReadOnlyList<string> Places, string? Winner);

    private Clash? ClashOf(Skill first, Skill second, AITool agent)
    {
        IEnumerable<string> PlacesOf(Skill skill) => skill.Places.Where(place => place.Value.Contains(agent)).Select(place => place.Key).Order(StringComparer.Ordinal);
        foreach (var one in PlacesOf(first))
        {
            foreach (var other in PlacesOf(second))
            {
                List<string> personal = [.. new[] { one, other }.Where(IsPersonal)];
                var isSameFolder = Paths.Same(Paths.Name(one), Paths.Name(other));
                switch (agent)
                {
                    case AITool.Claude:
                        // The folder counts, and two skills of a project keep out of each other's way.
                        if (isSameFolder && personal.Count == 1 && !Claude.QuietSkills.Contains(Paths.Name(one))) return new(agent, [one, other], personal[0]);
                        break;
                    case AITool.Codex:
                        if (ShownName(first) != ShownName(second)) break;
                        string above = Paths.Parent(Paths.Parent(Paths.Parent(one))), others = Paths.Parent(Paths.Parent(Paths.Parent(other)));
                        if (personal.Count > 0 || Paths.IsIn(above, others) || Paths.IsIn(others, above)) return new(agent, [one, other], null);
                        break;
                    default:
                        // Which of the two names counts isn't documented, nor which of two folders in a project.
                        if (!isSameFolder || ShownName(first) != ShownName(second) || personal.Count == 0 || IsListed(one) || IsListed(other)) break;
                        var winner = personal.Count == 1 ? one == personal[0] ? other : one : Paths.IsIn(one, home[".gemini/config/skills"]) ? one : other;
                        return new(agent, [one, other], winner);
                }
            }
        }
        return null;
    }

    /// <summary>Antigravity can be told to leave skills out in a list next to the folder.</summary>
    private bool IsListed(string place) => home.Text(Paths.Join(Paths.Parent(Paths.Parent(place)), "skills.json"))?.Contains($"\"{Paths.Name(place)}\"") == true;

    private Finding? Clashing(Skill first, Skill second, List<Clash> clashes)
    {
        var agents = ToolSet.Of(clashes.Select(clash => clash.Agent));
        Skill[] copies = [first, second];
        var places = clashes[0].Places;
        var name = ShownName(first);
        var isOneFolder = Paths.Same(Paths.Parent(places[0]), Paths.Parent(places[1]));
        string Shown(string place) => home.ShortPath(isOneFolder ? place : Paths.Parent(place));
        // Takes the other one away.
        IReadOnlyList<FileChange>? Keeping(int index) => Taking(copies[1 - index], agents, copies[index].Agents);

        var isRepeat = IsSame(first.Url, second.Url);
        // A team may keep a copy in the project for those who don't have it.
        if (isRepeat && !clashes.All(clash => clash.Places.All(IsPersonal))) return null;
        List<FixOption> options = [];
        if (isRepeat)
        {
            var used = clashes.Where(clash => clash.Winner is not null).Select(clash => (int?)clash.Places.IndexOf(place => place == clash.Winner)).FirstOrDefault();
            var best = used ?? (Paths.IsIn(places[0], home[".codex/skills"]) ? 1 : 0);
            foreach (var index in new[] { best, 1 - best }) if (options.Count == 0 && Keeping(index) is { } changes) options.Add(new("fix", $"Keep the one in {Shown(places[index])}", changes));
        }
        else
        {
            foreach (var index in new[] { 0, 1 }) if (Keeping(index) is { } changes) options.Add(new("keep:" + home.ShortPath(places[index]), $"Keep the one in {Shown(places[index])}", changes));
        }
        if (options.Count == 0) return null;

        List<string> why = isRepeat ? ["Both copies are the same, so one is enough."] : [.. clashes.Select(clash => clash.Winner is { } winner
            ? $"{clash.Agent.Name} uses the one in {home.ShortPath(Paths.Parent(winner))} and hides the other." : $"{clash.Agent.Name} lists both and may pick either.")];
        if (places.FirstOrDefault(IsPersonal) is { } personal && !places.All(IsPersonal)) why.Add($"The one in {Shown(personal)} also works in your other projects.");
        var agent = clashes[0].Agent;
        return new("same-skill:" + string.Join(':', places.Select(home.ShortPath).Order(StringComparer.Ordinal)), isRepeat ? FindingGroup.Tidy : FindingGroup.Conflict, AssetKind.Skill, [.. agents],
            isRepeat ? $"The skill {name} is there twice" : $"Two different skills are called {name}",
            [.. places.Zip(copies, (place, copy) => new Evidence(home.ShortPath(place), Summary(copy), copy.Agents.Only))], string.Join(' ', why), options, $"{agent.Name} docs",
            new(agent switch
            {
                AITool.Claude => "https://code.claude.com/docs/en/skills#resolve-skills-that-share-a-name",
                AITool.Codex => "https://learn.chatgpt.com/docs/build-skills",
                _ => "https://antigravity.google/docs/customization-discovery#which-customization-wins"
            }), IsClearCut: isRepeat);
    }

    /// <summary>What it says it is for.</summary>
    private static string Summary(Skill skill) => skill.FrontMatter.Values.GetValueOrDefault("description") is { Length: > 0 } text ? Opening(text) : "No description";
}
