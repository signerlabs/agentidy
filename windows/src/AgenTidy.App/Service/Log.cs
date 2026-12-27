using System.Runtime.InteropServices;

namespace AgenTidy.App;

/// A few lines about what went wrong, in the app's data folder. Never what is in the user's files.
public static class Log
{
    private const int MostBytes = 512 * 1024;
    private static readonly Lock gate = new();
    private static string? file;

    public static void Open(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, "agentidy.log");
            // One older log is enough to look back.
            if (File.Exists(file) && new FileInfo(file).Length > MostBytes) File.Move(file, Path.Combine(folder, "agentidy-old.log"), overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { file = null; }
    }

    public static void Write(string line)
    {
        lock (gate)
        {
            try { if (file is not null) File.AppendAllText(file, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} {line}{Environment.NewLine}"); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    /// True for a slip in one place. The app goes on, and that one click did nothing.
    public static bool CanGoOnAfter(Exception error)
    {
        var goesOn = error is not (OutOfMemoryException or AccessViolationException or SEHException or TypeLoadException or BadImageFormatException);
        Write($"{(goesOn ? "error" : "fatal")}: {error}");
        return goesOn;
    }
}
