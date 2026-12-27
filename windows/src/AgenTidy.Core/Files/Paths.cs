namespace AgenTidy.Core;

/// <summary>Works on the names of files. Never looks at the disk.</summary>
public static class Paths
{
    /// <summary>Windows doesn't tell upper from lower case in a path.</summary>
    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

    public static bool Same(string a, string b) => Comparer.Equals(a, b);

    /// <summary>True for the folder itself too.</summary>
    public static bool IsIn(string path, string folder) =>
        Same(path, folder) || path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Takes either kind of slash.</summary>
    public static string Join(string folder, string path) => path.Length == 0 ? folder : folder.TrimEnd('\\') + "\\" + path.Replace('/', '\\');

    public static string Name(string path) => Path.GetFileName(path.TrimEnd('\\', '/'));

    /// <summary>The folder it is in. The top of a drive is its own.</summary>
    public static string Parent(string path) => Path.GetDirectoryName(path.TrimEnd('\\')) ?? path;

    /// <summary>In small letters and without the dot. Empty for a name such as `.env`.</summary>
    public static string Extension(string path)
    {
        var name = Name(path);
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[(dot + 1)..].ToLowerInvariant() : "";
    }

    /// <summary>With backslashes and without "." and "..". Null when it can't be a path.</summary>
    public static string? Full(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            return full.Length > 3 ? full.TrimEnd('\\') : full;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return null;
        }
    }
}
