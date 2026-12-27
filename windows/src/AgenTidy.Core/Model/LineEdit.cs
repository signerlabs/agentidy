namespace AgenTidy.Core;

/// <summary>
/// Lines of a text file that make way for others. Remembers the lines around them, so the place can
/// be found again after the file has changed elsewhere, and is left alone when it can't.
/// </summary>
/// <param name="Line">Number of the first line, counted from 1, in the text the edit was made for.</param>
/// <param name="Above">Up to three lines.</param>
/// <param name="Below">Up to three lines.</param>
public sealed record LineEdit(int Line, IReadOnlyList<string> Removed, IReadOnlyList<string> Added, IReadOnlyList<string> Above, IReadOnlyList<string> Below)
{
    public static LineEdit In(IReadOnlyList<string> lines, int line, IReadOnlyList<string> removed, IReadOnlyList<string> added)
    {
        int start = Math.Min(Math.Max(line - 1, 0), lines.Count), end = Math.Min(start + removed.Count, lines.Count);
        return new(line, removed, added, [.. lines.Take(start).TakeLast(3)], [.. lines.Skip(end).Take(3)]);
    }

    /// <summary>What turns one text into the other, piece by piece.</summary>
    public static IReadOnlyList<LineEdit> Edits(IReadOnlyList<string> old, IReadOnlyList<string> @new)
    {
        // What both have at the start and the end needs no comparing.
        int top = 0, bottom = 0, shorter = Math.Min(old.Count, @new.Count);
        while (top < shorter && old[top] == @new[top]) top++;
        while (bottom < shorter - top && old[old.Count - 1 - bottom] == @new[@new.Count - 1 - bottom]) bottom++;
        int height = old.Count - top - bottom, width = @new.Count - top - bottom;
        // Comparing every line with every other would take too much memory.
        if ((long)height * width > 4_000_000) return [In(old, top + 1, [.. old.Skip(top).Take(height)], [.. @new.Skip(top).Take(width)])];
        // The longest run of lines both have in common, from here to the end.
        var common = new int[height + 1, width + 1];
        for (var i = height - 1; i >= 0; i--)
        {
            for (var j = width - 1; j >= 0; j--)
            {
                common[i, j] = old[top + i] == @new[top + j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        List<LineEdit> edits = [];
        int here = 0, there = 0;
        while (here < height || there < width)
        {
            int start = here, newStart = there;
            while ((here < height || there < width) && !(here < height && there < width && old[top + here] == @new[top + there]))
            {
                if (here < height && (there == width || common[here + 1, there] >= common[here, there + 1])) here++; else there++;
            }
            if (here > start || there > newStart)
            {
                edits.Add(In(old, top + start + 1, [.. old.Skip(top + start).Take(here - start)], [.. @new.Skip(top + newStart).Take(there - newStart)]));
            }
            else
            {
                here++;
                there++;
            }
        }
        return edits;
    }

    public bool Equals(LineEdit? other) =>
        other is not null && Line == other.Line && Removed.SequenceEqual(other.Removed) && Added.SequenceEqual(other.Added)
        && Above.SequenceEqual(other.Above) && Below.SequenceEqual(other.Below);

    public override int GetHashCode() => HashCode.Combine(Line, Removed.Count, Added.Count);
}
