using Me7Vars.Core.Disassembly;

namespace Me7Vars.Core.Analysis;

/// <summary>
/// Disassembles the target once, then aligns it with every reference (in parallel) and transfers
/// the reference A2L measurements to target addresses.
/// </summary>
public sealed class FlashAnalyzer(IFlashLoader loader, IA2lReader a2l) : IFlashAnalyzer
{
    public AnalysisResult Analyze(string targetPath, IReadOnlyList<Reference> references, CancellationToken cancel = default)
    {
        if (references.Count == 0) throw new ArgumentException("no references to analyse against", nameof(references));
        var target = new Image(loader.Load(targetPath));
        var runs = references.AsParallel().AsOrdered().WithCancellation(cancel)
                             .Select(r => Run(r, target))
                             .ToList();
        return new AnalysisResult(targetPath, target.Dpp, runs);
    }

    ReferenceRun Run(Reference r, Image target)
    {
        var meas = a2l.Read(r.A2lPath).Measurements;
        var img = new Image(loader.Load(r.BinPath));
        var (found, stats) = Finder.FindVariables(img, target, meas);
        return new ReferenceRun(r, meas, found, stats, img.Dpp);
    }
}
