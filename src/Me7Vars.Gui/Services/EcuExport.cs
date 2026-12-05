using Me7Vars.Core;
using Me7Vars.Gui.Models;

namespace Me7Vars.Gui.Services;

/// <summary>What creating the .ecu would write, and the selected variables that need a second look.</summary>
public sealed record EcuExportPlan(
    IReadOnlyList<EcuEntry> Entries, IReadOnlyList<string> Missing, IReadOnlyList<string> Low, IReadOnlyList<string> Inferred)
{
    public bool NeedsConfirmation => Missing.Count > 0 || Low.Count > 0 || Inferred.Count > 0;
}

/// <summary>Turns the selection into .ecu entries (in selection order) and writes them.</summary>
public sealed class EcuExport(IEcuWriter writer)
{
    public static EcuExportPlan Plan(IEnumerable<VariableRow> rows, VariableSelection sel)
    {
        var byName = rows.ToDictionary(r => r.Name);
        var chosen = sel.Names.Select(n => (Name: n, Row: byName.GetValueOrDefault(n))).ToList();
        var found = chosen.Where(x => x.Row?.F is not null).Select(x => x.Row!).ToList();
        return new EcuExportPlan(
            found.Select(r => new EcuEntry(r.F!, sel.CommentFor(r))).ToList(),
            chosen.Where(x => x.Row?.F is null).Select(x => x.Name).ToList(),
            found.Where(r => r.F!.Conf == Conf.Low).Select(r => r.Name).ToList(),
            found.Where(r => r.F!.Conf == Conf.Inferred).Select(r => r.Name).ToList());
    }

    public void Write(string path, EcuExportPlan plan) => writer.Write(path, plan.Entries);
}
