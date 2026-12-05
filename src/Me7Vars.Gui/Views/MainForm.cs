using System.Globalization;
using Me7Vars.Core;
using Me7Vars.Gui.Models;
using Me7Vars.Gui.Services;

namespace Me7Vars.Gui.Views;

/// <summary>
/// Main window: pick a flash, analyse it, browse and select variables, create the .ecu.
/// Depends only on Core abstractions and the GUI services; the work is done by them.
/// </summary>
sealed class MainForm : Form
{
    readonly IReferenceSource referenceSource;
    readonly IFlashAnalyzer analyzer;
    readonly IReportWriter reportWriter;
    readonly EcuExport ecuExport;
    readonly EcuImport ecuImport;
    readonly VariableSelection sel;

    readonly TextBox txtBin = new() { Dock = DockStyle.Fill, PlaceholderText = "Flash to analyse (.bin) - or drop it on the window" };
    readonly Button btnBrowse = new() { Text = "Browse…", AutoSize = true };
    readonly Button btnAnalyze = new() { Text = "Analyze", AutoSize = true };
    readonly ComboBox cmbRef = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    readonly Label lblRefFiles = new() { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };
    readonly Label lblSummary = new() { AutoSize = true, Text = "Pick a flash and press Analyze." };
    readonly Label lblWarn = new() { AutoSize = true, ForeColor = Color.Firebrick };
    readonly TextBox txtSearch = new() { Width = 300, PlaceholderText = "name, description, unit or address" };
    readonly ComboBox cmbShow = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    readonly CheckBox chkSelected = new() { Text = "Selected only", AutoSize = true, Anchor = AnchorStyles.Left };
    readonly Button btnFav = new() { Text = "Add logging set", AutoSize = true };
    readonly Button btnClear = new() { Text = "Clear selection", AutoSize = true };
    readonly Button btnLoad = new() { Text = "Load .ecu…", AutoSize = true };
    readonly Button btnSave = new() { Text = "Create .ecu…", AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont!, FontStyle.Bold) };
    readonly Button btnReport = new() { Text = "Save report…", AutoSize = true };
    readonly Label lblSel = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    readonly VariableGrid grid;
    readonly ToolStripStatusLabel status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    readonly ToolStripProgressBar progress = new() { Style = ProgressBarStyle.Marquee, Visible = false };
    readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 150 };
    readonly ToolTip tip = new();

    IReadOnlyList<Reference> refs = Array.Empty<Reference>();
    AnalysisResult? result;
    ReferenceRun? run;
    List<VariableRow> rows = new(), view = new();
    SortColumn sortCol = SortColumn.Name;
    bool sortAsc = true;

    public MainForm(IReferenceSource referenceSource, IFlashAnalyzer analyzer, IReportWriter reportWriter,
                    EcuExport ecuExport, EcuImport ecuImport, VariableSelection selection, string? startBin)
    {
        this.referenceSource = referenceSource;
        this.analyzer = analyzer;
        this.reportWriter = reportWriter;
        this.ecuExport = ecuExport;
        this.ecuImport = ecuImport;
        sel = selection;
        grid = new VariableGrid(sel) { Dock = DockStyle.Fill };

        Text = "me7vars - ME7.0 logging variables";
        Width = 1350;
        Height = 820;
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        Font = SystemFonts.MessageBoxFont!;

        BuildLayout();
        Wire();
        LoadReferences();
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
        static Label L(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left };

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

        var filter = Flow(L("Search"), txtSearch, L("  Show"), cmbShow, chkSelected, btnFav, btnClear, btnLoad);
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

        Controls.Add(grid);       // docking goes from the last added control inwards
        Controls.Add(bottom);
        Controls.Add(filter);
        Controls.Add(top);
        Controls.Add(strip);

        cmbShow.Items.AddRange(Visibility.All.Cast<object>().ToArray());
        cmbShow.SelectedIndex = 0;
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

    void Wire()
    {
        btnBrowse.Click += (_, _) => Browse();
        btnAnalyze.Click += async (_, _) => await Analyze();
        txtBin.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Analyze(); } };
        cmbRef.SelectedIndexChanged += (_, _) => { if (result is not null) ShowRun(); };
        txtSearch.TextChanged += (_, _) => { searchTimer.Stop(); searchTimer.Start(); };
        searchTimer.Tick += (_, _) => { searchTimer.Stop(); ApplyFilter(); };
        txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down) { grid.Focus(); e.Handled = true; }
            if (e.KeyCode == Keys.Escape) { txtSearch.Clear(); e.SuppressKeyPress = true; }
        };
        cmbShow.SelectedIndexChanged += (_, _) => ApplyFilter();
        chkSelected.CheckedChanged += (_, _) => ApplyFilter();
        btnFav.Click += (_, _) => sel.AddDefaults();
        btnClear.Click += (_, _) => ClearSelection();
        btnLoad.Click += (_, _) => LoadEcu();
        btnSave.Click += (_, _) => SaveEcu();
        btnReport.Click += (_, _) => SaveReport();

        sel.Changed += () => { grid.Invalidate(); UpdateSelLabel(); };
        grid.ToggleRequested += Toggle;
        grid.SortRequested += SortBy;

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

    void LoadReferences()
    {
        refs = referenceSource.GetReferences();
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
            var refsNow = refs;
            result = await Task.Run(() => analyzer.Analyze(path, refsNow));
            if (sel.Count == 0) sel.AddDefaults();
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
        if (result is null) return;
        run = cmbRef.SelectedIndex <= 0 ? result.Best : result.Runs.First(r => r.Ref == refs[cmbRef.SelectedIndex - 1]);
        rows = VariableRow.From(run);

        static string Pct(double x) => (100 * x).ToString("F1", CultureInfo.InvariantCulture) + "%";
        var found = run.Found;
        int Cnt(Conf c) => found.Count(f => f.Conf == c);
        var st = run.Stats;
        var how = cmbRef.SelectedIndex <= 0 ? (result.Runs.Count > 1 ? "best match" : "only reference") : "chosen";
        lblSummary.Text =
            $"Using reference {run.Ref.Name} ({how}): {Path.GetFileName(run.Ref.BinPath)} + {Path.GetFileName(run.Ref.A2lPath)}  ·  " +
            $"code aligned {st.Aligned:N0}/{st.RefInsns:N0} instructions ({Pct(run.Score)})  ·  " +
            $"variables found {found.Count:N0}/{run.Meas.Count:N0}: high {Cnt(Conf.High):N0}, medium {Cnt(Conf.Medium):N0}, " +
            $"inferred {Cnt(Conf.Inferred):N0}, low {Cnt(Conf.Low):N0}";
        if (result.Runs.Count > 1)
            lblSummary.Text += "\nAll references: " + string.Join("   ",
                result.Runs.OrderByDescending(r => r.Score).Select(r => $"{r.Ref.Name} {Pct(r.Score)}{(r == run ? " (shown)" : "")}"));
        tip.SetToolTip(lblSummary, $"{run.Ref.BinPath}\n{run.Ref.A2lPath}");

        var warn = new List<string>();
        if (run.Score < 0.3)
            warn.Add("Less than 30% of the code lined up - this flash is probably not close enough to the reference; don't trust the addresses.");
        if (!run.Dpp.SequenceEqual(result.TargetDpp))
            warn.Add($"DPP setup differs: reference [{string.Join(", ", run.Dpp)}], this flash [{string.Join(", ", result.TargetDpp)}].");
        lblWarn.Text = string.Join("\n", warn);
        lblWarn.Visible = warn.Count > 0;

        ApplyFilter();
    }

    // --- list ----------------------------------------------------------------------------------------

    void ApplyFilter()
    {
        var query = new VariableQuery(txtSearch.Text, (Visibility)(cmbShow.SelectedItem ?? Visibility.All[0]),
                                      chkSelected.Checked, sortCol, sortAsc);
        view = query.Apply(rows, sel);
        grid.Show(view, run?.Ref.Name);
        UpdateSelLabel();
    }

    void SortBy(SortColumn col)
    {
        // first click on these sorts the interesting end first
        sortAsc = col == sortCol ? !sortAsc : col is not (SortColumn.Use or SortColumn.Conf or SortColumn.Votes);
        sortCol = col;
        grid.ShowSort(col, sortAsc);
        ApplyFilter();
    }

    void Toggle(IReadOnlyList<VariableRow> rs)
    {
        var selectable = rs.Where(r => r.F is not null || sel.Contains(r.Name)).Select(r => r.Name).ToList();
        if (selectable.Count == 0)
        {
            status.Text = "Variables that weren't found in this flash can't be logged";
            return;
        }
        sel.Toggle(selectable);
    }

    void ClearSelection()
    {
        if (sel.Count > 0 && MessageBox.Show(this, $"Unselect all {sel.Count} variables?", Text,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        sel.Clear();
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
        try
        {
            var (added, missing) = ecuImport.Import(path, rows, sel);
            ApplyFilter();
            status.Text = $"Selected {added} variable(s) from {Path.GetFileName(path)}";
            if (missing.Count > 0)
                MessageBox.Show(this, $"{missing.Count} name(s) aren't in the reference A2L and were skipped:\n\n{Short(missing, 40)}",
                                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Can't read .ecu", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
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
        var plan = EcuExport.Plan(rows, sel);
        if (plan.Entries.Count == 0)
        {
            MessageBox.Show(this, "None of the selected variables were found in this flash.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (plan.NeedsConfirmation)
        {
            var notes = new List<string>();
            if (plan.Missing.Count > 0) notes.Add($"Not found in this flash, left out ({plan.Missing.Count}): {Short(plan.Missing)}");
            if (plan.Low.Count > 0) notes.Add($"LOW confidence - the address may be wrong ({plan.Low.Count}): {Short(plan.Low)}");
            if (plan.Inferred.Count > 0) notes.Add($"Inferred from neighbours, never seen accessed ({plan.Inferred.Count}): {Short(plan.Inferred)}");
            if (MessageBox.Show(this, string.Join("\n\n", notes) + $"\n\nWrite {plan.Entries.Count} variable(s) anyway?", "Check selection",
                    MessageBoxButtons.OKCancel, plan.Low.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information) != DialogResult.OK)
                return;
        }

        using var dlg = new SaveFileDialog
        {
            Title = "Create VolvoLogger variables file", Filter = "VolvoLogger variables (*.ecu)|*.ecu", DefaultExt = "ecu",
            FileName = TargetStem("variables") + ".ecu", InitialDirectory = TargetDir(),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            ecuExport.Write(dlg.FileName, plan);
            status.Text = $"Wrote {dlg.FileName} ({plan.Entries.Count} variables, reference {run.Ref.Name}).   " +
                          $"VolvoLogger.exe -f P2 --variables \"{Path.GetFileName(dlg.FileName)}\" -o log.csv";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Can't write .ecu", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    void SaveReport()
    {
        if (run is null) return;
        using var dlg = new SaveFileDialog
        {
            Title = "Save report of every variable found", Filter = "CSV (*.csv)|*.csv", DefaultExt = "csv",
            FileName = TargetStem("report") + "_report.csv", InitialDirectory = TargetDir(),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            reportWriter.Write(dlg.FileName, run.Found);
            status.Text = $"Wrote {dlg.FileName} ({run.Found.Count} variables)";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Can't write report", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    string TargetStem(string fallback) => result is null ? fallback : Path.GetFileNameWithoutExtension(result.TargetPath);

    string TargetDir() => result is null ? "" : Path.GetDirectoryName(Path.GetFullPath(result.TargetPath)) ?? "";

    static string Short(IReadOnlyList<string> names, int max = 15) =>
        string.Join(", ", names.Take(max)) + (names.Count > max ? ", …" : "");
}
