using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>One question to an AI: some files to check, next to the ones an agent reads along with them.</summary>
/// <param name="Shared">How many of the files, from the first on, are only there to compare with. They have a part of their own.</param>
public sealed record CheckPart(IReadOnlyList<CheckInput.Document> Files, int Shared = 0)
{
    public IReadOnlyList<CheckInput.Document> Skills { get; init; } = [];
    public IReadOnlyList<MCPServer> Servers { get; init; } = [];

    /// <summary>Everything that is checked in this part.</summary>
    public IReadOnlySet<string> OwnPaths => Files.Skip(Shared).Select(file => file.Path).Concat(Skills.Select(skill => skill.Path)).Concat(Servers.Select(server => server.Path)).ToHashSet();

    // MARK: The message

    /// <summary>Every file, skill and server is fenced with a marker that its authors cannot have guessed.</summary>
    public string Message(string? marker = null)
    {
        marker ??= NewMarker();
        IEnumerable<string> Documents(string tag, IReadOnlyList<CheckInput.Document> documents, int first) => documents.Select((document, index) =>
        {
            var lines = TextLines.Of(document.Content);
            var note = first + index <= Shared ? " shared=\"yes\"" : "";
            return $"<{tag} {marker} number=\"{first + index}\" path=\"{document.Path}\" read_by=\"{document.Readers}\" lines=\"{lines.Count}\"{note}>\n{Numbered(lines)}\n</{tag} {marker}>";
        });
        var parts = Documents("file", Files, 1).Concat(Documents("skill", Skills, Files.Count + 1)).Concat(Servers.Select((server, index) =>
            $"<server {marker} number=\"{Files.Count + Skills.Count + index + 1}\" path=\"{server.Path}\" used_by=\"{server.Agent.Name}\">\n{CheckInput.Line(server)}\n</server {marker}>"));
        return $"Check {Summary}.\n\n" + string.Join("\n\n", parts);
    }

    internal static string NewMarker() => Guid.NewGuid().ToString().ToUpperInvariant();

    internal static string Numbered(IReadOnlyList<string> lines) => string.Join('\n', lines.Select((line, index) => $"{index + 1}\t{line}"));

    private string Summary
    {
        get
        {
            if (Skills.Count == 0 && Servers.Count == 0) return Files.Count == 1 ? "these rules" : $"these {Files.Count} files";
            var counts = new[] { (Files.Count, "file"), (Skills.Count, "skill"), (Servers.Count, "MCP server") }.Where(count => count.Item1 > 0);
            return "what follows: " + string.Join(", ", counts.Select(count => $"{count.Item1} {count.Item2}{(count.Item1 == 1 ? "" : "s")}"));
        }
    }
}

public sealed partial class CheckInput
{
    // MARK: Splitting

    /// <summary>An AI that gets everything at once skims, and finds something else every time.</summary>
    private const int PartBytes = 16_000;

    public CheckPart Whole => new(Documents) { Skills = SkillDocuments, Servers = Servers };

    /// <summary>
    /// Parts that can be checked side by side. No agent reads two projects at once, so a file only has to
    /// be seen with the others in its folder and in the folders above it.
    /// </summary>
    public IReadOnlyList<CheckPart> Parts
    {
        get
        {
            if (Documents.Concat(SkillDocuments).Sum(document => document.Bytes) <= PartBytes) return [Whole];

            var folders = Documents.GroupBy(document => ScopeOf(document.Path), Paths.Comparer).ToDictionary(group => group.Key, group => group.ToList(), Paths.Comparer);
            List<(CheckPart Part, List<string> Above, int Bytes)> parts = [];
            foreach (var (folder, files) in folders.OrderBy(pair => pair.Key != "~").ThenBy(pair => pair.Key.ToLowerInvariant(), StringComparer.Ordinal))
            {
                var bytes = files.Sum(file => file.Bytes);
                List<string> above = [.. folders.Keys.Where(other => IsAbove(other, folder)).OrderBy(other => other != "~").ThenBy(other => other.ToLowerInvariant(), StringComparer.Ordinal)];
                // Projects with the same folders above them can go together.
                var open = parts.FindIndex(part => part.Above.SequenceEqual(above) && part.Bytes + bytes <= PartBytes);
                if (open >= 0)
                {
                    var (part, _, size) = parts[open];
                    parts[open] = (part with { Files = [.. part.Files, .. files] }, above, size + bytes);
                }
                else
                {
                    List<Document> shared = [.. above.SelectMany(other => folders[other])];
                    parts.Add((new([.. shared, .. files], shared.Count), above, bytes));
                }
            }
            List<CheckPart> all = [.. parts.Select(part => part.Part)];
            if (SkillDocuments.Count > 0 || Servers.Count > 0)
            {
                var personal = folders.GetValueOrDefault("~") ?? [];
                all.Add(new(personal, personal.Count) { Skills = SkillDocuments, Servers = Servers });
            }
            return all;
        }
    }

    /// <summary>The folder a rule file speaks for. "~" for personal rules, which are read everywhere.</summary>
    private static string ScopeOf(string path)
    {
        var end = path.LastIndexOf('\\');
        // Folders that hold settings rather than being a project of their own.
        return SettingsFolder().Replace(end < 0 ? "" : path[..end], "");
    }

    private static bool IsAbove(string folder, string other) => !Paths.Same(folder, other) && (folder == "~" || other.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"\\\.(?:claude|codex|gemini|agents)(?:\\.*)?\z")]
    private static partial Regex SettingsFolder();
}
