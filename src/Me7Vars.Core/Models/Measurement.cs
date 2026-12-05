namespace Me7Vars.Core;

/// <summary>One A2L MEASUREMENT (RAM variable).</summary>
public sealed record Measurement(
    string Name, string Desc, string Type, int Addr, int Bitmask,
    double Factor, double Offset, string Unit, int Size, bool Signed);

/// <summary>What an A2L describes: measurements by name and characteristic (ROM map) addresses by name.</summary>
public sealed record A2lData(
    IReadOnlyDictionary<string, Measurement> Measurements, IReadOnlyDictionary<string, int> Characteristics);
