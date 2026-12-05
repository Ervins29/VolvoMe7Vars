using System.Globalization;
using Me7Vars.Core;

namespace Me7Vars.Gui.Models;

/// <summary>Sortable columns of the variable list.</summary>
public enum SortColumn { Use, Name, Addr, Size, Mask, Conf, Votes, Ref, Shift, Unit, Factor, Offset, Signed, Comment, Note }

/// <summary>Search, visibility and sort applied to the variable list.</summary>
public sealed record VariableQuery(
    string Search, Visibility Visibility, bool SelectedOnly, SortColumn Sort = SortColumn.Name, bool Ascending = true)
{
    public List<VariableRow> Apply(IEnumerable<VariableRow> rows, VariableSelection sel)
    {
        var terms = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var q = rows.Where(r => Visibility.Shows(r) && (!SelectedOnly || sel.Contains(r.Name)) &&
                                terms.All(t => Matches(r, t, sel)));
        var key = Key(sel);
        var o = Ascending ? q.OrderBy(key) : q.OrderByDescending(key);
        return o.ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Name, description, unit, comment, target address or note contains the word.</summary>
    static bool Matches(VariableRow r, string t, VariableSelection sel)
    {
        bool C(string? s) => s?.Contains(t, StringComparison.OrdinalIgnoreCase) == true;
        return C(r.Name) || C(r.M.Desc) || C(r.M.Unit) || C(sel.CommentFor(r)) ||
               (r.F is { } f && (C(Format.Addr(f.Addr)) || C(f.Note)));
    }

    Func<VariableRow, object> Key(VariableSelection sel) => Sort switch
    {
        SortColumn.Use => r => sel.Contains(r.Name) ? 0 : 1,
        SortColumn.Addr => r => r.F?.Addr ?? int.MaxValue,
        SortColumn.Size => r => r.M.Size,
        SortColumn.Mask => r => r.F?.Bitmask ?? r.M.Bitmask,
        SortColumn.Conf => r => r.F is null ? -1 : (int)r.F.Conf,
        SortColumn.Votes => r => r.F is null ? -1 : int.Parse(r.F.Votes.Split('/')[0], CultureInfo.InvariantCulture),
        SortColumn.Ref => r => r.M.Addr,
        SortColumn.Shift => r => r.F is null ? int.MaxValue : r.F.Addr - r.F.RefAddr,
        SortColumn.Unit => r => r.M.Unit.ToLowerInvariant(),
        SortColumn.Factor => r => r.M.Factor,
        SortColumn.Offset => r => r.M.Offset,
        SortColumn.Signed => r => r.M.Signed ? 1 : 0,
        SortColumn.Comment => r => sel.CommentFor(r).ToLowerInvariant(),
        SortColumn.Note => r => r.F?.Note.ToLowerInvariant() ?? "",
        _ => r => r.Name.ToLowerInvariant(),
    };
}
