namespace AgenTidy.Core;

public sealed partial record ContextEffect
{
    /// <summary>
    /// What changes to files did to what the agents read, from a count before and one after. Null when
    /// they were about something that isn't counted.
    /// </summary>
    public static ContextEffect? Of(IReadOnlyList<FileAction> actions, IReadOnlyList<LoadPiece> before, IReadOnlyList<LoadPiece> after, IReadOnlyList<HomeFolder> homes)
    {
        if (before.SequenceEqual(after))
        {
            List<string> touched = [.. actions.Select(action => action.Place).OfType<string>().SelectMany(place => homes.Select(home => home.Real(place)).Prepend(place))];
            var isCounted = before.Any(piece => new[] { piece.Place, piece.File }.Any(path => touched.Any(place => Paths.IsIn(path, place))));
            if (!isCounted) return null;
        }
        IReadOnlyList<ContextLoad> old = before.Loads(), now = after.Loads();
        List<ContextLoad> changes = [];
        foreach (var load in now.Concat(old.Where(one => !now.Any(other => other.Id == one.Id))))
        {
            var difference = (now.FirstOrDefault(one => one.Id == load.Id)?.Tokens ?? 0) - (old.FirstOrDefault(one => one.Id == load.Id)?.Tokens ?? 0);
            if (difference != 0) changes.Add(new(load.Tool, load.Scope, difference, true));
        }
        return new(changes, GainOf(before, after));
    }

    /// <summary>What an agent reads or finds afterwards and didn't before, in sentences.</summary>
    private static string? GainOf(IReadOnlyList<LoadPiece> before, IReadOnlyList<LoadPiece> after)
    {
        List<string> sentences = [];
        foreach (var tool in AITool.AllCases)
        {
            List<LoadPiece> old = [.. before.Where(piece => piece.Tool == tool)], now = [.. after.Where(piece => piece.Tool == tool)];
            bool Was(LoadPiece piece, bool? isCut = null) => old.Any(one =>
                (one.Kind == LoadPieceKind.Rules) == (piece.Kind == LoadPieceKind.Rules) && Paths.Same(one.File, piece.File) && (isCut is null || one.IsCut == isCut));
            List<LoadPiece> files = [.. now.Where(piece => piece.Kind == LoadPieceKind.Rules && !Was(piece))];
            List<LoadPiece> whole = [.. now.Where(piece => piece.Kind == LoadPieceKind.Rules && !piece.IsCut && Was(piece, true))];
            List<LoadPiece> skills = [.. now.Where(piece => piece.Kind != LoadPieceKind.Rules && !Was(piece))];
            if (files.Count > 0) sentences.Add($"{tool.Name} starts reading {Named(files, "more files")}.");
            if (whole.Count > 0) sentences.Add($"{tool.Name} reads all of {Named(whole, "files")}.");
            if (skills.Count > 0) sentences.Add($"{tool.Name} finds {Named(skills, "more skills")}.");
        }
        return sentences.Count == 0 ? null : string.Join(' ', sentences);
    }

    /// <summary>One or two by name, more as a number.</summary>
    private static string Named(IReadOnlyList<LoadPiece> pieces, string kind)
    {
        var names = pieces.Select(piece => piece.Name).Once();
        return names.Count > 2 ? $"{names.Count} {kind}" : string.Join(" and ", names);
    }
}
