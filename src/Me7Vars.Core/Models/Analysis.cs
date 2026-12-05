namespace Me7Vars.Core;

/// <summary>A reference flash plus the A2L that describes it.</summary>
public sealed record Reference(string Name, string BinPath, string A2lPath);

/// <summary>Instructions that lined up between reference and target, out of each one's total.</summary>
public sealed record Stats(int Aligned, int RefInsns, int TgtInsns);

/// <summary>Result of aligning the target against one reference.</summary>
public sealed record ReferenceRun(
    Reference Ref, IReadOnlyDictionary<string, Measurement> Meas, IReadOnlyList<Found> Found, Stats Stats, int[] Dpp)
{
    /// <summary>Share of the reference code that lined up with the target.</summary>
    public double Score => Stats.RefInsns == 0 ? 0 : (double)Stats.Aligned / Stats.RefInsns;
}

/// <summary>A target flash analysed against every reference given.</summary>
public sealed record AnalysisResult(string TargetPath, int[] TargetDpp, IReadOnlyList<ReferenceRun> Runs)
{
    /// <summary>The run whose reference lined up the most code.</summary>
    public ReferenceRun Best => Runs.OrderByDescending(r => r.Score).First();
}
