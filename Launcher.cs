using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Threading.Tasks;

partial class Desktop
{
    // Only an exact, user-entered Start menu name can launch a local executable.
    // Never interpret model output as a path, shell command, URI or argument.
    static string ResolveApplication(string name)
    {
        if (String.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;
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
            return null;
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
        return path;
    }

    async Task<bool> OpenApplication(string path, string action)
    {
        if (path == null)
            return false;
        if (action != "verify")
        {
            using (Process.Start(
                new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) }))
            {
            }
        }
        for (int i = 0; i < 40 && !cancelled; ++i)
        {
            await System.Threading.Tasks.Task.Delay(200);
            if (IsForegroundApplication(path))
            {
                await System.Threading.Tasks.Task.Delay(400);
                if (!cancelled && IsForegroundApplication(path))
                    return true;
            }
        }
        return false;
    }

    static string[] AppNames(string task)
    {
        return new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }
            .Select(folder => Environment.GetFolderPath(folder)).Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.lnk", SearchOption.AllDirectories))
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Where(name => name.Length > 0 && task.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(name => name.Length).Take(6).ToArray();
    }

    static object[] ApplicationOptions(string task)
    {
        try
        {
            return AppNames(task).Select(name => {
                string path = null;
                try { path = ResolveApplication(name); }
                catch (InvalidOperationException) { }
                return (object)new { name, taskbar = TaskbarPoint(name) != null, shortcut = path != null };
            }).ToArray();
        }
        catch (IOException) { return new object[0]; }
        catch (UnauthorizedAccessException) { return new object[0]; }
        catch (COMException) { return new object[0]; }
    }

    // Windows exposes the taskbar button's actual rectangle even at high DPI.
    // Return physical pixels and the display size so the worker can scale to its frame.
    static string TaskbarPoint(string name)
    {
        IntPtr previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
        if (previous == IntPtr.Zero)
            return null;
        try
        {
            var bar = AutomationElement.RootElement.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ClassNameProperty, "Shell_TrayWnd"));
            if (bar == null)
                return null;
            var buttons = bar.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            int width = GetSystemMetrics(0), height = GetSystemMetrics(1);
            string point = null;
            foreach (AutomationElement button in buttons)
            {
                var info = button.Current;
                if (info.IsOffscreen || !info.IsEnabled || String.IsNullOrEmpty(info.Name) ||
                    !(info.ClassName.Contains("TaskListButton") || info.AutomationId.StartsWith("Appid:")))
                    continue;
                if (!String.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase) &&
                    !info.Name.StartsWith(name + " - ", StringComparison.OrdinalIgnoreCase))
                    continue;
                Rect r = info.BoundingRectangle;
                if (point != null || r.IsEmpty || r.Width < 8 || r.Height < 8 || r.Left < 0 || r.Top < 0 ||
                    r.Right > width || r.Bottom > height || !bar.Current.BoundingRectangle.Contains(r))
                    return null;
                point = String.Join(" ", "point", (int)(r.Left + r.Width / 2), (int)(r.Top + r.Height / 2),
                                    width, height);
            }
            return point;
        }
        catch (ElementNotAvailableException) { return null; }
        catch (COMException) { return null; }
        finally { SetThreadDpiAwarenessContext(previous); }
    }

    [DllImport("user32.dll")]
    static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")]
    static extern int GetSystemMetrics(int index);

    static bool IsForegroundApplication(string path)
    {
        int pid;
        if (GetWindowThreadProcessId(GetForegroundWindow(), out pid) == 0)
            return false;
        try
        {
            using (var process = Process.GetProcessById(pid))
            {
                string exe = process.MainModule.FileName;
                // Some launchers delegate to a versioned subdirectory.
                return String.Equals(Path.GetFileName(exe), Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)
                    && exe.StartsWith(Path.GetDirectoryName(path) + Path.DirectorySeparatorChar,
                                      StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out int processId);
}
