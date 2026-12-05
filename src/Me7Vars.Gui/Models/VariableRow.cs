using Me7Vars.Core;

namespace Me7Vars.Gui.Models;

/// <summary>One A2L measurement and, if it was found in the target flash, where.</summary>
public sealed record VariableRow(Measurement M, Found? F)
{
    public string Name => M.Name;

    /// <summary>Every measurement of the run's A2L, found or not.</summary>
    public static List<VariableRow> From(ReferenceRun run)
    {
        var byName = run.Found.ToDictionary(f => f.Name);
        return run.Meas.Values.Select(m => new VariableRow(m, byName.GetValueOrDefault(m.Name))).ToList();
    }
}
