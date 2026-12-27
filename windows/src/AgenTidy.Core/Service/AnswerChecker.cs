using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Keeps only what can be proven against what was sent: every quote and every line to be changed is in the
/// file at the place it names. The rest is thrown away, so a made-up quote never reaches the user.
/// </summary>
public sealed partial class AnswerChecker(CheckPart part, IReadOnlyList<Guidance.Statement> statements)
{
    /// <summary>Something that was sent, under the number the AI knows it by.</summary>
    private sealed record Item(AssetKind Asset, string Path, ToolSet Agents, IReadOnlyList<string> Lines, CheckAnswer.ServerName? Server = null);

    private const int MostFindings = 10;
    /// <summary>How far off a line number may be before the text counts as not found.</summary>
    private const int Slack = 3;

    private readonly List<Item> items =
    [
        .. part.Files.Select(file => new Item(AssetKind.Rules, file.Path, file.Agents, TextLines.Of(file.Content))),
        .. part.Skills.Select(skill => new Item(AssetKind.Skill, skill.Path, skill.Agents, TextLines.Of(skill.Content))),
        .. part.Servers.Select(server => new Item(AssetKind.Mcp, server.Path, [server.Agent], [CheckInput.Line(server)], new(server.Name, server.Agent, server.Path)))
    ];

    private Item? At(int number) => number > 0 && number <= items.Count ? items[number - 1] : null;

    public IReadOnlyList<CheckAnswer.Problem> Check(RawAnswer answer)
    {
        List<CheckAnswer.Problem> problems = [];
        foreach (var raw in answer.Findings)
        {
            if (problems.Count >= MostFindings) break;
            if (Check(raw, problems.Count + 1) is { } problem) problems.Add(problem);
        }
        return problems;
    }

    private CheckAnswer.Problem? Check(RawAnswer.Problem raw, int number)
    {
        if (raw.Kind is not ("conflict" or "unclear" or "outdated" or "duplicate" or "overlap") || raw.Evidence.Count == 0) return null;
        List<CheckAnswer.Quote> evidence = [];
        List<int> quoted = [];
        foreach (var quote in raw.Evidence)
        {
            if (At(quote.File) is not { } item || Find(quote, item) is not { } found) return null;
            evidence.Add(found);
            quoted.Add(quote.File - 1);
        }
        if (raw.Kind is "conflict" or "duplicate" && evidence.Count < 2) return null;
        HashSet<int> sources = [.. quoted], touched = [.. quoted];
        if (raw.Kind == "overlap" && !IsOverlap(sources)) return null;

        List<CheckAnswer.Option> options = [];
        foreach (var option in raw.Options)
        {
            if (Check(option, raw.Kind, sources, options.Count + 1) is not { } sound) continue;
            options.Add(sound);
            touched.UnionWith(option.Changes.Select(change => change.File - 1));
        }
        if (options.Count == 0) return null;

        var agents = raw.Kind == "overlap" ? Shared(sources) : touched.Aggregate(new ToolSet(), (all, index) => all.With(items[index].Agents));
        var source = statements.FirstOrDefault(statement => statement.Id == raw.Guidance);
        var asset = quoted.Select(index => items[index].Asset).GroupBy(kind => kind).MaxBy(group => group.Count())!.Key;
        return new($"ai-{number}", raw.Kind, asset, raw.Title.Trim(), raw.Why.Trim(), agents, source is null ? null : new(source.Title, source.Url), evidence, options);
    }

    // MARK: Options

    private CheckAnswer.Option? Check(RawAnswer.Option option, string kind, IReadOnlySet<int> quoted, int number)
    {
        if (ChangesOf(option.Changes) is not { } changes || RemovalsOf(option, quoted) is not { } removals || changes.Count + removals.Count == 0) return null;
        List<Item> taken = [.. removals.Order().Select(index => items[index])];
        // Only an overlap is a reason to take something out, and what is taken out needs no edit.
        if (taken.Count > 0 && (kind != "overlap" || changes.Any(change => taken.Any(item => item.Path == change.Path)))) return null;
        return new($"option-{number}", option.Title.Trim(), changes)
        {
            SetAside = [.. taken.Where(item => item.Server is null).Select(item => item.Path)], TurnOff = [.. taken.Select(item => item.Server).OfType<CheckAnswer.ServerName>()]
        };
    }

    /// <summary>A fix the review wrote in place of a bad one. It may only change words.</summary>
    internal CheckAnswer.Option? Check(CheckReview.Fix fix, string kind) => Check(new RawAnswer.Option(fix.Title, fix.Changes, [], []), kind, new HashSet<int>(), 1);

    /// <summary>Null when one of them is not possible, as half of a solution is worse than none.</summary>
    private List<CheckAnswer.Change>? ChangesOf(IReadOnlyList<RawAnswer.Change> raw)
    {
        List<CheckAnswer.Change> changes = [];
        List<Piece> pieces = [];
        foreach (var change in raw)
        {
            if (At(change.File) is not { } item) return null;
            if (Find(change, item) is { } found) changes.Add(found); else if (PieceOf(change, item) is { } piece) pieces.Add(piece); else return null;
        }
        // One change for all pieces of a line.
        foreach (var group in pieces.GroupBy(piece => (piece.Path, piece.Line)).OrderBy(group => group.Key.Path, StringComparer.Ordinal).ThenBy(group => group.Key.Line))
        {
            var old = group.First().Text;
            string text = old;
            var next = old.Length;
            // From the end, so that the places of the others stay right.
            foreach (var piece in group.OrderByDescending(piece => piece.Start))
            {
                if (piece.End > next) return null;
                next = piece.Start;
                text = text.Replacing(piece.Start, piece.End, piece.Replace);
            }
            // Without a letter or a digit, only a bullet is left of the rule.
            IReadOnlyList<string> added = LetterOrDigit().IsMatch(text) ? TextLines.Of(text.TrimEnd()) : [];
            if (!IsAllowed([old], added)) return null;
            changes.Add(new(group.Key.Path, group.Key.Line, [old], added));
        }
        for (var index = 1; index < changes.Count; index++) if (changes.Take(index).Any(earlier => earlier.Overlaps(changes[index]))) return null;
        return changes;
    }

    /// <summary>Null when that is not backed by the evidence, or would leave an agent without any of the things that do the job.</summary>
    private HashSet<int>? RemovalsOf(RawAnswer.Option option, IReadOnlySet<int> quoted)
    {
        HashSet<int> removals = [];
        foreach (var (number, asset) in option.SetAside.Select(number => (number, AssetKind.Skill)).Concat(option.TurnOff.Select(number => (number, AssetKind.Mcp))))
        {
            if (At(number) is not { } item || item.Asset != asset || !quoted.Contains(number - 1) || IsAmbiguous(item)) return null;
            removals.Add(number - 1);
        }
        var kept = quoted.Except(removals).Aggregate(new ToolSet(), (all, index) => all.With(items[index].Agents));
        return removals.All(index => items[index].Agents.IsSubsetOf(kept)) ? removals : null;
    }

    /// <summary>One file can hold a server of the same name twice, for the user and for a project.</summary>
    private bool IsAmbiguous(Item item) => item.Server is { } server && items.Count(other => other.Server == server) > 1;

    private bool IsOverlap(IReadOnlySet<int> quoted)
    {
        List<AssetKind> assets = [.. quoted.Select(index => items[index].Asset).Distinct()];
        return quoted.Count >= 2 && assets is [not AssetKind.Rules] && !Shared(quoted).IsEmpty;
    }

    private ToolSet Shared(IEnumerable<int> indices) => indices.Aggregate(ToolSet.Of(AITool.AllCases), (all, index) => all.Shared(items[index].Agents));

    // MARK: Finding the words

    private static CheckAnswer.Quote? Find(RawAnswer.Quote quote, Item item)
    {
        var wanted = LinesOf(quote.Text);
        if (wanted.Count == 0) return null;
        var part = wanted[0].Bare();
        if (item.Server is { } server)
        {
            // The name alone will do. Whatever was quoted, the whole line is shown.
            return part == server.Name || part.Length >= 4 && item.Lines[0].Contains(part, StringComparison.Ordinal) ? new(item.Path, null, item.Lines[0]) : null;
        }
        if (Nearest(quote.Line, item, index => Stand(wanted, index, item.Lines)) is { } found) return new(item.Path, found + 1, string.Join('\n', wanted.Select(line => line.Bare())));
        // Part of a single line is fine for evidence, as nothing is changed by it.
        if (wanted.Count != 1 || part.Length < 4) return null;
        return Nearest(quote.Line, item, index => item.Lines[index].Contains(part, StringComparison.Ordinal)) is { } near ? new(item.Path, near + 1, part) : null;
    }

    private static CheckAnswer.Change? Find(RawAnswer.Change change, Item item)
    {
        // A server's line is ours, not one in its settings file.
        if (item.Server is not null) return null;
        var wanted = LinesOf(change.Find);
        if (wanted.Count == 0 || Nearest(change.Line, item, index => Stand(wanted, index, item.Lines)) is not { } start) return null;
        var end = start + wanted.Count;
        List<string> removed = [.. item.Lines.Skip(start).Take(wanted.Count)];
        var text = change.Replace.TrimEnd();
        IReadOnlyList<string> added = text.Length == 0 ? [] : TextLines.Of(text);
        if (!IsAllowed(removed, added)) return null;
        if (item.Asset == AssetKind.Skill && !IsDescription(removed, added, item.Lines.ElementAtOrDefault(end))) return null;
        return new(item.Path, start + 1, removed, added);
    }

    /// <summary>A few words of a line, and what they become.</summary>
    private sealed record Piece(string Path, int Line, string Text, int Start, int End, string Replace);

    /// <summary>The words have to be in the line exactly once, so that it is clear which ones are meant.</summary>
    private static Piece? PieceOf(RawAnswer.Change change, Item item)
    {
        if (item.Asset != AssetKind.Rules || LinesOf(change.Find).Count != 1) return null;
        var words = change.Find.Trim('\r', '\n');
        if (Nearest(change.Line, item, index => item.Lines[index].Contains(words, StringComparison.Ordinal)) is not { } found) return null;
        var line = item.Lines[found];
        if (line.Occurrences(words) != 1) return null;
        var start = line.At(words);
        return new(item.Path, found + 1, line, start, start + words.Length, change.Replace);
    }

    private static bool IsAllowed(IReadOnlyList<string> removed, IReadOnlyList<string> added) =>
        !removed.SequenceEqual(added) && !removed.Concat(added).Any(line => line.Contains(SecretRemover.Placeholder));

    /// <summary>The place nearest to `line` where this holds. Null when none is close, or two are equally near.</summary>
    private static int? Nearest(int line, Item item, Func<int, bool> holds)
    {
        for (var distance = 0; distance <= Slack; distance++)
        {
            List<int> hits = [.. new[] { line - 1 - distance, line - 1 + distance }.Distinct().Where(index => index >= 0 && index < item.Lines.Count && holds(index))];
            if (hits.Count > 0) return hits.Count == 1 ? hits[0] : null;
        }
        return null;
    }

    private static bool Stand(IReadOnlyList<string> wanted, int index, IReadOnlyList<string> lines)
    {
        for (var offset = 0; offset < wanted.Count; offset++) if ((lines.ElementAtOrDefault(index + offset) ?? "").Bare() != wanted[offset].Bare()) return false;
        return true;
    }

    /// <summary>Without the blank lines an AI likes to put around a copied block. Copies may lose the blanks around a line, but the words have to match exactly.</summary>
    private static List<string> LinesOf(string text)
    {
        List<string> lines = [.. TextLines.Of(text)];
        int first = lines.FindIndex(line => line.Bare().Length > 0), last = lines.FindLastIndex(line => line.Bare().Length > 0);
        return first < 0 ? [] : lines[first..(last + 1)];
    }

    /// <summary>
    /// An agent does not load a skill whose front matter it cannot read. So an edit may only put one sound
    /// description in the place of the whole old one, continued lines included.
    /// </summary>
    private static bool IsDescription(IReadOnlyList<string> removed, IReadOnlyList<string> added, string? next) =>
        removed[0].Starts("description:") && added.Count == 1
        && removed.Skip(1).All(line => line.Length == 0 || char.IsWhiteSpace(line[0])) && (next is null || !Continued().IsMatch(next))
        // In quotes, or plain without ": " and " #", which mean something else in YAML.
        && Description().IsMatch(added[0]);

    [GeneratedRegex(@"[\p{L}\p{N}]")]
    private static partial Regex LetterOrDigit();

    [GeneratedRegex(@"^\s+\S")]
    private static partial Regex Continued();

    [GeneratedRegex("""\Adescription: (?:"(?:[^"\\]|\\["\\])+"|'(?:[^']|'')+'|[^\s"'\[\]{}>|*&!%#`@,?:\-](?:(?!: | #).)*[^\s:])\z""")]
    private static partial Regex Description();
}
