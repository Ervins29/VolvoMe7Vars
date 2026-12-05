using Me7Vars.Core;
using Me7Vars.Core.A2l;
using Me7Vars.Core.Analysis;
using Me7Vars.Core.Output;
using Me7Vars.Core.References;
using Me7Vars.Gui.Models;
using Me7Vars.Gui.Services;
using Me7Vars.Gui.Views;

namespace Me7Vars.Gui;

// me7vars-gui - browse every RAM variable found in a Volvo ME7.0 flash, pick the ones to log
// and write them as a .ecu variables file for VolvoTools VolvoLogger.
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // composition root: the only place that knows the concrete implementations
        IReferenceSource references = new FolderReferenceSource(FolderReferenceSource.DefaultDirs());
        IFlashAnalyzer analyzer = new FlashAnalyzer(new FlashLoader(), new A2lReader());
        ILoggingSetProvider loggingSet = new DefaultLoggingSet();

        Application.Run(new MainForm(
            references, analyzer, new CsvReportWriter(),
            new EcuExport(new EcuWriter()), new EcuImport(new EcuReader()),
            new VariableSelection(loggingSet), args.FirstOrDefault()));
    }
}
