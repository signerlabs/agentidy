using System.Globalization;

namespace AgenTidy.Core;

/// <summary>One change AgenTidy made, with everything needed to take it back.</summary>
/// <param name="FindingID">The problem this solved, or one of the two below.</param>
/// <param name="NewFolders">Folders that had to be made for this, topmost first.</param>
public sealed record SavedChange(Guid Id, DateTimeOffset Date, string Title, string FindingID, IReadOnlyList<SavedChange.Step> Steps, IReadOnlyList<string> NewFolders, bool IsUndone = false)
{
    public const string FirstSetup = "first-setup";
    public const string Restore = "restore";

    public abstract record Step(string Url)
    {
        /// <summary>`Original` names the copy kept next to this record. `Result` is a hash of what was written.</summary>
        public sealed record Edited(string Url, string? Original, string Result, IReadOnlyList<LineEdit> Undo) : Step(Url);
        public sealed record Created(string Url, string Result) : Step(Url);
        /// <summary>Like `Edited`, but for the whole file.</summary>
        public sealed record Replaced(string Url, string Original, string Result) : Step(Url);
        public sealed record Linked(string Url, string To) : Step(Url);
        /// <summary>The link itself is kept next to this record under `Name`, as making it again may not be allowed.</summary>
        public sealed record Unlinked(string Url, string To, string Name) : Step(Url);
        /// <summary>Kept next to this record under `Name`.</summary>
        public sealed record SetAside(string Url, string Name) : Step(Url);
        /// <summary>A variable of this user. `Result` is a hash of its value.</summary>
        public sealed record VariableSet(string Name, string Result) : Step("");

        /// <summary>What the history says about it.</summary>
        public string Shown(HomeFolder home) => this is VariableSet variable ? $"{variable.Name} in {FileChange.Variables.ToLowerInvariant()}" : home.ShortPath(Url);
    }

    // MARK: On disk

    public string Text => Json.Write(new JsonTable
    {
        ["id"] = Id.ToString(), ["date"] = Date.ToString("O", CultureInfo.InvariantCulture), ["title"] = Title, ["findingID"] = FindingID, ["isUndone"] = IsUndone,
        ["newFolders"] = Texts(NewFolders), ["steps"] = new JsonList(Steps.Select(Table))
    });

    private static JsonTable Table(Step step) => step switch
    {
        Step.Edited one => new() { ["kind"] = "edited", ["url"] = one.Url, ["original"] = one.Original, ["result"] = one.Result, ["undo"] = new JsonList(one.Undo.Select(Table)) },
        Step.Created one => new() { ["kind"] = "created", ["url"] = one.Url, ["result"] = one.Result },
        Step.Replaced one => new() { ["kind"] = "replaced", ["url"] = one.Url, ["original"] = one.Original, ["result"] = one.Result },
        Step.Linked one => new() { ["kind"] = "linked", ["url"] = one.Url, ["to"] = one.To },
        Step.Unlinked one => new() { ["kind"] = "unlinked", ["url"] = one.Url, ["to"] = one.To, ["name"] = one.Name },
        Step.SetAside one => new() { ["kind"] = "setAside", ["url"] = one.Url, ["name"] = one.Name },
        Step.VariableSet one => new() { ["kind"] = "variable", ["name"] = one.Name, ["result"] = one.Result },
        _ => throw new ArgumentOutOfRangeException(nameof(step))
    };

    private static JsonTable Table(LineEdit edit) =>
        new() { ["line"] = edit.Line, ["removed"] = Texts(edit.Removed), ["added"] = Texts(edit.Added), ["above"] = Texts(edit.Above), ["below"] = Texts(edit.Below) };

    private static JsonList Texts(IEnumerable<string> texts) => new(texts);

    /// <summary>Null for a record this version can't read.</summary>
    public static SavedChange? Read(string text)
    {
        if (Json.Table(text) is not { } table) return null;
        try
        {
            return new(
                Guid.Parse(table.Need<string>("id")), DateTimeOffset.Parse(table.Need<string>("date"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                table.Need<string>("title"), table.Need<string>("findingID"), [.. table.NeedList<JsonTable>("steps").Select(ReadStep)],
                table.NeedList<string>("newFolders"), table.Need<bool>("isUndone"));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static Step ReadStep(JsonTable table)
    {
        string Text(string key) => table.Need<string>(key);
        return Text("kind") switch
        {
            "edited" => new Step.Edited(Text("url"), table.May<string>("original"), Text("result"), [.. table.NeedList<JsonTable>("undo").Select(ReadEdit)]),
            "created" => new Step.Created(Text("url"), Text("result")),
            "replaced" => new Step.Replaced(Text("url"), Text("original"), Text("result")),
            "linked" => new Step.Linked(Text("url"), Text("to")),
            "unlinked" => new Step.Unlinked(Text("url"), Text("to"), Text("name")),
            "setAside" => new Step.SetAside(Text("url"), Text("name")),
            "variable" => new Step.VariableSet(Text("name"), Text("result")),
            _ => throw new FormatException()
        };
    }

    private static LineEdit ReadEdit(JsonTable table) =>
        new(table.NeedWhole("line"), table.NeedList<string>("removed"), table.NeedList<string>("added"), table.NeedList<string>("above"), table.NeedList<string>("below"));
}
