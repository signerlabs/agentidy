namespace AgenTidy.Core;

public abstract record FindingState
{
    private FindingState() { }

    public sealed record Open : FindingState;
    public sealed record Fixed(string OptionID) : FindingState;
    public sealed record Skipped : FindingState;

    public bool IsOpen => this is Open;
}
