namespace AgenTidy.Core;

public enum LoadPieceKind { Rules, Listing, Skill }

/// <summary>One thing an agent reads: a rule file, the line a skill has in the agent's list, or the text of a skill.</summary>
/// <param name="Place">Where the agent comes across it: a rule file, or the folder of a skill.</param>
/// <param name="File">The file that is read in the end, wherever links lead.</param>
/// <param name="Name">What to call it in a sentence: where a rule file is, or the name of a skill.</param>
/// <param name="IsCut">True when the agent stops before the end of the file.</param>
public sealed record LoadPiece(AITool Tool, LoadPieceKind Kind, LoadScope Scope, string Place, string File, string Name, int Tokens, bool IsCut = false);

public static class LoadPieces
{
    /// <summary>Added up for each agent and each time it reads.</summary>
    public static IReadOnlyList<ContextLoad> Loads(this IEnumerable<LoadPiece> pieces) =>
        pieces.Where(piece => piece.Tokens > 0)
            .Aggregate((IReadOnlyList<ContextLoad>)[], (loads, piece) => loads.Applying([new(piece.Tool, piece.Scope, piece.Tokens, true)]));
}
