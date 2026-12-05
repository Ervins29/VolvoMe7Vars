using Me7Vars.Core;
using Me7Vars.Gui.Models;

namespace Me7Vars.Gui.Services;

/// <summary>Selects the variables listed in an existing .ecu file.</summary>
public sealed class EcuImport(IEcuReader reader)
{
    /// <returns>How many were selected, and the names the reference A2L doesn't have.</returns>
    public (int Added, IReadOnlyList<string> Missing) Import(string path, IReadOnlyCollection<VariableRow> rows, VariableSelection sel)
    {
        // .ecu names drop the array suffix _A (dwkrz_0_A -> dwkrz_0)
        var desc = rows.ToDictionary(r => r.Name, r => r.M.Desc);
        var byEcu = new Dictionary<string, string>();
        foreach (var n in desc.Keys) byEcu.TryAdd(Format.EcuName(n), n);

        var add = new List<LoggingVariable>();
        var missing = new List<string>();
        foreach (var (n, c) in reader.Read(path))
        {
            var name = desc.Count == 0 || desc.ContainsKey(n) ? n : byEcu.GetValueOrDefault(n);
            if (name is null) missing.Add(n);
            else add.Add(new LoggingVariable(name, desc.GetValueOrDefault(name) == c ? "" : c));
        }
        sel.Add(add);
        return (add.Count, missing);
    }
}
