using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

partial class Desktop
{
    // Only an exact, user-entered Start menu name can launch a local executable.
    // Never interpret model output as a path, shell command, URI or argument.
    bool TryOpenApplication(string task)
    {
        string name = null;
        foreach (var prefix in new[] { "打开", "启动", "open ", "launch " })
            if (task.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                name = task.Substring(prefix.Length).Trim().TrimEnd('。');
        if (String.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;
        string link = null;
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            string root = Environment.GetFolderPath(folder);
            if (!Directory.Exists(root))
                continue;
            link = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories)
                       .FirstOrDefault(file => String.Equals(Path.GetFileNameWithoutExtension(file), name,
                                                             StringComparison.OrdinalIgnoreCase));
            if (link != null)
                break;
        }
        if (link == null)
            return false;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        string path, args;
        try
        {
            dynamic shortcut = shell.CreateShortcut(link);
            try
            {
                path = shortcut.TargetPath;
                args = shortcut.Arguments;
            }
            finally
            {
                Marshal.ReleaseComObject(shortcut);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(shell);
        }
        if (!String.IsNullOrWhiteSpace(args) || String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
            path.StartsWith(@"\\") || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new InvalidOperationException(T("Only local programs without shortcut arguments can be launched.",
                                                  "仅支持启动不带快捷方式参数的本地程序。"));
        if (new[] { "cmd.exe", "powershell.exe", "pwsh.exe", "regedit.exe", "wscript.exe", "cscript.exe" }.Contains(
                Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException(T("Start system tools manually.", "请手动启动系统工具。"));
        {
            using (Process.Start(
                new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) }))
            {
            }
            Log(T("Launch requested · ", "已请求启动 · ") + name);
            ShowPanel(T("Launched · ", "已启动 · ") + name, false);
            SetBusy(false, T("Completed", "已完成"));
        }
        return true;
    }
}
