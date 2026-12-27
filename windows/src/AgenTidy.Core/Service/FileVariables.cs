using System.Text;

namespace AgenTidy.Core;

/// <summary>Stands in for the user's variables when AgenTidy looks at another home folder.</summary>
public sealed class FileVariables(string url) : IVariables
{
    private JsonTable Values => Files.Read(url) is { } data ? Json.Table(data) ?? [] : [];

    public IReadOnlySet<string> Names => Values.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

    public string? Own(string name) => Values.FirstOrDefault(pair => pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value as string;

    public void Set(string name, string value)
    {
        var values = Values;
        values[name] = value;
        Files.WriteWhole(url, Encoding.UTF8.GetBytes(Json.Write(values)));
    }

    public void Remove(string name)
    {
        var values = Values;
        values.Remove(name);
        Files.WriteWhole(url, Encoding.UTF8.GetBytes(Json.Write(values)));
    }
}
