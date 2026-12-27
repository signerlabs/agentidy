namespace AgenTidy.Core;

/// <summary>Which problems the review list shows.</summary>
public abstract record CheckupTab
{
    private CheckupTab() { }

    public sealed record All : CheckupTab;
    public sealed record Group(FindingGroup Value) : CheckupTab;
}
