using System.Globalization;
using Me7Vars.Core;
using Me7Vars.Gui.Models;

namespace Me7Vars.Gui.Views;

/// <summary>
/// Virtual-mode list of variables: renders rows, colours confidence, edits comments and reports
/// toggle and sort requests. Filtering and sorting are done by the caller.
/// </summary>
sealed class VariableGrid : DataGridView
{
    readonly VariableSelection sel;
    IReadOnlyList<VariableRow> rows = Array.Empty<VariableRow>();
    string? refName;
    Font? boldMono;

    /// <summary>The user asked to select/unselect these rows (Log box, double-click, Space).</summary>
    public event Action<IReadOnlyList<VariableRow>>? ToggleRequested;

    /// <summary>The user clicked a column header.</summary>
    public event Action<SortColumn>? SortRequested;

    public VariableGrid(VariableSelection selection)
    {
        sel = selection;
        DoubleBuffered = true;
        VirtualMode = true;
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        AllowUserToResizeRows = false;
        RowHeadersVisible = false;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        BackgroundColor = SystemColors.Window;
        BorderStyle = BorderStyle.None;
        ShowCellToolTips = true;
        RowTemplate.Height = 22;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        AddColumns();
    }

    public IReadOnlyList<VariableRow> SelectedVariables =>
        SelectedRows.Cast<DataGridViewRow>().Where(r => r.Index < rows.Count).Select(r => rows[r.Index]).ToList();

    public void Show(IReadOnlyList<VariableRow> list, string? referenceName)
    {
        rows = list;
        refName = referenceName;
        if (CurrentCell is { RowIndex: var ci } && ci >= list.Count && list.Count > 0)
            CurrentCell = Rows[list.Count - 1].Cells[nameof(SortColumn.Name)];
        RowCount = list.Count;
        Invalidate();
    }

    public void ShowSort(SortColumn col, bool asc)
    {
        foreach (DataGridViewColumn c in Columns)
            c.HeaderCell.SortGlyphDirection = c.Name == col.ToString() ? (asc ? SortOrder.Ascending : SortOrder.Descending) : SortOrder.None;
    }

    void AddColumns()
    {
        var mono = new Font(FontFamily.GenericMonospace, 9f);
        boldMono = new Font(mono, FontStyle.Bold);
        void Col(SortColumn id, string header, int width, bool right = false, bool editable = false, bool monospace = false)
        {
            var c = new DataGridViewTextBoxColumn
            {
                Name = id.ToString(), HeaderText = header, Width = width, ReadOnly = !editable,
                SortMode = DataGridViewColumnSortMode.Programmatic,
            };
            if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            if (monospace) c.DefaultCellStyle.Font = mono;
            Columns.Add(c);
        }
        Columns.Add(new DataGridViewCheckBoxColumn
        {
            Name = nameof(SortColumn.Use), HeaderText = "Log", Width = 38, ReadOnly = true,
            SortMode = DataGridViewColumnSortMode.Programmatic,
        });
        Col(SortColumn.Name, "Name", 150, monospace: true);
        Col(SortColumn.Addr, "Address", 78, right: true, monospace: true);
        Col(SortColumn.Size, "Size", 40, right: true);
        Col(SortColumn.Mask, "Bitmask", 64, right: true, monospace: true);
        Col(SortColumn.Conf, "Confidence", 80);
        Col(SortColumn.Votes, "Votes", 56, right: true);
        Col(SortColumn.Ref, "Ref. address", 86, right: true, monospace: true);
        Col(SortColumn.Shift, "Shift", 64, right: true, monospace: true);
        Col(SortColumn.Unit, "Unit", 70);
        Col(SortColumn.Factor, "Factor", 90, right: true);
        Col(SortColumn.Offset, "Offset", 56, right: true);
        Col(SortColumn.Signed, "Signed", 50);
        Col(SortColumn.Comment, "Comment (written to .ecu - editable)", 330, editable: true);
        Col(SortColumn.Note, "Note", 170);
        var com = Columns[nameof(SortColumn.Comment)]!;
        com.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        com.MinimumWidth = 200;
        ShowSort(SortColumn.Name, true);
    }

    static SortColumn ColumnOf(DataGridViewColumn c) => Enum.Parse<SortColumn>(c.Name);

    static string Num(double x) => x == 0 ? "0" : x.ToString("G9", CultureInfo.InvariantCulture);   // no "-0"

    protected override void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
    {
        base.OnCellValueNeeded(e);
        if (e.RowIndex >= rows.Count) return;
        var r = rows[e.RowIndex];
        var (f, m) = (r.F, r.M);
        e.Value = ColumnOf(Columns[e.ColumnIndex]) switch
        {
            SortColumn.Use => sel.Contains(r.Name),
            SortColumn.Name => r.Name,
            SortColumn.Addr => f is null ? "-" : Format.Addr(f.Addr),
            SortColumn.Size => m.Size,
            SortColumn.Mask => (f?.Bitmask ?? m.Bitmask) is var b and not 0 ? $"0x{b:X4}" : "",
            SortColumn.Conf => f is null ? "not found" : f.Conf.ToString().ToLowerInvariant(),
            SortColumn.Votes => f?.Votes ?? "",
            SortColumn.Ref => Format.Addr(m.Addr),
            SortColumn.Shift => f is null ? "" : Format.Delta(f.Addr - f.RefAddr),
            SortColumn.Unit => m.Unit,
            SortColumn.Factor => Num(m.Factor),
            SortColumn.Offset => Num(m.Offset),
            SortColumn.Signed => m.Signed ? "yes" : "",
            SortColumn.Comment => sel.CommentFor(r),
            SortColumn.Note => f?.Note ?? "",
            _ => null,
        };
    }

    protected override void OnCellValuePushed(DataGridViewCellValueEventArgs e)
    {
        base.OnCellValuePushed(e);
        if (e.RowIndex < rows.Count && ColumnOf(Columns[e.ColumnIndex]) == SortColumn.Comment)
            sel.SetComment(rows[e.RowIndex], e.Value as string);
    }

    protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
    {
        base.OnCellFormatting(e);
        if (e.RowIndex >= rows.Count || e.CellStyle is null) return;
        var r = rows[e.RowIndex];
        if (r.F is null)
        {
            e.CellStyle.ForeColor = SystemColors.GrayText;
            return;
        }
        switch (ColumnOf(Columns[e.ColumnIndex]))
        {
            case SortColumn.Conf:
                (e.CellStyle.BackColor, e.CellStyle.ForeColor) = r.F.Conf switch
                {
                    Conf.High => (Color.FromArgb(0xDC, 0xF2, 0xDC), Color.FromArgb(0x1E, 0x5E, 0x1E)),
                    Conf.Medium => (Color.FromArgb(0xE6, 0xEF, 0xFA), Color.FromArgb(0x1F, 0x4E, 0x8C)),
                    Conf.Inferred => (Color.FromArgb(0xFB, 0xF0, 0xD5), Color.FromArgb(0x7A, 0x55, 0x00)),
                    _ => (Color.FromArgb(0xF9, 0xDE, 0xDC), Color.FromArgb(0x9B, 0x1C, 0x1C)),
                };
                break;
            case SortColumn.Name when sel.Contains(r.Name):
                e.CellStyle.Font = boldMono;
                break;
            case SortColumn.Comment when sel.IsDescription(r):
                e.CellStyle.ForeColor = SystemColors.GrayText;     // the A2L description, not edited
                break;
        }
    }

    protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e)
    {
        base.OnCellToolTipTextNeeded(e);
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count) return;
        var r = rows[e.RowIndex];
        var f = r.F;
        e.ToolTipText = $"{r.Name}  ({r.M.Type})\n{r.M.Desc}\n\n" +
                        (f is null
                            ? $"Not found in this flash.\nReference {refName}: {Format.Addr(r.M.Addr)}"
                            : $"Address {Format.Addr(f.Addr)}   confidence {f.Conf.ToString().ToLowerInvariant()}   votes {f.Votes}\n" +
                              $"Reference {refName}: {Format.Addr(f.RefAddr)}   shift {Format.Delta(f.Addr - f.RefAddr)}" +
                              (f.Note.Length > 0 ? $"\n{f.Note}" : "")) +
                        "\n\nClick the Log box, double-click the row or press Space to select.";
    }

    protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e)
    {
        base.OnColumnHeaderMouseClick(e);
        SortRequested?.Invoke(ColumnOf(Columns[e.ColumnIndex]));
    }

    protected override void OnCellMouseClick(DataGridViewCellMouseEventArgs e)
    {
        base.OnCellMouseClick(e);
        if (e.RowIndex >= 0 && e.RowIndex < rows.Count && e.Button == MouseButtons.Left &&
            ColumnOf(Columns[e.ColumnIndex]) == SortColumn.Use)
            ToggleRequested?.Invoke(new[] { rows[e.RowIndex] });
    }

    protected override void OnCellDoubleClick(DataGridViewCellEventArgs e)
    {
        base.OnCellDoubleClick(e);
        if (e.RowIndex >= 0 && e.RowIndex < rows.Count &&
            ColumnOf(Columns[e.ColumnIndex]) is not (SortColumn.Use or SortColumn.Comment))
            ToggleRequested?.Invoke(new[] { rows[e.RowIndex] });
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && !IsCurrentCellInEditMode)
        {
            ToggleRequested?.Invoke(SelectedVariables);
            e.Handled = e.SuppressKeyPress = true;
            return;
        }
        base.OnKeyDown(e);
    }
}
