using Me7Vars.Core;

namespace Me7Vars.Gui.Models;

/// <summary>Which rows the list shows: found ones down to a confidence, and/or the ones not found.</summary>
public sealed record Visibility(string Text, Conf? MinConf, bool Missing)
{
    public static readonly IReadOnlyList<Visibility> All = new Visibility[]
    {
        new("Found (any confidence)", Conf.Low, false),
        new("Inferred or better", Conf.Inferred, false),
        new("Medium or better", Conf.Medium, false),
        new("High only", Conf.High, false),
        new("All, including not found", Conf.Low, true),
        new("Not found only", null, true),
    };

    public bool Shows(VariableRow r) => r.F is null ? Missing : MinConf is { } min && r.F.Conf >= min;

    public override string ToString() => Text;
}
