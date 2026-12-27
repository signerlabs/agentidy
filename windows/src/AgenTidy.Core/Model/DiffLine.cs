namespace AgenTidy.Core;

public enum DiffLineKind { Context, Removed, Added }

public sealed record DiffLine(int Id, DiffLineKind Kind, string Text)
{
    /// <summary>Builds diff lines from text where each line starts with "-", "+" or a space.</summary>
    public static IReadOnlyList<DiffLine> Parse(string text) =>
        [.. text.ReplaceLineEndings("\n").Split('\n').Select((line, index) => new DiffLine(
            index,
            line.FirstOrDefault() switch { '-' => DiffLineKind.Removed, '+' => DiffLineKind.Added, _ => DiffLineKind.Context },
            line.Length == 0 ? "" : line[1..]))];
}
