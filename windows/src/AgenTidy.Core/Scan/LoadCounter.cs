using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Works out what each agent reads of the user's rules and skills, and when it reads it: with every
/// request, only while it works in one project, or only once it uses something. Follows what the makers
/// say about their agents, as it stood on 2026-12-29:
/// - Claude Code 2.1.358: https://code.claude.com/docs/en/memory and /skills
/// - Codex 0.180.0: https://learn.chatgpt.com/docs/agent-configuration/agents-md and /docs/build-skills
/// - Antigravity: https://antigravity.google/docs/rules and /skills
///
/// Left out: what MCP servers and plugins add, what an agent has noted for itself, and what it brings
/// along, like its system prompt. So is the room each agent keeps for its list of skills, which depends
/// on the model: with very many skills an agent shortens the list, and reads less than is counted here.
/// </summary>
public sealed partial class LoadCounter
{
    private readonly IVariables variables;
    private readonly IMachine machine;
    /// <summary>Every folder the agents have been used in, and the folders above.</summary>
    private readonly IReadOnlyList<string> folders;
    /// <summary>What to call each of these folders, so that no two share a name.</summary>
    private readonly Dictionary<string, string> names = new(Paths.Comparer);
    /// <summary>The text of each rule file, by its path.</summary>
    private readonly Dictionary<string, string> texts = new(Paths.Comparer);

    public HomeFolder Home { get; }
    public ScanResult Scan { get; }

    /// <param name="scan">The rules and skills as <paramref name="home"/> shows them.</param>
    public LoadCounter(HomeFolder home, ScanResult scan, IVariables variables, IMachine? machine = null)
    {
        Home = home;
        Scan = scan;
        this.variables = variables;
        this.machine = machine ?? new NoMachine();
        folders = [.. scan.Projects.SelectMany(home.Folders).Distinct(Paths.Comparer)];
        // The name of the folder, with the folders above it where that isn't enough.
        List<string> open = [.. folders];
        for (var count = 1; count <= 3; count++)
        {
            var groups = open.GroupBy(folder => string.Join('\\', folder.Split('\\', StringSplitOptions.RemoveEmptyEntries).TakeLast(count)), Paths.Comparer).ToList();
            foreach (var group in groups.Where(group => group.Count() == 1)) names[group.First()] = group.Key;
            open = [.. groups.Where(group => group.Count() > 1).SelectMany(group => group)];
        }
        foreach (var folder in open) names[folder] = home.ShortPath(folder);
        foreach (var file in scan.RuleFiles) texts.TryAdd(file.Url, file.Content);
    }

    /// <summary>Looks at the rules and skills first, for the agents and projects an earlier scan found.</summary>
    public static LoadCounter Of(HomeFolder home, ScanResult like, IVariables variables, IMachine? machine = null) =>
        new(home, new PCScanner(home, variables, machine).RulesAndSkills(like), variables, machine);

    /// <summary>Everything the agents read, piece by piece.</summary>
    public IReadOnlyList<LoadPiece> Pieces()
    {
        var codex = Home.Toml(Home[".codex/config.toml"]);
        return [.. ClaudeRules(), .. CodexRules(codex), .. GeminiRules(), .. AITool.AllCases.SelectMany(tool => Skills(tool, codex))];
    }

    /// <summary>
    /// What these changes would do to what the agents read. Null when they no longer fit the files, or
    /// are about something that isn't counted here.
    /// </summary>
    public ContextEffect? Effect(IReadOnlyList<FileAction> actions, IReadOnlyList<LoadPiece> before) => Effects([actions], before).Joint;

    /// <summary>
    /// The same for several changes made one after the other: what each does once the ones before it
    /// are made, and what all of them do together. One can change what another does, so adding up what
    /// each would do alone can come out wrong. One that no longer fits is left out, as it is when they
    /// are made.
    /// </summary>
    public (IReadOnlyList<ContextEffect?> Each, ContextEffect? Joint) Effects(IReadOnlyList<IReadOnlyList<FileAction>> changes, IReadOnlyList<LoadPiece> before)
    {
        var planned = Home;
        var pieces = before;
        List<FileAction> made = [];
        List<ContextEffect?> each = [];
        foreach (var actions in changes)
        {
            if (planned.After(actions) is not { } next)
            {
                each.Add(null);
                continue;
            }
            var after = Of(next, Scan, variables, machine).Pieces();
            each.Add(ContextEffect.Of(actions, pieces, after, [planned, next]));
            (planned, pieces) = (next, after);
            made.AddRange(actions);
        }
        return (each, made.Count == 0 ? null : ContextEffect.Of(made, before, pieces, [Home, planned]));
    }

    // MARK: Rules

    /// <summary>Claude Code reads its files whole, with what they pull in, but without comments.</summary>
    private List<LoadPiece> ClaudeRules()
    {
        List<(string Place, string File, string Text, string? Folder, LoadScope Scope)> places = [];
        foreach (var place in Scan.RulePlaces.GetValueOrDefault(AITool.Claude) ?? [])
        {
            var file = Home.Real(place);
            if (!texts.TryGetValue(file, out var text)) continue;
            var folder = FolderOf(place);
            var scope = ScopeOf(folder);
            if (place.Contains(@"\.claude\rules\", StringComparison.OrdinalIgnoreCase))
            {
                // The settings at the top of a rule stay behind. With paths, it waits for a file that matches.
                if (IsSet("paths", new FrontMatter(text))) scope = new LoadScope.WhenUsed();
                text = Body(text);
            }
            places.Add((place, file, text, folder, scope));
        }
        List<LoadPiece> pieces = [];
        // What is counted already at each time it reads: it takes in a file once.
        Dictionary<LoadScope, HashSet<string>> seen = [];
        HashSet<string> SeenAt(LoadScope scope)
        {
            if (!seen.TryGetValue(scope, out var files)) seen[scope] = files = new(Paths.Comparer);
            return files;
        }
        foreach (var place in places) SeenAt(place.Scope).Add(place.File);

        void Add(string text, string place, string file, string? folder, LoadScope scope, int depth)
        {
            pieces.Add(Rules(WithoutComments(text), place, file, AITool.Claude, folder, scope));
            // A file can pull in others, and those can too, four files deep.
            if (depth >= 4) return;
            foreach (var other in RuleImports.FilesIn(text, place, Home))
            {
                var real = Home.Real(other);
                if (SeenAt(new LoadScope.Always()).Contains(real) || !SeenAt(scope).Add(real) || Home.Text(other) is not { } pulled) continue;
                Add(pulled, other, real, folder, scope, depth + 1);
            }
        }
        foreach (var place in places) Add(place.Text, place.Place, place.File, place.Folder, place.Scope, 0);
        return pieces;
    }

    /// <summary>
    /// Codex reads its own file whole. For a project it joins the files from the top of the repository
    /// down, and stops after so many bytes, in the middle of a file if need be.
    /// </summary>
    private List<LoadPiece> CodexRules(TomlText? settings)
    {
        List<LoadPiece> pieces = [];
        HashSet<string> counted = new(Paths.Comparer);
        foreach (var place in (Scan.RulePlaces.GetValueOrDefault(AITool.Codex) ?? []).Where(place => FolderOf(place) is null))
        {
            var file = Home.Real(place);
            if (!texts.TryGetValue(file, out var text) || !counted.Add(file)) continue;
            pieces.Add(Rules(text, place, file, AITool.Codex, null));
        }
        var limit = Math.Max(settings?.Find("project_doc_max_bytes")?.Number ?? 32 * 1024, 0);
        foreach (var files in Scan.CodexReads)
        {
            var left = limit;
            foreach (var place in files)
            {
                var file = Home.Real(place);
                if (!texts.TryGetValue(file, out var text)) continue;
                var data = Encoding.UTF8.GetBytes(text);
                var taken = Math.Min(data.Length, left);
                left -= taken;
                if (taken <= 0 || !counted.Add(file)) continue;
                var isCut = taken < data.Length;
                pieces.Add(Rules(isCut ? Encoding.UTF8.GetString(data, 0, taken) : text, place, file, AITool.Codex, FolderOf(place), isCut: isCut));
            }
        }
        return pieces;
    }

    /// <summary>Antigravity reads AGENTS.md and GEMINI.md whole. A file in a rules folder says itself when it applies.</summary>
    private List<LoadPiece> GeminiRules()
    {
        List<LoadPiece> pieces = [];
        foreach (var place in Scan.RulePlaces.GetValueOrDefault(AITool.Gemini) ?? [])
        {
            var file = Home.Real(place);
            if (!texts.TryGetValue(file, out var whole)) continue;
            var folder = FolderOf(place);
            // It stops after so many bytes of any one file.
            const int limit = 24_000;
            var data = Encoding.UTF8.GetBytes(whole);
            var isCut = data.Length > limit;
            var text = isCut ? Encoding.UTF8.GetString(data, 0, limit) : whole;
            void Add(string read, LoadScope? scope = null, bool cut = false) => pieces.Add(Rules(read, place, file, AITool.Gemini, folder, scope, cut));

            if (!place.Contains(@"\.gemini\config\rules\", StringComparison.OrdinalIgnoreCase) && !place.Contains(@"\.agents\rules\", StringComparison.OrdinalIgnoreCase))
            {
                Add(text, cut: isCut);
                continue;
            }
            // Only the files right in the folder count.
            if (!Paths.Same(Paths.Name(Paths.Parent(place)), "rules")) continue;
            var block = new FrontMatter(whole);
            var trigger = Comment().Replace(block.Values.GetValueOrDefault("trigger") ?? "", "").Trim(' ', '\t', '"', '\'');
            switch (trigger)
            {
                case "always_on":
                    Add(text, cut: isCut);
                    break;
                case "model_decision" when IsSet("description", block):
                    // Where it is and what it is for, until a task matches.
                    Add($"- {Home.ShortPath(place)}: {block.Values.GetValueOrDefault("description") ?? ""}");
                    Add(text, new LoadScope.WhenUsed(), isCut);
                    break;
                case "glob" when IsSet("globs", block) || IsSet("glob", block):
                case "manual":
                    Add(text, new LoadScope.WhenUsed(), isCut);
                    break;
                // Without a word on when it applies, it is never read.
            }
        }
        return pieces;
    }

    private LoadPiece Rules(string text, string place, string file, AITool tool, string? folder, LoadScope? scope = null, bool isCut = false) =>
        new(tool, LoadPieceKind.Rules, scope ?? ScopeOf(folder), place, file, NameOf(place, folder), TokenEstimate.Tokens(text, tool), isCut);

    // MARK: Skills

    /// <summary>Every agent keeps a list of its skills in each request, and reads a skill itself once it uses it.</summary>
    private List<LoadPiece> Skills(AITool tool, TomlText? settings)
    {
        if (!Scan.Installs.ContainsKey(tool)) return [];
        List<string> own = [.. new[] { ".claude/skills", ".codex/skills", ".gemini/config/skills", ".agents/skills" }.Select(folder => Home[folder])];
        bool IsOwn(string place) => own.Any(folder => Paths.Same(folder, Paths.Parent(place)));
        // One place for each skill: the user's own before a project's.
        List<(Skill Skill, string Place)> found = [];
        foreach (var skill in Scan.Skills)
        {
            List<string> places = [.. skill.Places.Where(one => one.Value.Contains(tool)).Select(one => one.Key).Order(StringComparer.Ordinal)];
            if ((places.FirstOrDefault(IsOwn) ?? places.FirstOrDefault()) is { } place) found.Add((skill, place));
        }
        var listing = tool == AITool.Claude ? new ClaudeSettings(Home, machine, folders).SkillListing : new Dictionary<string, string>();
        var describes = tool != AITool.Codex || CodexDescribesSkills(settings);

        List<LoadPiece> pieces = [];
        foreach (var (skill, place) in found)
        {
            var folderName = Paths.Name(place);
            bool IsHidden(string by) => found.Any(other =>
                !Paths.Same(other.Skill.Url, skill.Url) && Paths.Name(other.Place) == folderName && Paths.Same(Paths.Parent(other.Place), Home[by]));
            bool isListed = true, isDescribed = describes;
            if (tool == AITool.Claude)
            {
                // One of the user's own hides a project's skill of the same name.
                if (!IsOwn(place) && IsHidden(".claude/skills")) continue;
                var setting = listing.GetValueOrDefault(folderName);
                if (setting == "off") continue;
                if (setting == "name-only") isDescribed = false;
                if (setting == "user-invocable-only" || skill.FrontMatter.Values.GetValueOrDefault("disable-model-invocation") == "true") isListed = false;
            }
            // Of its two folders for the user's own skills, this one comes second.
            else if (tool == AITool.Gemini && Paths.Same(Paths.Parent(place), Home[".agents/skills"]) && IsHidden(".gemini/config/skills")) continue;

            var values = skill.FrontMatter.Values;
            var name = values.GetValueOrDefault("name") is { Length: > 0 } given ? given : folderName;
            var description = string.Join(' ', new[] { values.GetValueOrDefault("description"), tool == AITool.Claude ? values.GetValueOrDefault("when_to_use") : null }.Where(part => part is { Length: > 0 }));
            // Each agent has its own way to write the list, and cuts a long description short.
            var line = tool switch
            {
                AITool.Claude => $"- {name}" + (isDescribed && description.Length > 0 ? $": {description.Prefix(1_536)}" : ""),
                AITool.Codex => $"- {name}: " + (isDescribed && description.Length > 0 ? $"{description.Prefix(1_024)} " : "") + $@"(file: {place}\SKILL.md)",
                _ => $"- {name}: {description} ({place})"
            };
            var file = Paths.Join(skill.Url, "SKILL.md");
            var folder = FolderOf(place);
            if (isListed) pieces.Add(new(tool, LoadPieceKind.Listing, ScopeOf(folder), place, file, name, TokenEstimate.Tokens(line, tool)));
            if (Home.Text(Paths.Join(place, "SKILL.md")) is not { } text) continue;
            // Claude Code leaves the settings at the top behind. The others open the file as it is.
            pieces.Add(new(tool, LoadPieceKind.Skill, new LoadScope.WhenUsed(), place, file, name, TokenEstimate.Tokens(tool == AITool.Claude ? Body(text) : text, tool)));
        }
        return pieces;
    }

    /// <summary>Codex left the descriptions out of its list with 0.176.0. A setting says otherwise.</summary>
    private bool CodexDescribesSkills(TomlText? settings)
    {
        if (settings?.Find("omit_skill_descriptions", "features")?.Value is { } value) return value == "false";
        List<string> versions = [.. (Scan.Installs.GetValueOrDefault(AITool.Codex) ?? []).Select(install => install.Version).OfType<string>()];
        return versions.Count > 0 && versions.All(version => IsBefore(version, 0, 176, 0));
    }

    /// <summary>True for a version below this one, such as "0.175.2" below 0.176.0.</summary>
    private static bool IsBefore(string version, params ReadOnlySpan<int> other)
    {
        var parts = version.Split('.');
        for (var index = 0; index < other.Length; index++)
        {
            var digits = index < parts.Length ? string.Concat(parts[index].TakeWhile(char.IsAsciiDigit)) : "";
            var number = int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
            if (number != other[index]) return number < other[index];
        }
        return false;
    }

    // MARK: Places

    /// <summary>The folder a rule file or a skill is for. Null for what an agent reads wherever it works.</summary>
    private string? FolderOf(string place)
    {
        var parent = Paths.Parent(place);
        if (new[] { ".claude", ".codex", ".gemini", ".agents" }.Any(folder => Paths.IsIn(parent, Home[folder]))) return null;
        var parts = parent.Split('\\');
        var index = Array.FindLastIndex(parts, part => Paths.Same(part, ".claude") || Paths.Same(part, ".agents"));
        if (index < 0) return parent;
        // The top of a drive keeps its backslash.
        return index == 1 ? parts[0] + "\\" : string.Join('\\', parts[..index]);
    }

    private LoadScope ScopeOf(string? folder) => folder is null ? new LoadScope.Always() : new LoadScope.Project(names.GetValueOrDefault(folder) ?? Home.ShortPath(folder));

    /// <summary>"AGENTS.md in shop", or the whole path for a file that isn't in a project.</summary>
    private string NameOf(string file, string? folder) =>
        folder is not null && !Paths.Same(file, folder) && Paths.IsIn(file, folder) ? $"{file[folder.TrimEnd('\\').Length..].TrimStart('\\')} in {Paths.Name(folder)}" : Home.ShortPath(file);

    // MARK: Texts

    /// <summary>True when the settings at the top of a file give this, as a value or as a list.</summary>
    private static bool IsSet(string key, FrontMatter block)
    {
        if (!block.Values.TryGetValue(key, out var value)) return false;
        var lines = TextLines.Of(block.Text);
        var index = lines.IndexOf(line => line.Starts(key + ":"));
        var next = index >= 0 && index + 1 < lines.Count ? lines[index + 1] : "";
        return value.Length > 0 || next.Bare().Starts("-");
    }

    /// <summary>The text without the settings at its top.</summary>
    public static string Body(string text)
    {
        var block = new FrontMatter(text);
        return block.Text.Length == 0 ? text : string.Join('\n', TextLines.Of(text).Skip(TextLines.Of(block.Text).Count));
    }

    /// <summary>Claude Code leaves out comments that stand on lines of their own, except in a code block.</summary>
    public static string WithoutComments(string text)
    {
        if (!text.Contains("<!--")) return text;
        var lines = TextLines.Of(text);
        List<string> kept = [];
        string? fence = null;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var start = line.Bare();
            if (fence is not null)
            {
                if (start.Starts(fence)) fence = null;
            }
            else if (start.Starts("```") || start.Starts("~~~"))
            {
                fence = start[..3];
            }
            else if (start.Starts("<!--") && lines.IndexOf(other => other.Contains("-->"), index) is >= 0 and var end)
            {
                index = end;
                continue;
            }
            kept.Add(line);
        }
        return string.Join('\n', kept);
    }

    [GeneratedRegex(@"\s#.*")]
    private static partial Regex Comment();
}
