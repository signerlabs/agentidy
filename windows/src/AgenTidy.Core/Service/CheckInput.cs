using System.Text;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>What goes to an AI for a check.</summary>
public sealed partial class CheckInput
{
    /// <summary>A rule file, or the front matter of a skill.</summary>
    public sealed record Document(string Path, ToolSet Agents, string Content)
    {
        internal string Readers => string.Join(", ", Agents.Select(agent => agent.Name));
        internal int Bytes => Encoding.UTF8.GetByteCount(Content);
    }

    /// <summary>The most for one check.</summary>
    public const int MostFiles = 60;
    public const int MostSkills = 200;
    public const int MostServers = 100;
    public const int MostBytes = 300_000;

    public IReadOnlyList<RuleFile> Files { get; }
    public IReadOnlyList<Skill> Skills { get; }
    public IReadOnlyList<MCPServer> Servers { get; }

    private readonly Lazy<IReadOnlyList<Document>> documents, skillDocuments;

    public CheckInput(IEnumerable<RuleFile> files, IEnumerable<Skill> skills, IEnumerable<MCPServer> servers)
    {
        Files = [.. files];
        Skills = [.. skills.Where(skill => skill.FrontMatter.Text.Length > 0)];
        Servers = [.. servers.Where(server => server.IsOn && server.Runs.Length > 0)];
        documents = new(() => [.. Files.Select(file => new Document(file.Path, file.Agents, file.SafeContent))]);
        skillDocuments = new(() => [.. Skills.Select(skill => new Document(PathOf(skill), skill.Agents, SecretRemover.Clean(skill.FrontMatter.Text)))]);
    }

    /// <summary>Without keys.</summary>
    public IReadOnlyList<Document> Documents => documents.Value;
    /// <summary>Lines keep their numbers, as the front matter starts at the top of the file.</summary>
    public IReadOnlyList<Document> SkillDocuments => skillDocuments.Value;

    /// <summary>The same, with everything read that will be sent.</summary>
    public Task<CheckInput> CleanedAsync() => Task.Run(() =>
    {
        var input = new CheckInput(Files.Select(file => file.Current).OfType<RuleFile>(), Skills, Servers);
        _ = input.Documents;
        _ = input.SkillDocuments;
        return input;
    });

    public static string PathOf(Skill skill) => skill.Path + @"\SKILL.md";
    public static string Runs(MCPServer server) => LineBreaks().Replace(server.Runs, " ").Prefix(500);
    public static string Line(MCPServer server) => $"{server.Name}: {Runs(server)}";

    [GeneratedRegex(@"[\r\n]+")]
    private static partial Regex LineBreaks();

    /// <summary>Before keys are taken out, which hardly changes it.</summary>
    public int Bytes => Files.Sum(file => Encoding.UTF8.GetByteCount(file.Content)) + Skills.Sum(skill => Encoding.UTF8.GetByteCount(skill.FrontMatter.Text)) + Servers.Sum(server => Encoding.UTF8.GetByteCount(Line(server)));

    /// <summary>One server alone leaves nothing to compare.</summary>
    public bool IsEmpty => Files.Count == 0 && Skills.Count == 0 && Servers.Count < 2;
    public bool IsTooMuch => Files.Count > MostFiles || Skills.Count > MostSkills || Servers.Count > MostServers || Bytes > MostBytes;
}
