using System.Text;

namespace Me7Vars.Core.Output;

/// <summary>CSV of every variable found, sorted by target address, with confidence, votes and reference address.</summary>
public sealed class CsvReportWriter : IReportWriter
{
    public void Write(string path, IEnumerable<Found> found)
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
                m.Name, Format.Addr(f.Addr), m.Size.ToString(), $"0x{f.Bitmask:X4}", f.Conf.ToString().ToLowerInvariant(), f.Votes,
                Format.Addr(f.RefAddr), Format.Delta(f.Addr - f.RefAddr), m.Unit, Format.PyFloat(m.Factor), Format.PyFloat(m.Offset),
                m.Signed ? "1" : "0", m.Desc, f.Note
            };
            sb.Append(string.Join(",", v.Select(Csv))).Append("\r\n");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }
}
