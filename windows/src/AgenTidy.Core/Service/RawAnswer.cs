namespace AgenTidy.Core;

/// <summary>What an AI answers, before anything in it has been checked. Numbers stand for the parts of the message.</summary>
public sealed record RawAnswer(IReadOnlyList<RawAnswer.Problem> Findings)
{
    public sealed record Problem(string Kind, string Title, string Why, string? Guidance, IReadOnlyList<Quote> Evidence, IReadOnlyList<Option> Options);
    public sealed record Quote(int File, int Line, string Text);
    public sealed record Change(int File, int Line, string Find, string Replace);
    public sealed record Option(string Title, IReadOnlyList<Change> Changes, IReadOnlyList<int> SetAside, IReadOnlyList<int> TurnOff);

    /// <exception cref="FormatException">Something is missing or isn't what was asked for.</exception>
    public static RawAnswer Read(JsonTable table) => new([.. table.NeedList<JsonTable>("findings").Select(one => new Problem(
        one.Need<string>("kind"), one.Need<string>("title"), one.Need<string>("why"), one.May<string>("guidance"),
        [.. one.NeedList<JsonTable>("evidence").Select(quote => new Quote(quote.NeedWhole("file"), quote.NeedWhole("line"), quote.Need<string>("quote")))],
        [.. one.NeedList<JsonTable>("options").Select(option => new Option(option.Need<string>("title"), ReadChanges(option), option.NeedWholes("setAside"), option.NeedWholes("turnOff")))]))]);

    internal static IReadOnlyList<Change> ReadChanges(JsonTable table) =>
        [.. table.NeedList<JsonTable>("changes").Select(change => new Change(change.NeedWhole("file"), change.NeedWhole("line"), change.Need<string>("find"), change.Need<string>("replace")))];
}
