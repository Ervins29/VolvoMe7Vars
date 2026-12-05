using Me7Vars.Core;

namespace Me7Vars.Gui.Models;

/// <summary>
/// The variables chosen for the .ecu, in the order they were chosen, and the comment each one gets.
/// Comments default to the logging set's short comment, then the A2L description.
/// </summary>
public sealed class VariableSelection(ILoggingSetProvider loggingSet)
{
    readonly List<string> order = new();
    readonly HashSet<string> names = new();
    readonly Dictionary<string, string> comments = new();     // user edits
    readonly Dictionary<string, string> defaults = loggingSet.Default.ToDictionary(v => v.Name, v => v.Comment);

    public event Action? Changed;

    public int Count => order.Count;
    public IReadOnlyList<string> Names => order;
    public bool Contains(string name) => names.Contains(name);

    /// <summary>Selects all of them if any is unselected, otherwise unselects them all.</summary>
    public void Toggle(IReadOnlyCollection<string> rows)
    {
        if (rows.Count == 0) return;
        var on = rows.Any(n => !names.Contains(n));
        var changed = false;
        foreach (var n in rows) changed |= Set(n, on);
        if (changed) Changed?.Invoke();
    }

    /// <summary>Selects these; a comment that differs from the default is kept as an edit.</summary>
    public void Add(IEnumerable<LoggingVariable> vars)
    {
        foreach (var (n, c) in vars)
        {
            Set(n, true);
            if (c.Length > 0 && (!defaults.TryGetValue(n, out var d) || d != c)) comments[n] = c;
        }
        Changed?.Invoke();
    }

    public void AddDefaults() => Add(loggingSet.Default.Select(v => v with { Comment = "" }));

    public void Clear()
    {
        order.Clear();
        names.Clear();
        Changed?.Invoke();
    }

    public string CommentFor(VariableRow r) =>
        comments.TryGetValue(r.Name, out var c) ? c : defaults.TryGetValue(r.Name, out var d) ? d : r.M.Desc;

    /// <summary>True while the comment is just the A2L description.</summary>
    public bool IsDescription(VariableRow r) => !comments.ContainsKey(r.Name) && !defaults.ContainsKey(r.Name);

    public void SetComment(VariableRow r, string? value)
    {
        var v = (value ?? "").Replace(',', ' ').Replace(';', ' ').Trim();
        comments.Remove(r.Name);
        if (v.Length > 0 && v != CommentFor(r)) comments[r.Name] = v;
    }

    bool Set(string name, bool on)
    {
        if (on && names.Add(name)) { order.Add(name); return true; }
        if (!on && names.Remove(name)) { order.Remove(name); return true; }
        return false;
    }
}
