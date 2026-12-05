using System.Text;
using System.Text.RegularExpressions;

namespace Me7Vars.Core.Output;

/// <summary>
/// Writes the VolvoLogger variables file (VolvoTools Logger/src/LogParameters.cpp): comma separated,
/// columns matched by header name, padded for readability, no quoting - so commas are stripped from values.
/// </summary>
public sealed class EcuWriter : IEcuWriter
{
    static readonly string[] Header = { "Name", "Address", "Size", "Bitmask", "Unit", "Signed", "I", "Factor", "Offset", "Comment" };
    static readonly int[] Widths = { 16, 9, 5, 8, 11, 7, 2, 12, 8 };

    public void Write(string path, IEnumerable<EcuEntry> entries)
    {
        static string Line(IList<string> v) => string.Join(", ", v.Select((s, i) => i < Widths.Length ? s.PadRight(Widths[i]) : s));
        var lines = new List<string> { Line(Header) };
        foreach (var (f, comment) in entries)
        {
            var m = f.Meas;
            var unit = (string.IsNullOrEmpty(m.Unit) ? "-" : m.Unit).Replace(',', ' ');
            var com = Regex.Replace(comment.Length > 0 ? comment : m.Desc, "[,;\r\n]+", " ").Trim();
            lines.Add(Line(new[]
            {
                Format.EcuName(m.Name), Format.Addr(f.Addr).PadLeft(8), m.Size.ToString().PadLeft(4),
                $"0x{f.Bitmask:X4}".PadLeft(7), unit, (m.Signed ? "1" : "0").PadLeft(6), "0",
                Format.Num(m.Factor).PadLeft(11), Format.Num(m.Offset).PadLeft(7), com
            }));
        }
        File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
    }
}
