using System.Globalization;
using Me7Vars;
using static Me7Vars.EcuFile;

// me7vars - find RAM variables in a Volvo (Bosch ME7.0) flash by transferring them from a
// reference flash + A2L, and write a .ecu variables file for VolvoTools VolvoLogger (--variables).

const string Usage = """
    usage:
      me7vars target.bin [-o target.ecu] [--all] [--min-conf high|medium|inferred|low] [--names nmot_w,rl_w,...]

    writes target.ecu for VolvoTools:  VolvoLogger -f P2 --variables target.ecu -o log.csv
      (default) a ~40 variable logging set     --names a,b,c  only these     --all  catalogue of everything

    references (bin + A2L pairs) are picked up automatically from a "references" folder
    next to the program or in the current folder; the one whose code matches best is used.
      --ref NAME              use only this reference (folder or file name, see --list-refs)
      --ref-dir DIR           look for references in DIR instead
      --ref-bin F --ref-a2l F use this exact pair
      --list-refs             show the references found and exit
    """;

string? target = null, refBin = null, refA2l = null, outPath = null, names = null, refName = null, refDir = null;
var all = false;
var listRefs = false;
var minConf = Conf.Medium;
for (var i = 0; i < args.Length; i++)
{
    string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
    switch (args[i])
    {
        case "--ref-bin": refBin = Next(); break;
        case "--ref-a2l": refA2l = Next(); break;
        case "--ref": refName = Next(); break;
        case "--ref-dir": refDir = Next(); break;
        case "--list-refs": listRefs = true; break;
        case "-o" or "--out": outPath = Next(); break;
        case "--names": names = Next(); break;
        case "--all": all = true; break;
        case "--min-conf":
            minConf = Next() switch
            {
                "high" => Conf.High, "medium" => Conf.Medium, "inferred" => Conf.Inferred, "low" => Conf.Low,
                var v => throw new ArgumentException($"bad --min-conf {v}")
            };
            break;
        case "-h" or "--help": Console.WriteLine(Usage); return 0;
        default:
            if (args[i].StartsWith('-')) { Console.Error.WriteLine($"unknown option {args[i]}\n{Usage}"); return 2; }
            target = args[i];
            break;
    }
}

// --- references -------------------------------------------------------------------------------
List<Reference> refs;
if (refBin is not null || refA2l is not null)
{
    if (refBin is null || refA2l is null) { Console.Error.WriteLine("--ref-bin and --ref-a2l go together"); return 2; }
    refs = new() { new Reference(Path.GetFileNameWithoutExtension(refBin), refBin, refA2l) };
}
else
{
    var dirs = refDir is not null ? new List<string> { refDir } : References.DefaultDirs().ToList();
    if (refDir is not null && !Directory.Exists(refDir)) { Console.Error.WriteLine($"no such folder: {refDir}"); return 2; }
    refs = References.Discover(dirs);
    if (refs.Count == 0)
    {
        Console.Error.WriteLine("no references found. Put a bin + A2L pair in a \"references\" folder, e.g.\n" +
                                "  references/359462/1xEbvsde.bin\n  references/359462/1xEbvsde.a2l\n" +
                                $"searched: {(dirs.Count > 0 ? string.Join(", ", dirs) : Path.Combine(AppContext.BaseDirectory, "references"))}");
        return 2;
    }
    if (refName is not null)
    {
        refs = refs.Where(r => r.Name.Equals(refName, StringComparison.OrdinalIgnoreCase) ||
                               Path.GetFileNameWithoutExtension(r.BinPath).Equals(refName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (refs.Count == 0) { Console.Error.WriteLine($"reference '{refName}' not found (see --list-refs)"); return 2; }
    }
}
if (listRefs)
{
    foreach (var r in refs) Console.WriteLine($"{r.Name,-16} {r.BinPath}\n{"",-16} {r.A2lPath}");
    return 0;
}
if (target is null) { Console.Error.WriteLine(Usage); return 2; }

var T = new Image(BinIo.Load(target));
var runs = new List<ReferenceRun>();
foreach (var r in refs)
{
    var run = References.Run(r, T);
    runs.Add(run);
    if (refs.Count > 1)
        Console.WriteLine($"  reference {r.Name,-16} code aligned {(100 * run.Score).ToString("F1", CultureInfo.InvariantCulture),5}%  " +
                          $"high={run.Found.Count(f => f.Conf == Conf.High)}");
}
var best = runs.OrderByDescending(x => x.Score).First();
var (meas, R, found, st) = (best.Meas, best.Image, best.Found, best.Stats);
Console.WriteLine($"reference: {best.Ref.Name} ({Path.GetFileName(best.Ref.BinPath)} + {Path.GetFileName(best.Ref.A2lPath)})");
if (!R.Dpp.SequenceEqual(T.Dpp))
    Console.Error.WriteLine($"warning: DPP setup differs ref=[{string.Join(", ", R.Dpp)}] target=[{string.Join(", ", T.Dpp)}]");
Console.WriteLine($"code aligned: {st.Aligned}/{st.RefInsns} instructions ({(100.0 * st.Aligned / st.RefInsns).ToString("F1", CultureInfo.InvariantCulture)}%)");
int Cnt(Conf c) => found.Count(f => f.Conf == c);
Console.WriteLine($"variables found: {found.Count}/{meas.Count}  high={Cnt(Conf.High)}  medium={Cnt(Conf.Medium)}  " +
                  $"inferred={Cnt(Conf.Inferred)}  low={Cnt(Conf.Low)}");
if (best.Score < 0.3)
    Console.Error.WriteLine("warning: less than 30% of the code lined up - this target is probably not close enough to any reference");

outPath ??= Path.ChangeExtension(target, ".ecu");
var basePath = Path.Combine(Path.GetDirectoryName(outPath) ?? "", Path.GetFileNameWithoutExtension(outPath));
WriteReport(basePath + "_report.csv", found);

var byName = found.ToDictionary(f => f.Name);
var comments = new Dictionary<string, string>();
List<Found> rows;
if (all)
{
    rows = found.Where(f => f.Conf >= minConf)
                .OrderBy(f => f.Name.ToLowerInvariant(), StringComparer.Ordinal).ToList();
}
else
{
    var sel = names is not null
        ? names.Split(',').Select(n => (n.Trim(), "")).ToList()
        : Favorites.List;
    rows = new();
    foreach (var (n, c) in sel)
    {
        if (!byName.TryGetValue(n, out var f)) { Console.WriteLine($"  not found: {n}"); continue; }
        if (f.Conf < minConf)
        {
            Console.WriteLine($"  skipped (confidence {f.Conf.ToString().ToLowerInvariant()}): {n} -> {FmtAddr(f.Addr)}");
            continue;
        }
        comments[n] = c;
        rows.Add(f);
    }
}
Write(outPath, rows, comments);
Console.WriteLine($"wrote {outPath} ({rows.Count} variables) and {basePath}_report.csv");
if (rows.Count > 64)
    Console.WriteLine("note: VolvoLogger registers every line with the ECU - use this file as a catalogue and log a smaller set (--names)");
return 0;
