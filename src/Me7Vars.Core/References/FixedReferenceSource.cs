namespace Me7Vars.Core.References;

/// <summary>References given explicitly (e.g. --ref-bin / --ref-a2l), no discovery.</summary>
public sealed class FixedReferenceSource(params Reference[] references) : IReferenceSource
{
    public IReadOnlyList<Reference> GetReferences() => references;
}
