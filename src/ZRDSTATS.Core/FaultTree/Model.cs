namespace ZRDSTATS.FaultTree;

/// <summary>Gate logic. AtLeast is k-of-n voting (e.g. 2 of 3 pumps failed).</summary>
public enum GateType { And, Or, AtLeast }

/// <summary>A basic event: a leaf with a probability of occurring.</summary>
public sealed class BasicEvent
{
    public required string Name { get; init; }
    public required double P { get; init; }
    public string Description { get; init; } = "";
    /// <summary>Position in <see cref="FaultTreeModel.Events"/>; also the BDD variable order.</summary>
    public required int Index { get; init; }
}

/// <summary>A gate combining gates and/or basic events by name.</summary>
public sealed class Gate
{
    public required string Name { get; init; }
    public required GateType Type { get; init; }
    /// <summary>Votes needed for AtLeast; unused otherwise.</summary>
    public int K { get; init; }
    public required IReadOnlyList<string> Inputs { get; init; }
    /// <summary>Source line, for error messages.</summary>
    public int Line { get; init; }
}

/// <summary>A parsed, checked fault tree. Names are case-insensitive.</summary>
public sealed class FaultTreeModel
{
    public required string Top { get; init; }
    public required IReadOnlyDictionary<string, Gate> Gates { get; init; }
    public required IReadOnlyList<BasicEvent> Events { get; init; }
    public required IReadOnlyDictionary<string, BasicEvent> EventsByName { get; init; }
    /// <summary>Non-fatal issues, e.g. gates or events not reachable from the top.</summary>
    public required IReadOnlyList<string> Warnings { get; init; }
}
