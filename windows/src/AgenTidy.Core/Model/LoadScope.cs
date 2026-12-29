namespace AgenTidy.Core;

/// <summary>When an agent reads something.</summary>
public abstract record LoadScope
{
    private LoadScope() { }

    /// <summary>With every request, in whatever folder the agent works.</summary>
    public sealed record Always : LoadScope;
    /// <summary>With every request while the agent works in this project, on top of what it always reads.</summary>
    public sealed record Project(string Name) : LoadScope;
    /// <summary>Only once the agent uses it, like the text of a skill.</summary>
    public sealed record WhenUsed : LoadScope;

    public string Title => this switch
    {
        Project project => $"In {project.Name}",
        WhenUsed => "Only when used",
        _ => "Every request"
    };
}
