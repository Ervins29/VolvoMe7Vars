namespace Me7Vars.Gui;

// me7vars-gui - browse every RAM variable found in a Volvo ME7.0 flash, pick the ones to log
// and write them as a .ecu variables file for VolvoTools VolvoLogger.
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}
