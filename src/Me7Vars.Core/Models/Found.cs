namespace Me7Vars.Core;

/// <summary>How far an address found in the target can be trusted.</summary>
public enum Conf { Low = 0, Inferred = 1, Medium = 2, High = 3 }

/// <summary>A measurement located in the target flash.</summary>
public sealed class Found
{
    public required string Name { get; init; }
    public required int Addr { get; init; }
    public required int Bitmask { get; init; }
    public required Conf Conf { get; set; }
    public required string Votes { get; init; }
    public required int RefAddr { get; init; }
    public required Measurement Meas { get; init; }
    public string Note { get; set; } = "";
}
