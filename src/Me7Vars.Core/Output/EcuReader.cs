namespace Me7Vars.Core.Output;

/// <summary>Reads the Name and Comment columns of a .ecu file (to restore a selection).</summary>
public sealed class EcuReader : IEcuReader
{
    public IReadOnlyList<LoggingVariable> Read(string path)
    {
        var lines = File.ReadAllLines(path).Where(l => l.Trim().Length > 0).ToList();
        if (lines.Count == 0) return Array.Empty<LoggingVariable>();
        var hdr = lines[0].Split(',').Select(s => s.Trim()).ToList();
        int iName = hdr.FindIndex(h => h.Equals("Name", StringComparison.OrdinalIgnoreCase)),
            iCom = hdr.FindIndex(h => h.Equals("Comment", StringComparison.OrdinalIgnoreCase));
        if (iName < 0) return Array.Empty<LoggingVariable>();
        return lines.Skip(1).Select(l => l.Split(','))
                    .Where(v => v.Length > iName && v[iName].Trim().Length > 0)
                    .Select(v => new LoggingVariable(v[iName].Trim(), iCom >= 0 && v.Length > iCom ? v[iCom].Trim() : ""))
                    .ToList();
    }
}
