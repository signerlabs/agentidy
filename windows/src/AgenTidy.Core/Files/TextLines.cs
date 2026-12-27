using System.Text;

namespace AgenTidy.Core;

/// <summary>A text as separate lines that keeps every line ending as it was.</summary>
public sealed class TextLines
{
    private readonly List<string> lines = [];
    /// <summary>The last line has none, so there is always one line more than there are endings in the file.</summary>
    private readonly List<string> endings = [];

    public TextLines(string text)
    {
        var start = 0;
        for (var newline = text.IndexOf('\n'); newline >= 0; newline = text.IndexOf('\n', start))
        {
            var end = newline > start && text[newline - 1] == '\r' ? newline - 1 : newline;
            lines.Add(text[start..end]);
            endings.Add(end == newline ? "\n" : "\r\n");
            start = newline + 1;
        }
        lines.Add(text[start..]);
        endings.Add("");
    }

    public IReadOnlyList<string> Lines => lines;

    public static IReadOnlyList<string> Of(string text) => new TextLines(text).lines;

    public string Text
    {
        get
        {
            var text = new StringBuilder();
            for (var index = 0; index < lines.Count; index++) text.Append(lines[index]).Append(endings[index]);
            return text.ToString();
        }
    }

    /// <summary>Makes all edits, or none when one of them no longer fits. Returns the edits that take them back.</summary>
    public IReadOnlyList<LineEdit>? Apply(IReadOnlyList<LineEdit> edits)
    {
        List<(int Index, LineEdit Edit)> placed = [];
        foreach (var edit in edits)
        {
            if (Position(edit) is not { } index) return null;
            placed.Add((index, edit));
        }
        placed = [.. placed.OrderBy(place => place.Index)];
        for (var index = 1; index < placed.Count; index++) if (placed[index - 1].Index + placed[index - 1].Edit.Removed.Count > placed[index].Index) return null;
        foreach (var (index, edit) in Enumerable.Reverse(placed)) Replace(edit.Removed.Count, index, edit.Added);

        List<LineEdit> undo = [];
        var shift = 0;
        foreach (var (index, edit) in placed)
        {
            undo.Add(LineEdit.In(lines, index + shift + 1, edit.Added, edit.Removed));
            shift += edit.Added.Count - edit.Removed.Count;
        }
        return undo;
    }

    /// <summary>Where the edit belongs now, or null when that isn't certain.</summary>
    private int? Position(LineEdit edit)
    {
        foreach (var (up, down) in new[] { (3, 3), (2, 2), (1, 1), (3, 0), (0, 3) })
        {
            List<string> above = [.. edit.Above.TakeLast(up)], below = [.. edit.Below.Take(down)], block = [.. above, .. edit.Removed, .. below];
            if (block.Count > lines.Count) continue;
            List<int> matches = [];
            for (var start = 0; start <= lines.Count - block.Count; start++)
            {
                var fits = true;
                for (var index = 0; index < block.Count && fits; index++) fits = lines[start + index] == block[index];
                if (fits) matches.Add(start + above.Count);
            }
            // The same words may stand elsewhere in the file. Blank lines around them don't tell the two apart.
            if (matches.Contains(edit.Line - 1)) return edit.Line - 1;
            if (above.Concat(below).All(line => line.IsBlank())) continue;
            if (matches.Count == 1) return matches[0];
            if (matches.Count > 1) return null;
        }
        return null;
    }

    private void Replace(int count, int index, IReadOnlyList<string> added)
    {
        var ending = endings.Find(one => one.Length > 0) ?? "\n";
        lines.RemoveRange(index, count);
        lines.InsertRange(index, added);
        endings.RemoveRange(index, count);
        endings.InsertRange(index, added.Select(_ => ending));
        if (lines.Count == 0)
        {
            lines.Add("");
            endings.Add("");
        }
        for (var at = 0; at < endings.Count - 1; at++) if (endings[at].Length == 0) endings[at] = ending;
        endings[^1] = "";
    }
}
