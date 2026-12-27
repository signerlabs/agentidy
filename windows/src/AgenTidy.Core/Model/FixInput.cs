namespace AgenTidy.Core;

/// <summary>A key or password the user types in for a fix. Until then a mark holds its place in the changes.</summary>
/// <param name="Name">What it is called in the settings, such as NOTION_TOKEN.</param>
public sealed record FixInput(string Name)
{
    /// <summary>Never appears in a real file. Stands inside quotes: single ones in a `.env` file, double ones in JSON and TOML.</summary>
    public const string Mark = "\uE000value\uE000";

    public FileAction Fill(FileAction action, string value)
    {
        value = value.Trim();
        string Filled(string text, string url)
        {
            var isSettings = Paths.Extension(url) is "json" or "toml";
            return text.Replace(Mark, isSettings ? value.Replace("\\", "\\\\").Replace("\"", "\\\"") : value.Replace("'", "'\\''"));
        }
        return action switch
        {
            FileAction.Edit edit => edit with { Edits = [.. edit.Edits.Select(line => line with { Added = [.. line.Added.Select(text => Filled(text, edit.Url))] })] },
            FileAction.Create create => create with { Text = Filled(create.Text, create.Url) },
            _ => action
        };
    }
}
