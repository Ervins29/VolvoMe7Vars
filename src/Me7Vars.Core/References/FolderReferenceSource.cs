namespace Me7Vars.Core.References;

/// <summary>
/// Finds reference pairs on disk. A reference is an .a2l file with a .bin next to it:
/// same file name (1xEbvsde.a2l + 1xEbvsde.bin), or the only .bin in that folder.
/// The reference is named after its folder, e.g. references/359462/ -> "359462".
/// </summary>
public sealed class FolderReferenceSource(IEnumerable<string> dirs, Action<string>? warn = null) : IReferenceSource
{
    /// <summary>"references" next to the program, then in the current folder (those that exist).</summary>
    public static IReadOnlyList<string> DefaultDirs()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return new[]
               {
                   Path.Combine(AppContext.BaseDirectory, "references"),
                   Path.Combine(Directory.GetCurrentDirectory(), "references"),
               }
               .Select(Path.GetFullPath)
               .Where(d => Directory.Exists(d) && seen.Add(d))
               .ToList();
    }

    public IReadOnlyList<Reference> GetReferences()
    {
        var list = new List<Reference>();
        var seenBins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dir in dirs)
        {
            foreach (var a2l in Directory.EnumerateFiles(dir, "*.a2l", SearchOption.AllDirectories)
                                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var folder = Path.GetDirectoryName(a2l)!;
                var bin = FindBin(folder, Path.GetFileNameWithoutExtension(a2l));
                if (bin is null)
                {
                    warn?.Invoke($"warning: no .bin next to {a2l}, skipped");
                    continue;
                }
                if (!seenBins.Add(Path.GetFullPath(bin))) continue;
                var name = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar)
                               .Equals(Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFileNameWithoutExtension(a2l)
                    : Path.GetFileName(folder);
                // the same pair copied next to the exe and present in the current folder counts once
                if (list.Any(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                                  Path.GetFileName(r.BinPath).Equals(Path.GetFileName(bin), StringComparison.OrdinalIgnoreCase) &&
                                  new FileInfo(r.BinPath).Length == new FileInfo(bin).Length)) continue;
                list.Add(new Reference(name, bin, a2l));
            }
        }
        return list;
    }

    static string? FindBin(string folder, string stem)
    {
        var bins = Directory.EnumerateFiles(folder)
                            .Where(p => Path.GetExtension(p).Equals(".bin", StringComparison.OrdinalIgnoreCase))
                            .ToList();
        return bins.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).Equals(stem, StringComparison.OrdinalIgnoreCase))
               ?? (bins.Count == 1 ? bins[0] : null);
    }
}
