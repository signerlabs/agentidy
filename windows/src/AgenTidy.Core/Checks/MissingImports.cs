namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>`@path` in a rule file pulls in another file. These lead to one that isn't there.</summary>
    private IEnumerable<Finding> MissingImports()
    {
        foreach (var file in scan.RuleFiles.Where(file => file.Agents.Contains(AITool.Claude)))
        {
            var lines = TextLines.Of(file.Content);
            // Paths count from the folder of the file, and a link stands in a folder of its own.
            string[] bases = [Paths.Parent(file.Url), .. home.Place(file.Path) is { } place ? (string[])[Paths.Parent(place)] : []];
            foreach (var (index, path) in RuleImports.All(lines))
            {
                var bare = RuleImports.Bare(path);
                // With backslashes Claude Code doesn't load it, even when the file is there.
                var slashed = bare.Replace('\\', '/');
                if (!LooksLikeFile(slashed) || bare.Contains(' ') || path.Replace('\\', '/').Starts("//")) continue;
                if (new[] { path, bare }.Any(name => name.Length > 0 && IsThere(name, bases))) continue;

                var line = lines[index];
                var isAlone = line.Trim(' ', '\t', '-', '*', '+') == "@" + path;
                var isBackwards = slashed != bare && IsThere(slashed, bases);
                var moved = isBackwards ? slashed : NewPlaceOf(slashed, bases[0]);
                var edit = LineEdit.In(lines, index + 1, [line], moved is null ? [] : [line.Replace("@" + bare, "@" + moved)]);
                yield return new($"import:{file.Path}:{bare}", FindingGroup.Broken, AssetKind.Rules, [AITool.Claude],
                    isBackwards ? "Claude Code skips a file with backslashes" : "A rule points to a missing file",
                    [new(file.Path, SecretRemover.Mask(line.Bare()), file.Agents.Only, index + 1)],
                    isBackwards ? "The file is there, but Claude Code only follows paths with forward slashes."
                        : moved is null ? $"{bare} is gone, so Claude Code reads nothing here." : $"{bare} is gone. There’s a file with the same name at {moved}.",
                    [new("fix", isBackwards ? "Use forward slashes" : moved is null ? "Remove this line" : $"Point to {moved}", [FileChange.Editing(file.Path, file.Url, [edit])])],
                    "Claude Code docs", new("https://code.claude.com/docs/en/memory#import-additional-files"),
                    // Other words on the line may still matter.
                    IsClearCut: moved is not null || isAlone);
            }
        }
    }

    /// <summary>Also true where nobody can tell right now.</summary>
    private bool IsThere(string name, IEnumerable<string> bases)
    {
        if (name.Contains('\\')) return false;
        if (RuleImports.Place(name, home) is { } place) return HomeFolder.IsAway(place) || home.Exists(place);
        return bases.Any(folder => home.Exists(Paths.Join(folder, name)));
    }

    /// <summary>Tells a file from a name or a package, such as @ada or @types/node.</summary>
    private static bool LooksLikeFile(string path) =>
        path.Starts("~/") || path.Starts("./") || path.Starts("../") || path.Starts("/") || path is [_, ':', '/', ..] || Paths.Extension(path) is "md" or "mdc" or "markdown" or "txt";

    /// <summary>Looks for the only other file with this name in the project.</summary>
    private string? NewPlaceOf(string path, string folder)
    {
        var name = path.Split('/')[^1];
        // The folders of the agents hold copies and records, and the home folder everything else.
        if (Paths.Same(folder, home.Url) || Paths.Name(folder).Starts(".") || !name.Contains('.')) return null;
        List<string> found = [], level = [folder];
        var looked = 0;
        for (var depth = 0; depth < 4; depth++)
        {
            List<string> next = [];
            foreach (var child in level.SelectMany(home.Children))
            {
                if (++looked > 4000) return null;
                var own = Paths.Name(child);
                if (own.Equals(name, StringComparison.OrdinalIgnoreCase)) found.Add(child);
                if (!own.Contains('.') && own.ToLowerInvariant() is not ("node_modules" or "build" or "dist" or "vendor" or "pods" or "bin" or "obj") && home.IsFolder(child)) next.Add(child);
            }
            level = next;
        }
        return found is [var only] && !only.Contains(' ') ? only[(folder.Length + 1)..].Replace('\\', '/') : null;
    }
}
