using System.Globalization;

namespace AgenTidy.Core;

/// <summary>One change AgenTidy made, with everything needed to take it back.</summary>
/// <param name="FindingID">The problem this solved, or one of the two below.</param>
/// <param name="NewFolders">Folders that had to be made for this, topmost first.</param>
public sealed record SavedChange(Guid Id, DateTimeOffset Date, string Title, string FindingID, IReadOnlyList<SavedChange.Step> Steps, IReadOnlyList<string> NewFolders, bool IsUndone = false)
{
    public const string FirstSetup = "first-setup";
    public const string Restore = "restore";

    /// <summary>What the change did to what the agents read, counted once it was made. Null where that isn't known.</summary>
    public ContextEffect? Effect { get; init; }
    /// <summary>The same as it was worked out before the change, and shown to the user.</summary>
    public ContextEffect? Planned { get; init; }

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

    public string Text
    {
        get
        {
            var table = new JsonTable
            {
                ["id"] = Id.ToString(), ["date"] = Date.ToString("O", CultureInfo.InvariantCulture), ["title"] = Title, ["findingID"] = FindingID, ["isUndone"] = IsUndone,
                ["newFolders"] = Texts(NewFolders), ["steps"] = new JsonList(Steps.Select(Table))
            };
            if (Effect is not null) table["effect"] = Table(Effect);
            if (Planned is not null) table["planned"] = Table(Planned);
            return Json.Write(table);
        }
    }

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

    private static JsonTable Table(ContextEffect effect)
    {
        var table = new JsonTable { ["changes"] = new JsonList(effect.Changes.Select(Table)) };
        if (effect.Gain is not null) table["gain"] = effect.Gain;
        if (effect.Note is not null) table["note"] = effect.Note;
        return table;
    }

    /// <summary>Such as `{"tool": "claude", "scope": "project", "project": "shop", "tokens": -34, "isEstimate": true}`.</summary>
    private static JsonTable Table(ContextLoad load)
    {
        var table = new JsonTable
        {
            ["tool"] = load.Tool.RawValue, ["scope"] = load.Scope switch { LoadScope.Project => "project", LoadScope.WhenUsed => "whenUsed", _ => "always" },
            ["tokens"] = load.Tokens, ["isEstimate"] = load.IsEstimate
        };
        if (load.Scope is LoadScope.Project project) table["project"] = project.Name;
        return table;
    }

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
                table.NeedList<string>("newFolders"), table.Need<bool>("isUndone"))
            {
                Effect = ReadEffect(table.May<JsonTable>("effect")), Planned = ReadEffect(table.May<JsonTable>("planned"))
            };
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

    private static ContextEffect? ReadEffect(JsonTable? table) =>
        table is null ? null : new([.. table.NeedList<JsonTable>("changes").Select(ReadLoad)], table.May<string>("gain"), table.May<string>("note"));

    private static ContextLoad ReadLoad(JsonTable table)
    {
        LoadScope scope = table.Need<string>("scope") switch
        {
            "project" => new LoadScope.Project(table.Need<string>("project")),
            "whenUsed" => new LoadScope.WhenUsed(),
            _ => new LoadScope.Always()
        };
        return new(AITool.FromRawValue(table.Need<string>("tool")) ?? throw new FormatException("tool"), scope, table.NeedWhole("tokens"), table.Flag("isEstimate") ?? false);
    }

    private static LineEdit ReadEdit(JsonTable table) =>
        new(table.NeedWhole("line"), table.NeedList<string>("removed"), table.NeedList<string>("added"), table.NeedList<string>("above"), table.NeedList<string>("below"));
}
