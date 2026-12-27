using System.Text;

namespace AgenTidy.Core;

/// <summary>What AgenTidy remembers from one start to the next. The daily check may write here while the app is open.</summary>
public sealed class SettingsFile(string url)
{
    private readonly Lock gate = new();
    private JsonTable values = [];
    private (DateTime Changed, long Size) seen;

    public string? Text(string key) => Read(table => table.Text(key));

    /// <summary>Null when nothing was ever saved.</summary>
    public IReadOnlyList<string>? Texts(string key) => Read(table => table.List(key) is null ? null : table.Texts(key));

    public bool? Flag(string key) => Read(table => table.Flag(key));

    public void Set(string key, string? value) => Write(key, value);

    public void Set(string key, IEnumerable<string>? value) => Write(key, value is null ? null : new JsonList(value));

    public void Set(string key, bool value) => Write(key, value);

    private T Read<T>(Func<JsonTable, T> look)
    {
        lock (gate)
        {
            Refresh();
            return look(values);
        }
    }

    private void Write(string key, object? value)
    {
        lock (gate)
        {
            // Another AgenTidy may be about to do the same.
            using var turn = new Mutex(false, @"Local\AgenTidy settings");
            var isMine = false;
            try
            {
                try
                {
                    isMine = turn.WaitOne(TimeSpan.FromSeconds(2));
                }
                catch (AbandonedMutexException)
                {
                    isMine = true;
                }
                Refresh();
                if (value is null) values.Remove(key); else values[key] = value;
                Files.WriteWhole(url, Encoding.UTF8.GetBytes(JsonText.Write(values) + "\n"));
                seen = Stamp();
            }
            catch (Exception error) when (Files.IsExpected(error))
            {
                // It still holds until the app is closed.
            }
            finally
            {
                if (isMine) turn.ReleaseMutex();
            }
        }
    }

    private (DateTime, long) Stamp()
    {
        var file = new FileInfo(url);
        return file.Exists ? (file.LastWriteTimeUtc, file.Length) : default;
    }

    private void Refresh()
    {
        var now = Stamp();
        if (now == seen || now == default) return;
        if (Files.Read(url) is not { } data) return;
        values = Json.Table(data) ?? values;
        seen = now;
    }
}
