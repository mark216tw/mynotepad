using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MyNotepad.Services;

public sealed class ExplorerContextMenuService
{
    public const string DefaultShellKeyPath = @"Software\Classes\*\shell\MyNotepad";
    public const string MenuDisplayText = "以 MyNotepad 開啟";

    private const uint ShcneAssocChanged = 0x08000000;
    private const uint ShcnfIdList = 0x0000;

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    private readonly string _shellKeyPath;

    public ExplorerContextMenuService(string? shellKeyPath = null)
    {
        _shellKeyPath = string.IsNullOrWhiteSpace(shellKeyPath)
            ? DefaultShellKeyPath
            : shellKeyPath.Trim();
    }

    public string ShellKeyPath => _shellKeyPath;

    public static string GetCurrentExecutablePath()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            return Path.GetFullPath(processPath);
        }

        return Path.GetFullPath(Application.ExecutablePath);
    }

    public static string BuildCommand(string executablePath)
    {
        var fullPath = Path.GetFullPath(executablePath.Trim());
        return $"\"{fullPath}\" \"%1\"";
    }

    public static string BuildIconValue(string executablePath)
    {
        var fullPath = Path.GetFullPath(executablePath.Trim());
        return $"\"{fullPath}\",0";
    }

    public static string? ExtractExecutablePath(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        var trimmed = command.Trim();
        if (trimmed.StartsWith('"'))
        {
            var closingQuote = trimmed.IndexOf('"', 1);
            if (closingQuote > 1)
            {
                return trimmed[1..closingQuote];
            }
        }

        var firstSpace = trimmed.IndexOf(' ');
        return firstSpace > 0 ? trimmed[..firstSpace] : trimmed;
    }

    public bool IsRegistered()
    {
        try
        {
            using var cmdKey = Registry.CurrentUser.OpenSubKey($@"{_shellKeyPath}\command", writable: false);
            var cmdValue = cmdKey?.GetValue(null) as string;
            return !string.IsNullOrWhiteSpace(cmdValue);
        }
        catch
        {
            return false;
        }
    }

    public string? GetRegisteredExecutablePath()
    {
        try
        {
            using var cmdKey = Registry.CurrentUser.OpenSubKey($@"{_shellKeyPath}\command", writable: false);
            var cmdValue = cmdKey?.GetValue(null) as string;
            return ExtractExecutablePath(cmdValue);
        }
        catch
        {
            return null;
        }
    }

    public bool IsRegisteredForExecutable(string? executablePath = null)
    {
        var registered = GetRegisteredExecutablePath();
        if (string.IsNullOrWhiteSpace(registered))
        {
            return false;
        }

        var target = Path.GetFullPath((executablePath ?? GetCurrentExecutablePath()).Trim());
        try
        {
            return Path.GetFullPath(registered).Equals(target, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return registered.Equals(target, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void Register(string? executablePath = null, bool notifyShell = true)
    {
        var exePath = Path.GetFullPath((executablePath ?? GetCurrentExecutablePath()).Trim());

        using (var shellKey = Registry.CurrentUser.CreateSubKey(_shellKeyPath, writable: true))
        {
            shellKey.SetValue(null, MenuDisplayText, RegistryValueKind.String);
            shellKey.SetValue("Icon", BuildIconValue(exePath), RegistryValueKind.String);
            shellKey.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);

            using var cmdKey = shellKey.CreateSubKey("command", writable: true);
            cmdKey.SetValue(null, BuildCommand(exePath), RegistryValueKind.String);
        }

        if (notifyShell)
        {
            NotifyShellAssociationChanged();
        }
    }

    public void Unregister(bool notifyShell = true)
    {
        Registry.CurrentUser.DeleteSubKeyTree(_shellKeyPath, throwOnMissingSubKey: false);

        if (notifyShell)
        {
            NotifyShellAssociationChanged();
        }
    }

    private static void NotifyShellAssociationChanged()
    {
        try
        {
            SHChangeNotify(ShcneAssocChanged, ShcnfIdList, IntPtr.Zero, IntPtr.Zero);
        }
        catch
        {
            // Best-effort shell refresh
        }
    }
}
