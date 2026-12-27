using System.Collections;
using System.Runtime.CompilerServices;

namespace AgenTidy.Core;

/// <summary>Some of the agents, always in the same order. Two sets with the same ones are equal.</summary>
[CollectionBuilder(typeof(ToolSet), nameof(Of))]
public readonly record struct ToolSet : IReadOnlyCollection<AITool>
{
    private readonly int bits;

    private ToolSet(int bits) => this.bits = bits;

    public static ToolSet Of(ReadOnlySpan<AITool> tools)
    {
        var bits = 0;
        foreach (var tool in tools) bits |= 1 << (int)tool;
        return new(bits);
    }

    public static ToolSet Of(IEnumerable<AITool> tools) => Of([.. tools]);

    public int Count => int.PopCount(bits);
    public bool IsEmpty => bits == 0;
    /// <summary>The only one, for the icon next to a quote. Null when there are several.</summary>
    public AITool? Only => Count == 1 ? this.First() : null;

    public bool Contains(AITool tool) => (bits & 1 << (int)tool) != 0;
    public ToolSet With(ToolSet other) => new(bits | other.bits);
    public ToolSet Without(ToolSet other) => new(bits & ~other.bits);
    public ToolSet Shared(ToolSet other) => new(bits & other.bits);
    public bool Overlaps(ToolSet other) => (bits & other.bits) != 0;
    public bool IsSubsetOf(ToolSet other) => (bits & ~other.bits) == 0;

    public IEnumerator<AITool> GetEnumerator()
    {
        foreach (var tool in AITool.AllCases) if (Contains(tool)) yield return tool;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
