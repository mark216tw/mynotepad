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
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

        var paths = new AppPaths();
        paths.EnsureDirectories();
        AppLogger.Initialize(paths.LogsDirectory);

        var sessionService = new SessionService(paths);
        var initialLaunch = args.Length > 0 ? SingleInstanceService.ParseArgs(args) : null;

        singleInstance.StartListening();

        MainForm? mainForm = null;

        Application.ThreadException += (_, e) =>
        {
            AppLogger.Error("Unhandled UI thread exception.", e.Exception);
            mainForm?.EmergencyFlushBackups();
            MessageBox.Show(
                $"發生未預期的錯誤，系統已嘗試自動備份未儲存內容。\n\n詳細記錄已寫入：\n{paths.LogsDirectory}\n\n{e.Exception.Message}",
                "MyNotepad 錯誤",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var ex = e.ExceptionObject as Exception;
            AppLogger.Error("Unhandled AppDomain exception.", ex);
            mainForm?.EmergencyFlushBackups();
        };

        using (mainForm = new MainForm(paths, sessionService, singleInstance, initialLaunch))
        {
            Application.Run(mainForm);
        }
    }
}
