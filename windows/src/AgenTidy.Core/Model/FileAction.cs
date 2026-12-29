namespace AgenTidy.Core;

/// <summary>What a fix does to this PC once the user agrees.</summary>
public abstract record FileAction
{
    private FileAction() { }

    public sealed record Edit(string Url, IReadOnlyList<LineEdit> Edits) : FileAction;
    public sealed record Create(string Url, string Text) : FileAction;
    /// <summary>A new file that may not be text, such as a script or picture that belongs to a skill.</summary>
    public sealed record CreateFile(string Url, byte[] Data) : FileAction;
    /// <summary>Puts something else in the place of a whole file.</summary>
    public sealed record ReplaceFile(string Url, byte[] Data) : FileAction;
    public sealed record AddLink(string Url, string To) : FileAction;
    public sealed record RemoveLink(string Url, string To) : FileAction;
    /// <summary>Moves a file or a folder into the history, where Undo finds it again.</summary>
    public sealed record SetAside(string Url) : FileAction;
    /// <summary>Adds a variable for this user, as in System Properties. Never replaces one.</summary>
    public sealed record SetVariable(string Name, string Value) : FileAction;

    /// <summary>The file, folder or link it is about. Null for a variable.</summary>
    public string? Place => this switch
    {
        Edit one => one.Url, Create one => one.Url, CreateFile one => one.Url, ReplaceFile one => one.Url,
        AddLink one => one.Url, RemoveLink one => one.Url, SetAside one => one.Url, _ => null
    };
}
