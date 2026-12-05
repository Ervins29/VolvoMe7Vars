using System.Globalization;
using System.Text.RegularExpressions;

namespace Me7Vars.Core;

/// <summary>Text forms of addresses, shifts and numbers shared by the file writers and the UIs.</summary>
public static class Format
{
    /// <summary>0xF854 for internal RAM, 0x300835 for anything above 64 KB.</summary>
    public static string Addr(int a) => a < 0x10000 ? $"0x{a:X4}" : $"0x{a:X6}";

    /// <summary>Signed hex shift, e.g. +0x2 / -0x2c.</summary>
    public static string Delta(int d) => (d < 0 ? "-" : "+") + "0x" + Math.Abs(d).ToString("x");

    /// <summary>Name as written to the .ecu (array suffix _A dropped).</summary>
    public static string EcuName(string n) => Regex.Replace(n, "_A$", "");

    /// <summary>Shortest round-trip-ish form without exponent noise: 0.25, 1, 3.05175781e-05.</summary>
    public static string Num(double x) =>
        x == Math.Truncate(x) ? ((long)x).ToString(CultureInfo.InvariantCulture)
                              : x.ToString("G9", CultureInfo.InvariantCulture).Replace('E', 'e');

    /// <summary>Python str(float), as the report has always used.</summary>
    public static string PyFloat(double x)
    {
        var s = x.ToString("R", CultureInfo.InvariantCulture).Replace('E', 'e');
        return s.Contains('.') || s.Contains('e') || s.Contains('N') || s.Contains('I') ? s : s + ".0";
    }
}
