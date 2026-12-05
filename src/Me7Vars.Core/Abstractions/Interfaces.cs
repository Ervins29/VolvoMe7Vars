namespace Me7Vars.Core;

/// <summary>Supplies the reference pairs (bin + A2L) to analyse against.</summary>
public interface IReferenceSource
{
    IReadOnlyList<Reference> GetReferences();
}

/// <summary>Reads a flash image from disk.</summary>
public interface IFlashLoader
{
    byte[] Load(string path);
}

/// <summary>Parses an ASAP2 (.a2l) description.</summary>
public interface IA2lReader
{
    A2lData Read(string path);
}

/// <summary>Finds the RAM variables of a target flash by aligning it with references.</summary>
public interface IFlashAnalyzer
{
    AnalysisResult Analyze(string targetPath, IReadOnlyList<Reference> references, CancellationToken cancel = default);
}

/// <summary>Writes a VolvoLogger .ecu variables file.</summary>
public interface IEcuWriter
{
    void Write(string path, IEnumerable<EcuEntry> entries);
}

/// <summary>Reads the variable names and comments of an existing .ecu file.</summary>
public interface IEcuReader
{
    IReadOnlyList<LoggingVariable> Read(string path);
}

/// <summary>Writes the report of every variable found.</summary>
public interface IReportWriter
{
    void Write(string path, IEnumerable<Found> found);
}

/// <summary>The variables logged when the user hasn't chosen any.</summary>
public interface ILoggingSetProvider
{
    IReadOnlyList<LoggingVariable> Default { get; }
}
