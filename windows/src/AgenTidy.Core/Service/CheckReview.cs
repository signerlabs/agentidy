namespace AgenTidy.Core;

/// <summary>
/// The second question of a check: a verdict on everything that was found, so that what does not hold
/// is left out and a bad fix gets a better one.
/// </summary>
public sealed class CheckReview(IReadOnlyList<CheckAnswer.Problem> problems, CheckPart part, IReadOnlyList<Guidance.Statement> statements)
{
    /// <summary>What an AI answers.</summary>
    /// <param name="LeaveOut">Why not to show it.</param>
    /// <param name="SameAs">The number of an earlier finding about the same issue.</param>
    /// <param name="Options">The numbers of the sound options, the best one first.</param>
    public sealed record Verdict(int Finding, string? LeaveOut, int? SameAs, IReadOnlyList<int> Options, Fix? Fix, int Worth);

    public sealed record Fix(string Title, IReadOnlyList<RawAnswer.Change> Changes);

    /// <summary>A finding that passed, and how much it matters: 1 is only tidying up.</summary>
    public sealed record Passed(CheckAnswer.Problem Problem, int Worth);

    /// <exception cref="FormatException"/>
    public static IReadOnlyList<Verdict> Read(JsonTable table) => [.. table.NeedList<JsonTable>("verdicts").Select(one => new Verdict(
        one.NeedWhole("finding"), one.May<string>("leave_out"), one.Value("same_as") is null ? null : one.NeedWhole("same_as"), one.NeedWholes("options"),
        one.May<JsonTable>("fix") is { } fix ? new(fix.Need<string>("title"), RawAnswer.ReadChanges(fix)) : null, one.NeedWhole("worth")))];

    // MARK: Asking

    /// <summary>The findings with their edits as they would be made, then every file and skill they touch.</summary>
    public string Message(string? marker = null)
    {
        marker ??= CheckPart.NewMarker();
        var shown = problems.Select((problem, index) => string.Join('\n', (IEnumerable<string>)
        [
            $"<finding {marker} number=\"{index + 1}\" kind=\"{problem.Kind}\">", problem.Title, problem.Why,
            .. problem.Source is { } source ? statements.Where(statement => statement.Url == source.Url).Select(statement => $"Vendor: {statement.Says}") : [],
            .. problem.Evidence.Select(quote => $"Quotes {Place(quote.Path, quote.Line)}: {quote.Text}"),
            .. problem.Options.Select((option, number) => $"Option {number + 1}: {option.Title}\n{EditsOf(option)}"),
            $"</finding {marker}>"
        ]));
        var touched = problems.SelectMany(problem => problem.Evidence.Select(quote => quote.Path).Concat(problem.Options.SelectMany(option => option.Changes.Select(change => change.Path)))).ToHashSet();
        // Personal rules hold everywhere, so they may settle anything.
        var documents = part.Files.Concat(part.Skills).Select((document, index) => (document, index)).Where(one => touched.Contains(one.document.Path) || one.document.Path.Starts(@"~\.")).Select(one =>
            $"<file {marker} number=\"{one.index + 1}\" path=\"{one.document.Path}\" read_by=\"{one.document.Readers}\">\n{CheckPart.Numbered(TextLines.Of(one.document.Content))}\n</file {marker}>");
        var servers = string.Join('\n', part.Servers.Select(server => $"{server.Agent.Name}, {server.Path}: {CheckInput.Line(server)}"));
        return string.Join("\n\n", (IEnumerable<string>)
        [
            $"Review {(problems.Count == 1 ? "this finding" : $"these {problems.Count} findings")}.", .. shown, .. documents,
            .. servers.Length == 0 ? (string[])[] : [$"<servers {marker}>\n{servers}\n</servers {marker}>"]
        ]);
    }

    private static string Place(string path, int? line) => line is null ? path : $"{path}:{line}";

    private static string EditsOf(CheckAnswer.Option option) => string.Join('\n', option.Changes
        .Select(change => string.Join('\n', change.Removed.Select(line => $"- {line}").Concat(change.Added.Select(line => $"+ {line}")).Prepend(Place(change.Path, change.Line))))
        .Concat(option.SetAside.Select(path => $"takes out {path}")).Concat(option.TurnOff.Select(server => $"turns off {server.Name} in {server.Path}")));

    // MARK: Reading

    /// <summary>What is left of the part.</summary>
    public IReadOnlyList<Passed> Apply(IReadOnlyList<Verdict> verdicts)
    {
        var checker = new AnswerChecker(part, statements);
        List<(List<CheckAnswer.Problem> Problems, int Worth)> groups = [];
        // Which group a finding went into, by its number.
        Dictionary<int, int> places = [];
        foreach (var verdict in verdicts)
        {
            if (verdict.Finding < 1 || verdict.Finding > problems.Count || verdict.LeaveOut is not null || places.ContainsKey(verdict.Finding)) continue;
            var problem = problems[verdict.Finding - 1];
            List<CheckAnswer.Option> kept = [.. verdict.Options.Where(number => number > 0 && number <= problem.Options.Count).Select(number => problem.Options[number - 1]).DistinctBy(option => option.Id)];
            if (kept.Count == 0 && verdict.Fix is { } fix && checker.Check(fix, problem.Kind) is { } better) kept.Add(better);
            if (kept.Count == 0) continue;
            problem = problem with { Options = kept };
            if (verdict.SameAs is { } same && places.TryGetValue(same, out var place))
            {
                groups[place].Problems.Add(problem);
                groups[place] = (groups[place].Problems, Math.Max(groups[place].Worth, verdict.Worth));
                places[verdict.Finding] = place;
            }
            else
            {
                places[verdict.Finding] = groups.Count;
                groups.Add(([problem], verdict.Worth));
            }
        }
        return [.. groups.Select(group => new Passed(Join(group.Problems[0], group.Problems.Skip(1)), group.Worth))];
    }

    // MARK: Putting the parts together

    private const int MostShown = 15;
    /// <summary>Tidying up only fills a short list. It never makes a long one longer.</summary>
    private const int MostWithTidying = 10;

    /// <summary>The most useful first.</summary>
    public static IReadOnlyList<CheckAnswer.Problem> Gather(IEnumerable<IReadOnlyList<Passed>> parts)
    {
        List<Passed> all = [];
        foreach (var passed in parts.SelectMany(part => part))
        {
            // Projects are checked apart, so a dead pointer they have in common is found once for each.
            var same = passed.Problem.Kind != "unclear" ? -1 : all.FindIndex(other => other.Problem.Kind == "unclear" && SharesLine(other.Problem, passed.Problem));
            if (same >= 0) all[same] = new(Join(all[same].Problem, [passed.Problem]), Math.Max(all[same].Worth, passed.Worth)); else all.Add(passed);
        }
        // Of two that matter equally, what misleads comes before what is only written twice.
        List<Passed> order = [.. all.OrderByDescending(passed => passed.Worth).ThenBy(passed => passed.Problem.Kind is "duplicate" or "overlap" ? 1 : 0)];
        // Fixes are made one after the other, and the second one for a line would no longer find it. It comes up again next time.
        var apart = order.Where((passed, index) => !order.Take(index).Any(earlier => Overlaps(earlier.Problem.Options[0], passed.Problem.Options[0])));
        return
        [
            .. apart.Where((passed, index) => index < (passed.Worth > 1 ? MostShown : MostWithTidying)).Select((passed, index) => passed.Problem with
            {
                Id = $"ai-{index + 1}", Options = [.. passed.Problem.Options.Select((option, number) => option with { Id = $"option-{number + 1}" })]
            })
        ];
    }

    private static bool SharesLine(CheckAnswer.Problem a, CheckAnswer.Problem b) =>
        a.Evidence.Any(quote => quote.Line is not null && b.Evidence.Any(other => other.Path == quote.Path && other.Line == quote.Line));

    private static bool Overlaps(CheckAnswer.Option a, CheckAnswer.Option b) => a.Changes.Any(change => b.Changes.Any(other => other.Overlaps(change)));

    /// <summary>The same fix for the same issue in several places becomes one. Where the user has to choose, the first finding stands alone.</summary>
    private static CheckAnswer.Problem Join(CheckAnswer.Problem first, IEnumerable<CheckAnswer.Problem> others)
    {
        if (first.Options.Count != 1) return first;
        var joined = first;
        foreach (var other in others)
        {
            if (other.Options.Count != 1 || Overlaps(joined.Options[0], other.Options[0])) continue;
            CheckAnswer.Option own = joined.Options[0], fix = other.Options[0];
            joined = joined with
            {
                Options = [own with
                {
                    Changes = [.. own.Changes, .. fix.Changes.Select(change => SameWords(own.Changes, change))],
                    SetAside = [.. own.SetAside.Union(fix.SetAside)],
                    TurnOff = [.. own.TurnOff.Union(fix.TurnOff)]
                }],
                Evidence = [.. joined.Evidence, .. other.Evidence.Where(quote => !joined.Evidence.Any(known => known.Path == quote.Path && known.Line == quote.Line))],
                Agents = joined.Agents.With(other.Agents)
            };
        }
        return joined;
    }

    /// <summary>Where the same words stand in another file, they get the same new words, so that a rule does not end up in several versions.</summary>
    private static CheckAnswer.Change SameWords(IReadOnlyList<CheckAnswer.Change> done, CheckAnswer.Change change)
    {
        if (change.Removed is not [var line]) return change;
        foreach (var one in done)
        {
            if (one.Removed is not [var before] || one.Added is not [var after]) continue;
            int shorter = Math.Min(before.Length, after.Length), start = 0, end = 0;
            while (start < shorter && before[start] == after[start]) start++;
            while (end < shorter - start && before[^(end + 1)] == after[^(end + 1)]) end++;
            // A few words around it, so that they are surely the same.
            var from = Math.Max(0, start - 8);
            var old = before[from..^end];
            if (old.Length < 12 || line.Occurrences(old) != 1) continue;
            return change with { Added = [line.Replace(old, after[from..^end], StringComparison.Ordinal)] };
        }
        return change;
    }
}
