using MyNotepad.Services;
using MyNotepad.UI;

namespace MyNotepad;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        EncodingService.EnsureCodePagesRegistered();

        using var singleInstance = new SingleInstanceService();
        if (!singleInstance.TryAcquirePrimary())
        {
            // Forward CLI file arguments to already-running primary instance and exit
            singleInstance.SendArgsToPrimary(args);
            return;
        }

        ApplicationConfiguration.Initialize();

        var paths = new AppPaths();
        var sessionService = new SessionService(paths);
        var initialLaunch = args.Length > 0 ? SingleInstanceService.ParseArgs(args) : null;

        singleInstance.StartListening();

        using var mainForm = new MainForm(paths, sessionService, singleInstance, initialLaunch);
        Application.Run(mainForm);
    }
}
