using System.Globalization;
using static Me7Vars.EcuFile;

namespace Me7Vars.Gui;

/// <summary>One A2L measurement and, if it was found in the target flash, where.</summary>
sealed record Row(Measurement M, Found? F)
{
    public string Name => M.Name;
}

sealed class Grid : DataGridView
{
    public Grid() => DoubleBuffered = true;
}

sealed class MainForm : Form
{
    readonly TextBox txtBin = new() { Dock = DockStyle.Fill, PlaceholderText = "Flash to analyse (.bin) - or drop it on the window" };
    readonly Button btnBrowse = new() { Text = "Browse…", AutoSize = true };
    readonly Button btnAnalyze = new() { Text = "Analyze", AutoSize = true };
    readonly ComboBox cmbRef = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    readonly Label lblRefFiles = new() { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };
    readonly Label lblSummary = new() { AutoSize = true, Text = "Pick a flash and press Analyze." };
    readonly Label lblWarn = new() { AutoSize = true, ForeColor = Color.Firebrick };
    readonly TextBox txtSearch = new() { Width = 300, PlaceholderText = "name, description, unit or address" };
    readonly ComboBox cmbConf = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    readonly CheckBox chkSelected = new() { Text = "Selected only", AutoSize = true, Anchor = AnchorStyles.Left };
    readonly Button btnFav = new() { Text = "Add logging set", AutoSize = true };
    readonly Button btnClear = new() { Text = "Clear selection", AutoSize = true };
    readonly Button btnLoad = new() { Text = "Load .ecu…", AutoSize = true };
    readonly Button btnSave = new() { Text = "Create .ecu…", AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont!, FontStyle.Bold) };
    readonly Button btnReport = new() { Text = "Save report…", AutoSize = true };
    readonly Label lblSel = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    readonly Grid grid = new();
    readonly ToolStripStatusLabel status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    readonly ToolStripProgressBar progress = new() { Style = ProgressBarStyle.Marquee, Visible = false };
    readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 150 };
    readonly ToolTip tip = new();

    static readonly (string Text, Conf? Min, bool NotFound)[] ConfFilters =
    {
        ("Found (any confidence)", Conf.Low, false), ("Inferred or better", Conf.Inferred, false),
        ("Medium or better", Conf.Medium, false), ("High only", Conf.High, false),
        ("All, including not found", null, true), ("Not found only", null, false),
    };
    static readonly Dictionary<string, string> FavComments = Favorites.List.ToDictionary(x => x.Name, x => x.Comment);

    List<Reference> refs = new();
    List<ReferenceRun> runs = new();
    string? analysedBin;
    int[] targetDpp = Array.Empty<int>();
    ReferenceRun? run;
    List<Row> rows = new(), view = new();
    readonly List<string> selOrder = new();                    // selection in the order it was made = .ecu order
    readonly HashSet<string> sel = new();
    readonly Dictionary<string, string> comments = new();     // user edits of the Comment column
    string sortCol = "name";
    bool sortAsc = true;

    public MainForm(string? startBin)
    {
        Text = "me7vars - ME7.0 logging variables";
        Width = 1350;
        Height = 820;
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        Font = SystemFonts.MessageBoxFont!;

        BuildLayout();
        BuildGrid();
        Wire();
        DiscoverRefs();
        if (startBin is not null)
        {
            txtBin.Text = startBin;
            Shown += async (_, _) => await Analyze();
        }
    }

    // --- layout -----------------------------------------------------------------------------------

    void BuildLayout()
    {
        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Padding = new Padding(8, 8, 8, 0) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Label L(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left };

        top.Controls.Add(L("Flash file"), 0, 0);
        top.Controls.Add(txtBin, 1, 0);
        top.Controls.Add(btnBrowse, 2, 0);
        top.Controls.Add(btnAnalyze, 3, 0);

        top.Controls.Add(L("Reference"), 0, 1);
        var refRow = Flow(cmbRef, lblRefFiles);
        top.Controls.Add(refRow, 1, 1);
        top.SetColumnSpan(refRow, 3);

        var sum = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(3, 2, 3, 6) };
        sum.Controls.Add(lblSummary);
        sum.Controls.Add(lblWarn);
        top.Controls.Add(sum, 1, 2);
        top.SetColumnSpan(sum, 3);

        var filter = Flow(L("Search"), txtSearch, L("  Show"), cmbConf, chkSelected, btnFav, btnClear, btnLoad);
        filter.Dock = DockStyle.Top;
        filter.Padding = new Padding(8, 0, 8, 4);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 3, Padding = new Padding(8, 4, 8, 4) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(lblSel, 0, 0);
        bottom.Controls.Add(btnReport, 1, 0);
        bottom.Controls.Add(btnSave, 2, 0);

        var strip = new StatusStrip();
        strip.Items.Add(status);
        strip.Items.Add(progress);

        grid.Dock = DockStyle.Fill;
        Controls.Add(grid);       // docking goes from the last added control inwards
        Controls.Add(bottom);
        Controls.Add(filter);
        Controls.Add(top);
        Controls.Add(strip);

        foreach (var c in ConfFilters) cmbConf.Items.Add(c.Text);
        cmbConf.SelectedIndex = 0;
        tip.SetToolTip(btnFav, "Select the default ~40 variable logging set (rpm, load, boost, lambda, ignition, …)");
        tip.SetToolTip(btnLoad, "Select the variables listed in an existing .ecu file");
        tip.SetToolTip(chkSelected, "Show only the variables that will go into the .ecu");
        tip.SetToolTip(txtSearch, "Space separated words must all match. Ctrl+F jumps here.");
        UpdateButtons();
    }

    static FlowLayoutPanel Flow(params Control[] cs)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        foreach (var c in cs)
        {
            if (c is Label or CheckBox) c.Margin = new Padding(3, 7, 3, 3);
            p.Controls.Add(c);
        }
        return p;
    }

    void BuildGrid()
    {
        grid.VirtualMode = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        grid.BackgroundColor = SystemColors.Window;
        grid.BorderStyle = BorderStyle.None;
        grid.ShowCellToolTips = true;
        grid.RowTemplate.Height = 22;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

        void Col(string name, string header, int width, bool right = false, bool editable = false)
        {
            var c = new DataGridViewTextBoxColumn
            {
                Name = name, HeaderText = header, Width = width, ReadOnly = !editable,
                SortMode = DataGridViewColumnSortMode.Programmatic,
            };
            if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns.Add(c);
        }
        grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            Name = "use", HeaderText = "Log", Width = 38, ReadOnly = true, SortMode = DataGridViewColumnSortMode.Programmatic,
        });
        Col("name", "Name", 150);
        Col("addr", "Address", 78, right: true);
        Col("size", "Size", 40, right: true);
        Col("mask", "Bitmask", 64, right: true);
        Col("conf", "Confidence", 80);
        Col("votes", "Votes", 56, right: true);
        Col("ref", "Ref. address", 86, right: true);
        Col("shift", "Shift", 64, right: true);
        Col("unit", "Unit", 70);
        Col("factor", "Factor", 90, right: true);
        Col("offset", "Offset", 56, right: true);
        Col("signed", "Signed", 50);
        Col("comment", "Comment (written to .ecu - editable)", 330, editable: true);
        Col("note", "Note", 170);
        grid.Columns["comment"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns["comment"]!.MinimumWidth = 200;
        grid.Columns["name"]!.DefaultCellStyle.Font = new Font(FontFamily.GenericMonospace, 9f);
        foreach (var n in new[] { "addr", "mask", "ref", "shift" })
            grid.Columns[n]!.DefaultCellStyle.Font = new Font(FontFamily.GenericMonospace, 9f);
        grid.Columns["name"]!.HeaderCell.SortGlyphDirection = SortOrder.Ascending;
    }

    void Wire()
    {
        btnBrowse.Click += (_, _) => Browse();
        btnAnalyze.Click += async (_, _) => await Analyze();
        txtBin.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Analyze(); } };
        cmbRef.SelectedIndexChanged += (_, _) => { if (runs.Count > 0) ShowRun(); };
        txtSearch.TextChanged += (_, _) => { searchTimer.Stop(); searchTimer.Start(); };
        searchTimer.Tick += (_, _) => { searchTimer.Stop(); ApplyFilter(); };
        txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down) { grid.Focus(); e.Handled = true; }
            if (e.KeyCode == Keys.Escape) { txtSearch.Clear(); e.SuppressKeyPress = true; }
        };
        cmbConf.SelectedIndexChanged += (_, _) => ApplyFilter();
        chkSelected.CheckedChanged += (_, _) => ApplyFilter();
        btnFav.Click += (_, _) => AddFavorites();
        btnClear.Click += (_, _) => ClearSelection();
        btnLoad.Click += (_, _) => LoadEcu();
        btnSave.Click += (_, _) => SaveEcu();
        btnReport.Click += (_, _) => SaveReport();

        grid.CellValueNeeded += Grid_CellValueNeeded;
        grid.CellValuePushed += Grid_CellValuePushed;
        grid.CellFormatting += Grid_CellFormatting;
        grid.CellToolTipTextNeeded += Grid_CellToolTipTextNeeded;
        grid.ColumnHeaderMouseClick += (_, e) => SortBy(grid.Columns[e.ColumnIndex].Name);
        grid.CellMouseClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.Button == MouseButtons.Left && grid.Columns[e.ColumnIndex].Name == "use")
                Toggle(new[] { view[e.RowIndex] });
        };
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].Name is not ("use" or "comment"))
                Toggle(new[] { view[e.RowIndex] });
        };
        grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Space && !grid.IsCurrentCellInEditMode)
            {
                Toggle(grid.SelectedRows.Cast<DataGridViewRow>().Select(r => view[r.Index]).ToList());
                e.Handled = e.SuppressKeyPress = true;
            }
        };

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.F) { txtSearch.Focus(); txtSearch.SelectAll(); e.SuppressKeyPress = true; }
            if (e.Control && e.KeyCode == Keys.S) { SaveEcu(); e.SuppressKeyPress = true; }
        };
        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };
        DragDrop += async (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
            var f = files[0];
            if (Path.GetExtension(f).Equals(".ecu", StringComparison.OrdinalIgnoreCase)) { LoadEcu(f); return; }
            txtBin.Text = f;
            await Analyze();
        };
    }

    // --- references and analysis ---------------------------------------------------------------------

    void DiscoverRefs()
    {
        var dirs = References.DefaultDirs().ToList();
        refs = References.Discover(dirs);
        cmbRef.Items.Clear();
        cmbRef.Items.Add(refs.Count > 1 ? $"Auto - best of {refs.Count}" : "Auto");
        foreach (var r in refs) cmbRef.Items.Add(r.Name);
        cmbRef.SelectedIndex = 0;
        if (refs.Count == 0)
        {
            lblRefFiles.Text = "";
            lblWarn.Text = "No references found. Put a bin + A2L pair in a folder under \"references\" next to the program, " +
                           $"e.g. references\\359462\\1xEbvsde.bin + 1xEbvsde.a2l  ({Path.Combine(AppContext.BaseDirectory, "references")})";
            btnAnalyze.Enabled = false;
        }
        else
        {
            lblRefFiles.Text = string.Join("   ", refs.Select(r => $"{r.Name}: {Path.GetFileName(r.BinPath)} + {Path.GetFileName(r.A2lPath)}"));
            tip.SetToolTip(lblRefFiles, string.Join("\n", refs.Select(r => $"{r.Name}\n  {r.BinPath}\n  {r.A2lPath}")));
        }
        status.Text = $"{refs.Count} reference(s) found";
    }

    void Browse()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Open ME7 flash", Filter = "Flash images (*.bin;*.ori;*.mod)|*.bin;*.ori;*.mod|All files (*.*)|*.*",
        };
        if (File.Exists(txtBin.Text)) dlg.InitialDirectory = Path.GetDirectoryName(Path.GetFullPath(txtBin.Text));
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        txtBin.Text = dlg.FileName;
        _ = Analyze();
    }

    async Task Analyze()
    {
        var path = txtBin.Text.Trim().Trim('"');
        if (refs.Count == 0) return;
        if (!File.Exists(path))
        {
            MessageBox.Show(this, $"File not found:\n{path}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SetBusy(true, $"Analysing {Path.GetFileName(path)} against {refs.Count} reference(s)…");
        try
        {
            var refsNow = refs.ToList();
            (runs, targetDpp) = await Task.Run(() =>
            {
                var t = new Image(BinIo.Load(path));
                return (refsNow.AsParallel().AsOrdered().Select(r => References.Run(r, t)).ToList(), t.Dpp);
            });
            analysedBin = path;
            if (sel.Count == 0) AddFavorites(silent: true);
            ShowRun();
            status.Text = $"Analysed {path}";
        }
        catch (Exception ex)
        {
            status.Text = "Analysis failed";
            MessageBox.Show(this, ex.Message, "Analysis failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    void SetBusy(bool busy, string? text)
    {
        progress.Visible = busy;
        btnAnalyze.Enabled = btnBrowse.Enabled = txtBin.Enabled = !busy && refs.Count > 0;
        UseWaitCursor = busy;
        if (text is not null) status.Text = text;
        UpdateButtons();
    }

    /// <summary>Shows the run picked in the Reference box (Auto = most code lined up).</summary>
    void ShowRun()
    {
        var best = runs.OrderByDescending(r => r.Score).First();
        run = cmbRef.SelectedIndex <= 0 ? best : runs.First(r => r.Ref == refs[cmbRef.SelectedIndex - 1]);
        var byName = run.Found.ToDictionary(f => f.Name);
        rows = run.Meas.Values.Select(m => new Row(m, byName.GetValueOrDefault(m.Name))).ToList();

        string Pct(double x) => (100 * x).ToString("F1", CultureInfo.InvariantCulture) + "%";
        int Cnt(Conf c) => run.Found.Count(f => f.Conf == c);
        var st = run.Stats;
        var how = cmbRef.SelectedIndex <= 0 ? (runs.Count > 1 ? "best match" : "only reference") : "chosen";
        lblSummary.Text =
            $"Using reference {run.Ref.Name} ({how}): {Path.GetFileName(run.Ref.BinPath)} + {Path.GetFileName(run.Ref.A2lPath)}  ·  " +
            $"code aligned {st.Aligned:N0}/{st.RefInsns:N0} instructions ({Pct(run.Score)})  ·  " +
            $"variables found {run.Found.Count:N0}/{run.Meas.Count:N0}: high {Cnt(Conf.High):N0}, medium {Cnt(Conf.Medium):N0}, " +
            $"inferred {Cnt(Conf.Inferred):N0}, low {Cnt(Conf.Low):N0}";
        if (runs.Count > 1)
            lblSummary.Text += "\nAll references: " + string.Join("   ",
                runs.OrderByDescending(r => r.Score).Select(r => $"{r.Ref.Name} {Pct(r.Score)}{(r == run ? " (shown)" : "")}"));
        tip.SetToolTip(lblSummary, $"{run.Ref.BinPath}\n{run.Ref.A2lPath}");

        var warn = new List<string>();
        if (run.Score < 0.3)
            warn.Add("Less than 30% of the code lined up - this flash is probably not close enough to the reference; don't trust the addresses.");
        if (!run.Image.Dpp.SequenceEqual(targetDpp))
            warn.Add($"DPP setup differs: reference [{string.Join(", ", run.Image.Dpp)}], this flash [{string.Join(", ", targetDpp)}].");
        lblWarn.Text = string.Join("\n", warn);
        lblWarn.Visible = warn.Count > 0;

        ApplyFilter();
    }

    // --- list ----------------------------------------------------------------------------------------

    void ApplyFilter()
    {
        var terms = txtSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var (_, min, notFound) = ConfFilters[Math.Max(0, cmbConf.SelectedIndex)];
        var onlyMissing = min is null && !notFound;
        IEnumerable<Row> q = rows.Where(r =>
            (r.F is null ? notFound || onlyMissing : !onlyMissing && (min is null || r.F.Conf >= min)) &&
            (!chkSelected.Checked || sel.Contains(r.Name)) &&
            terms.All(t => Matches(r, t)));
        view = Sorted(q).ToList();

        var cur = grid.CurrentCell?.RowIndex is int ci && ci >= 0 && ci < grid.RowCount ? grid.CurrentCell.RowIndex : -1;
        grid.RowCount = view.Count;
        if (cur >= view.Count && view.Count > 0) grid.CurrentCell = grid.Rows[view.Count - 1].Cells["name"];
        grid.Invalidate();
        UpdateSelLabel();
    }

    bool Matches(Row r, string t)
    {
        bool C(string? s) => s?.Contains(t, StringComparison.OrdinalIgnoreCase) == true;
        return C(r.Name) || C(r.M.Desc) || C(r.M.Unit) || C(Comment(r)) ||
               (r.F is { } f && (C(FmtAddr(f.Addr)) || C(f.Note)));
    }

    IEnumerable<Row> Sorted(IEnumerable<Row> q)
    {
        Func<Row, object> key = sortCol switch
        {
            "use" => r => sel.Contains(r.Name) ? 0 : 1,
            "addr" => r => r.F?.Addr ?? int.MaxValue,
            "size" => r => r.M.Size,
            "mask" => r => r.F?.Bitmask ?? r.M.Bitmask,
            "conf" => r => r.F is null ? -1 : (int)r.F.Conf,
            "votes" => r => r.F is null ? -1 : int.Parse(r.F.Votes.Split('/')[0], CultureInfo.InvariantCulture),
            "ref" => r => r.M.Addr,
            "shift" => r => r.F is null ? int.MaxValue : r.F.Addr - r.F.RefAddr,
            "unit" => r => r.M.Unit.ToLowerInvariant(),
            "factor" => r => r.M.Factor,
            "offset" => r => r.M.Offset,
            "signed" => r => r.M.Signed ? 1 : 0,
            "comment" => r => Comment(r).ToLowerInvariant(),
            "note" => r => r.F?.Note.ToLowerInvariant() ?? "",
            _ => r => r.Name.ToLowerInvariant(),
        };
        var o = sortAsc ? q.OrderBy(key) : q.OrderByDescending(key);
        return o.ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
    }

    void SortBy(string col)
    {
        sortAsc = col == sortCol ? !sortAsc : col is not ("use" or "conf" or "votes");
        sortCol = col;
        foreach (DataGridViewColumn c in grid.Columns)
            c.HeaderCell.SortGlyphDirection = c.Name == col ? (sortAsc ? SortOrder.Ascending : SortOrder.Descending) : SortOrder.None;
        ApplyFilter();
    }

    string Comment(Row r) =>
        comments.TryGetValue(r.Name, out var c) ? c : FavComments.TryGetValue(r.Name, out var fc) ? fc : r.M.Desc;

    static string Num(double x) => x == 0 ? "0" : x.ToString("G9", CultureInfo.InvariantCulture);   // no "-0"

    void Grid_CellValueNeeded(object? sender, DataGridViewCellValueEventArgs e)
    {
        if (e.RowIndex >= view.Count) return;
        var r = view[e.RowIndex];
        var f = r.F;
        var m = r.M;
        e.Value = grid.Columns[e.ColumnIndex].Name switch
        {
            "use" => sel.Contains(r.Name),
            "name" => r.Name,
            "addr" => f is null ? "-" : FmtAddr(f.Addr),
            "size" => m.Size,
            "mask" => (f?.Bitmask ?? m.Bitmask) is var b and not 0 ? $"0x{b:X4}" : "",
            "conf" => f is null ? "not found" : f.Conf.ToString().ToLowerInvariant(),
            "votes" => f?.Votes ?? "",
            "ref" => FmtAddr(m.Addr),
            "shift" => f is null ? "" : Delta(f.Addr - f.RefAddr),
            "unit" => m.Unit,
            "factor" => Num(m.Factor),
            "offset" => Num(m.Offset),
            "signed" => m.Signed ? "yes" : "",
            "comment" => Comment(r),
            "note" => f?.Note ?? "",
            _ => null,
        };
    }

    void Grid_CellValuePushed(object? sender, DataGridViewCellValueEventArgs e)
    {
        if (grid.Columns[e.ColumnIndex].Name != "comment" || e.RowIndex >= view.Count) return;
        var r = view[e.RowIndex];
        var v = (e.Value as string ?? "").Replace(',', ' ').Replace(';', ' ').Trim();
        comments.Remove(r.Name);
        if (v.Length > 0 && v != Comment(r)) comments[r.Name] = v;
    }

    void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex >= view.Count || e.CellStyle is null) return;
        var r = view[e.RowIndex];
        var col = grid.Columns[e.ColumnIndex].Name;
        if (r.F is null)
        {
            e.CellStyle.ForeColor = SystemColors.GrayText;
            return;
        }
        if (col == "conf")
        {
            (e.CellStyle.BackColor, e.CellStyle.ForeColor) = r.F.Conf switch
            {
                Conf.High => (Color.FromArgb(0xDC, 0xF2, 0xDC), Color.FromArgb(0x1E, 0x5E, 0x1E)),
                Conf.Medium => (Color.FromArgb(0xE6, 0xEF, 0xFA), Color.FromArgb(0x1F, 0x4E, 0x8C)),
                Conf.Inferred => (Color.FromArgb(0xFB, 0xF0, 0xD5), Color.FromArgb(0x7A, 0x55, 0x00)),
                _ => (Color.FromArgb(0xF9, 0xDE, 0xDC), Color.FromArgb(0x9B, 0x1C, 0x1C)),
            };
        }
        else if (col == "name" && sel.Contains(r.Name))
        {
            e.CellStyle.Font = new Font(grid.Columns["name"]!.DefaultCellStyle.Font ?? grid.Font, FontStyle.Bold);
        }
        else if (col == "comment" && !comments.ContainsKey(r.Name) && !FavComments.ContainsKey(r.Name))
        {
            e.CellStyle.ForeColor = SystemColors.GrayText;     // the A2L description, not edited
        }
    }

    void Grid_CellToolTipTextNeeded(object? sender, DataGridViewCellToolTipTextNeededEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
        var r = view[e.RowIndex];
        var f = r.F;
        e.ToolTipText = $"{r.Name}  ({r.M.Type})\n{r.M.Desc}\n\n" +
                        (f is null
                            ? $"Not found in this flash.\nReference {run?.Ref.Name}: {FmtAddr(r.M.Addr)}"
                            : $"Address {FmtAddr(f.Addr)}   confidence {f.Conf.ToString().ToLowerInvariant()}   votes {f.Votes}\n" +
                              $"Reference {run?.Ref.Name}: {FmtAddr(f.RefAddr)}   shift {Delta(f.Addr - f.RefAddr)}" +
                              (f.Note.Length > 0 ? $"\n{f.Note}" : "")) +
                        "\n\nClick the Log box, double-click the row or press Space to select.";
    }

    // --- selection -----------------------------------------------------------------------------------

    void Toggle(IList<Row> rs)
    {
        var selectable = rs.Where(r => r.F is not null || sel.Contains(r.Name)).ToList();
        if (selectable.Count == 0)
        {
            status.Text = "Variables that weren't found in this flash can't be logged";
            return;
        }
        var on = selectable.Any(r => !sel.Contains(r.Name));
        foreach (var r in selectable) SetSelected(r.Name, on);
        grid.Invalidate();
        UpdateSelLabel();
    }

    void SetSelected(string name, bool on)
    {
        if (on && sel.Add(name)) selOrder.Add(name);
        if (!on && sel.Remove(name)) selOrder.Remove(name);
    }

    void AddFavorites(bool silent = false)
    {
        foreach (var (n, _) in Favorites.List) SetSelected(n, true);
        if (!silent) { grid.Invalidate(); UpdateSelLabel(); }
    }

    void ClearSelection()
    {
        if (sel.Count > 0 && MessageBox.Show(this, $"Unselect all {sel.Count} variables?", Text,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        sel.Clear();
        selOrder.Clear();
        ApplyFilter();
    }

    void LoadEcu(string? path = null)
    {
        if (path is null)
        {
            using var dlg = new OpenFileDialog { Title = "Select the variables of a .ecu file", Filter = "VolvoLogger variables (*.ecu)|*.ecu|All files (*.*)|*.*" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            path = dlg.FileName;
        }
        List<(string Name, string Comment)> items;
        try { items = ReadNames(path); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Can't read .ecu", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

        // .ecu names drop the array suffix _A (dwkrz_0_A -> dwkrz_0)
        var known = rows.Select(r => r.Name).ToHashSet();
        var byEcu = new Dictionary<string, string>();
        foreach (var n in known) byEcu.TryAdd(EcuName(n), n);
        var missing = new List<string>();
        var added = 0;
        foreach (var (n, c) in items)
        {
            var name = known.Count == 0 || known.Contains(n) ? n : byEcu.GetValueOrDefault(n);
            if (name is null) { missing.Add(n); continue; }
            SetSelected(name, true);
            added++;
            if (c.Length > 0 && (rows.FirstOrDefault(r => r.Name == name)?.M.Desc ?? "") != c) comments[name] = c;
        }
        ApplyFilter();
        status.Text = $"Selected {added} variable(s) from {Path.GetFileName(path)}";
        if (missing.Count > 0)
            MessageBox.Show(this, $"{missing.Count} name(s) aren't in the reference A2L and were skipped:\n\n{string.Join(", ", missing.Take(40))}" +
                                  (missing.Count > 40 ? ", …" : ""), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    void UpdateSelLabel()
    {
        var shown = rows.Count == 0 ? "" : $"Showing {view.Count:N0} of {rows.Count:N0}  ·  ";
        lblSel.Text = $"{shown}{sel.Count} selected for the .ecu";
        if (sel.Count > 64) lblSel.Text += "  - VolvoLogger registers every line with the ECU; ~30-40 is a sensible log";
        lblSel.ForeColor = sel.Count > 64 ? Color.DarkOrange : SystemColors.ControlText;
        UpdateButtons();
    }

    void UpdateButtons()
    {
        var ready = run is not null && !progress.Visible;
        btnSave.Enabled = ready && sel.Count > 0;
        btnReport.Enabled = ready;
        btnLoad.Enabled = !progress.Visible;
    }

    // --- output --------------------------------------------------------------------------------------

    void SaveEcu()
    {
        if (run is null || sel.Count == 0) return;
        grid.EndEdit();
        var byName = rows.ToDictionary(r => r.Name);
        var chosen = selOrder.Select(n => byName.GetValueOrDefault(n)).ToList();
        var missing = selOrder.Where(n => byName.GetValueOrDefault(n)?.F is null).ToList();
        var write = chosen.Where(r => r?.F is not null).Select(r => r!).ToList();
        var low = write.Where(r => r.F!.Conf == Conf.Low).Select(r => r.Name).ToList();
        var inferred = write.Where(r => r.F!.Conf == Conf.Inferred).Select(r => r.Name).ToList();

        if (write.Count == 0)
        {
            MessageBox.Show(this, "None of the selected variables were found in this flash.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var notes = new List<string>();
        if (missing.Count > 0) notes.Add($"Not found in this flash, left out ({missing.Count}): {Short(missing)}");
        if (low.Count > 0) notes.Add($"LOW confidence - the address may be wrong ({low.Count}): {Short(low)}");
        if (inferred.Count > 0) notes.Add($"Inferred from neighbours, never seen accessed ({inferred.Count}): {Short(inferred)}");
        if (notes.Count > 0 &&
            MessageBox.Show(this, string.Join("\n\n", notes) + $"\n\nWrite {write.Count} variable(s) anyway?", "Check selection",
                MessageBoxButtons.OKCancel, low.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information) != DialogResult.OK)
            return;

        using var dlg = new SaveFileDialog
        {
            Title = "Create VolvoLogger variables file", Filter = "VolvoLogger variables (*.ecu)|*.ecu", DefaultExt = "ecu",
            FileName = analysedBin is null ? "variables.ecu" : Path.GetFileNameWithoutExtension(analysedBin) + ".ecu",
            InitialDirectory = analysedBin is null ? "" : Path.GetDirectoryName(Path.GetFullPath(analysedBin)),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            Write(dlg.FileName, write.Select(r => r.F!), write.ToDictionary(r => r.Name, Comment));
            status.Text = $"Wrote {dlg.FileName} ({write.Count} variables, reference {run.Ref.Name}).   " +
                          $"VolvoLogger.exe -f P2 --variables \"{Path.GetFileName(dlg.FileName)}\" -o log.csv";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Can't write .ecu", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    static string Short(List<string> names) => string.Join(", ", names.Take(15)) + (names.Count > 15 ? ", …" : "");

    void SaveReport()
    {
        if (run is null) return;
        using var dlg = new SaveFileDialog
        {
            Title = "Save report of every variable found", Filter = "CSV (*.csv)|*.csv", DefaultExt = "csv",
            FileName = analysedBin is null ? "report.csv" : Path.GetFileNameWithoutExtension(analysedBin) + "_report.csv",
            InitialDirectory = analysedBin is null ? "" : Path.GetDirectoryName(Path.GetFullPath(analysedBin)),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            WriteReport(dlg.FileName, run.Found);
            status.Text = $"Wrote {dlg.FileName} ({run.Found.Count} variables)";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Can't write report", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
