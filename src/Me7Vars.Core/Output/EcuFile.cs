using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Me7Vars;

/// <summary>Writes the VolvoLogger .ecu variables file and the CSV report; shared by the CLI and the GUI.</summary>
public static class EcuFile
{
    public static string FmtAddr(int a) => a < 0x10000 ? $"0x{a:X4}" : $"0x{a:X6}";

    public static string Delta(int d) => (d < 0 ? "-" : "+") + "0x" + Math.Abs(d).ToString("x");

    static string FmtNum(double x) =>
        x == Math.Truncate(x) ? ((long)x).ToString(CultureInfo.InvariantCulture)
                              : x.ToString("G9", CultureInfo.InvariantCulture).Replace('E', 'e');

    static string PyFloat(double x)      // Python str(float)
    {
        var s = x.ToString("R", CultureInfo.InvariantCulture).Replace('E', 'e');
        return s.Contains('.') || s.Contains('e') || s.Contains('N') || s.Contains('I') ? s : s + ".0";
    }

    /// <summary>Name as written to the .ecu (array suffix _A dropped).</summary>
    public static string EcuName(string n) => Regex.Replace(n, "_A$", "");

    public static void Write(string path, IEnumerable<Found> rows, IReadOnlyDictionary<string, string> comments)
    {
        string[] hdr = { "Name", "Address", "Size", "Bitmask", "Unit", "Signed", "I", "Factor", "Offset", "Comment" };
        int[] w = { 16, 9, 5, 8, 11, 7, 2, 12, 8 };
        string Line(IList<string> v) => string.Join(", ", v.Select((s, i) => i < 9 ? s.PadRight(w[i]) : s));
        var lines = new List<string> { Line(hdr) };
        foreach (var f in rows)
        {
            var m = f.Meas;
            var unit = (string.IsNullOrEmpty(m.Unit) ? "-" : m.Unit).Replace(',', ' ');
            var com = comments.TryGetValue(m.Name, out var c) && c.Length > 0 ? c : m.Desc;
            com = Regex.Replace(com, "[,;\r\n]+", " ").Trim();
            lines.Add(Line(new[]
            {
                EcuName(m.Name), FmtAddr(f.Addr).PadLeft(8), m.Size.ToString().PadLeft(4),
                $"0x{f.Bitmask:X4}".PadLeft(7), unit, (m.Signed ? "1" : "0").PadLeft(6), "0",
                FmtNum(m.Factor).PadLeft(11), FmtNum(m.Offset).PadLeft(7), com
            }));
        }
        File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
    }

    /// <summary>Name and Comment columns of an existing .ecu file (to restore a selection).</summary>
    public static List<(string Name, string Comment)> ReadNames(string path)
    {
        var lines = File.ReadAllLines(path).Where(l => l.Trim().Length > 0).ToList();
        if (lines.Count == 0) return new();
        var hdr = lines[0].Split(',').Select(s => s.Trim()).ToList();
        int iName = hdr.FindIndex(h => h.Equals("Name", StringComparison.OrdinalIgnoreCase)),
            iCom = hdr.FindIndex(h => h.Equals("Comment", StringComparison.OrdinalIgnoreCase));
        if (iName < 0) return new();
        return lines.Skip(1).Select(l => l.Split(','))
                    .Where(v => v.Length > iName && v[iName].Trim().Length > 0)
                    .Select(v => (v[iName].Trim(), iCom >= 0 && v.Length > iCom ? v[iCom].Trim() : ""))
                    .ToList();
    }

    public static void WriteReport(string path, List<Found> found)
    {
        static string Csv(string s) =>
            s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        var sb = new StringBuilder();
        sb.Append("name,target_addr,size,bitmask,confidence,votes,ref_addr,delta,unit,factor,offset,signed,description,note\r\n");
        foreach (var f in found.OrderBy(f => f.Addr).ThenBy(f => f.Name, StringComparer.Ordinal))
        {
            var m = f.Meas;
            string[] v =
            {
                m.Name, FmtAddr(f.Addr), m.Size.ToString(), $"0x{f.Bitmask:X4}", f.Conf.ToString().ToLowerInvariant(), f.Votes,
                FmtAddr(f.RefAddr), Delta(f.Addr - f.RefAddr), m.Unit, PyFloat(m.Factor), PyFloat(m.Offset),
                m.Signed ? "1" : "0", m.Desc, f.Note
            };
            sb.Append(string.Join(",", v.Select(Csv))).Append("\r\n");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }
}

public static class Favorites
{
    /// <summary>A2L name and a short comment, like the sample .ecu.</summary>
    public static readonly List<(string Name, string Comment)> List = new List<(string, string)>
    {
        ("wped_w", "Pedal Position"), ("nmot_w", "Engine Speed"), ("vfzg_w", "Vehicle Speed"),
        ("ps_w", "Manifold Pressure"), ("pvdkds_w", "Actual Boost Pressure"), ("plsol_w", "Desired Boost Pressure"),
        ("pu_w", "Ambient Pressure"),
        ("lamsoni_w", "Lambda Actual Value"), ("lamsons_w", "Lambda Target Value"), ("lambts_w", "Lambda BTS Value"),
        ("lamfa_w", "Lambda LAMFA Value"), ("lditv_w", "Boost PID I-Result"), ("ldtvm", "Boost Controller Duty Cycle"),
        ("rl_w", "Actual Load"), ("rlsol_w", "Requested Load"), ("rlmax_w", "Max Load"),
        ("miopt_w", "Optimum Indicated Torque"), ("mifa_w", "Desired Engine Torque"), ("mibas_w", "Base Torque"),
        ("zwout", "Ignition Angle Output"), ("zwist", "Actual Ignition Angle"), ("zwbas", "Base Ignition Angle"),
        ("mshfm_w", "Mass Air Flow"), ("ml_w", "Air Mass Flow (filtered)"), ("uhfm_w", "MAF Voltage"),
        ("tevfa_w", "Injection Time (FKKVS axis)"), ("te_w", "Effective Injection Time"),
        ("fr_w", "Lambda Control (Fuel Trim)"), ("wdkba", "Throttle Angle"),
        ("tabgm_w", "Modelled EGT"), ("tans", "Intake Air Temperature"), ("tmot", "Coolant Temperature"),
        ("ub", "Battery Voltage"), ("wkrma", "Average Knock Retard"),
    }.Concat(Enumerable.Range(0, 5).Select(i => ($"dwkrz_{i}_A", $"Cylinder {i + 1} Knock Retard"))).ToList();
}
