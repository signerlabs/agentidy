using System.Globalization;

namespace AgenTidy.Core;

/// <summary>
/// How an AI is asked to check a setup, what the vendors say about it, and what they changed lately.
/// Comes with the app, and is replaced when AgenTidy's server has something newer.
/// </summary>
/// <param name="Version">Sorts by date: later ones are larger.</param>
/// <param name="Models">One per provider.</param>
/// <param name="Check">Finds problems.</param>
/// <param name="Review">Goes over what was found.</param>
public sealed record Guidance(
    string Version, IReadOnlyDictionary<string, string> Models, Guidance.Question Check, Guidance.Question Review,
    IReadOnlyList<Guidance.Statement> Statements, IReadOnlyList<Guidance.News> AllNews)
{
    /// <summary>Something a vendor says on its own pages.</summary>
    public sealed record Statement(string Id, string Title, Uri Url, string Says);

    /// <summary>How to ask, and what the answer has to look like.</summary>
    public sealed record Question(string Instructions, JsonTable Schema);

    /// <param name="Date">Year, month and day.</param>
    public sealed record News(string Id, string Date, ToolSet Agents, string Title, string Summary, Uri Url)
    {
        public DateTimeOffset? Day => DateTimeOffset.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var day) ? day : null;
    }

    /// <summary>Null when it isn't guidance this version understands.</summary>
    public static Guidance? Read(byte[] data)
    {
        if (Json.Table(data) is not { } all) return null;
        try
        {
            var check = all.Need<JsonTable>("check");
            var review = check.Need<JsonTable>("review");
            return new(
                all.Need<string>("version"),
                all.Need<JsonTable>("models").ToDictionary(pair => pair.Key, pair => pair.Value as string ?? throw new FormatException()),
                new(check.Need<string>("instructions"), all.Need<JsonTable>("schema")),
                new(review.Need<string>("instructions"), review.Need<JsonTable>("schema")),
                [.. all.NeedList<JsonTable>("guidance").Select(one => new Statement(one.Need<string>("id"), one.Need<string>("title"), new(one.Need<string>("url")), one.Need<string>("says")))],
                [.. all.NeedList<JsonTable>("news").Select(ReadNews).OrderByDescending(one => one.Date, StringComparer.Ordinal)]);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static News ReadNews(JsonTable one) => new(
        one.Need<string>("id"), one.Need<string>("date"), ToolSet.Of(one.NeedList<string>("agents").Select(name => AITool.FromRawValue(name) ?? throw new FormatException())),
        one.Need<string>("title"), one.Need<string>("summary"), new(one.Need<string>("url")));
}
