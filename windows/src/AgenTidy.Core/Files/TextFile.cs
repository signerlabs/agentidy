using System.Text;

namespace AgenTidy.Core;

/// <summary>A text file as it is on disk: in UTF-8, or in UTF-16 the way older Windows programs save it.</summary>
public sealed class TextFile
{
    private static readonly Encoding[] marked =
    [
        new UTF8Encoding(true, true), new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true)
    ];
    private static readonly Encoding plain = new UTF8Encoding(false, true);

    private readonly Encoding encoding;

    public byte[] Data { get; }
    public string Text { get; }

    private TextFile(byte[] data, Encoding encoding)
    {
        this.encoding = encoding;
        Data = data;
        var mark = encoding.GetPreamble().Length;
        Text = encoding.GetString(data, mark, data.Length - mark);
    }

    /// <summary>Null when it can't be opened or isn't text.</summary>
    public static TextFile? Read(string url) => Files.Read(url) is { } data ? From(data) : null;

    /// <summary>Null when it isn't text.</summary>
    public static TextFile? From(byte[] data)
    {
        try
        {
            return new(data, marked.FirstOrDefault(encoding => data.AsSpan().StartsWith(encoding.GetPreamble())) ?? plain);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>In the same encoding, with the mark many Windows editors leave at the start.</summary>
    public byte[] With(string text) => [.. encoding.GetPreamble(), .. encoding.GetBytes(text)];
}
