using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

partial class Desktop
{
    IntPtr job;
    bool Controlling
    {
        get {
            return Get<System.Windows.Controls.ComboBox>("Mode").SelectedIndex == 1;
        }
    }

    async void Start(bool test)
    {
        if (busy)
            return;
        Profile p = Read();
        string task = prompt.Text.Trim(), target = scope.Text.Trim();
        bool control = Controlling && !test;
        if (control)
        {
            if (p.vendor == "fake")
                return;
            try
            {
                if (TryOpenApplication(task))
                    return;
            }
            catch (Exception e)
            {
                Log(e.Message);
                return;
            }
            RefreshApps();
            if (!scope.Items.Contains(target))
            {
                Log(T("Select a visible target app first.", "请先从目标应用列表选择一个已打开的窗口。"));
                return;
            }
        }
        if (p.vendor != "fake" && !test)
        {
            if (task == "" || target == "")
            {
                Log(T("Enter a task and select a screen.", "请输入任务并选择共享范围。"));
                return;
            }
            string dest = p.vendor == "chatgpt" ? "ChatGPT · Codex"
                          : p.vendor == "harness"
                              ? T("DeepSeek Harness (may retain screenshots)", "DeepSeek Harness（可能保留截图）")
                              : p.url;
            if (MessageBox.Show(window,
                                (control
                                     ? T("Allow real clicks and typing in this app and share its screen and UI text?",
                                         "允许实际点击和输入，并向模型发送该应用画面和界面文本？")
                                     : T("Send the task, screen and UI text to this provider?",
                                         "确认向以下服务发送任务、画面和界面文本？")) +
                                    "\n\n" + target + "\n→ " + dest + "   " + p.model,
                                "Freefall", MessageBoxButton.OKCancel, MessageBoxImage.Question,
                                MessageBoxResult.Cancel) != MessageBoxResult.OK)
                return;
        }
        cancelled = false;
        SetBusy(true, T("Working…", "处理中…"));
        Log(names[vendor.SelectedIndex] + "  ·  " + (test ? T("Connection test", "连接测试") : p.model));
        bool ok = false;
        try
        {
            var info =
                new ProcessStartInfo(Path.Combine(root, @"brain\python\python.exe"), "-I -B -X utf8 -u bridge.py");
            info.WorkingDirectory = root;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
            info.StandardOutputEncoding = info.StandardErrorEncoding = Encoding.UTF8;
            using (var proc = Process.Start(info))
            {
                // The child waits on stdin until the process tree is bound to this window.
                job = NewJob(proc);
                var errors = proc.StandardError.ReadToEndAsync();
                var request =
                    new { p.vendor,    p.model, p.url,    p.key,  task = task, app = target == full ? "" : target,
                          test = test, zh = zh, p.effort, control };
                byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(request) + "\n");
                await proc.StandardInput.BaseStream.WriteAsync(bytes, 0, bytes.Length);
                proc.StandardInput.BaseStream.Close();
                string line;
                while ((line = await proc.StandardOutput.ReadLineAsync()) != null)
                {
                    if (test && p.vendor == "chatgpt" && line.StartsWith("EFFORTS="))
                        levels = json.Deserialize<System.Collections.Generic.Dictionary<string, string[]>>(
                            line.Substring(8));
                    else if (test && p.vendor == "chatgpt" && line.StartsWith("MODELS="))
                    {
                        string chosen = effort.Items.Count > 1 ? p.effort : pendingEffort;
                        models = json.Deserialize<string[]>(line.Substring(7));
                        string old = model.Text;
                        model.ItemsSource = models;
                        model.Text = old != "" ? old : models.FirstOrDefault() ?? "";
                        RefreshEfforts(chosen);
                        Log(T("Available models: ", "可用模型  ") + string.Join(", ", models));
                    }
                    else if (line != "")
                        Log(p.key == "" ? line : line.Replace(p.key, "***"));
                }
                await Task.Run(() => proc.WaitForExit());
                string stderr = await errors;
                ok = proc.ExitCode == 0;
                if (!ok && !cancelled && stderr.Length > 0)
                    Log(T("Runtime error. Check the installation.", "运行组件报错，请检查安装目录。"));
            }
        }
        catch (Exception e)
        {
            if (!cancelled)
                Log(e.Message);
        }
        finally
        {
            ReleaseJob();
            string result = cancelled ? T("Stopped", "已停止") : ok ? T("Completed", "已完成") : T("Failed", "失败");
            SetBusy(false, result);
            Log(result);
        }
    }

    void Cancel()
    {
        cancelled = true;
        ReleaseJob();
    }
    void ReleaseJob()
    {
        if (job != IntPtr.Zero)
        {
            CloseHandle(job);
            job = IntPtr.Zero;
        }
    }

    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, Windows x64.
    static IntPtr NewJob(Process p)
    {
        IntPtr handle = CreateJobObject(IntPtr.Zero, null);
        var limits = new byte[144];
        BitConverter.GetBytes(0x2000).CopyTo(limits, 16); // KILL_ON_JOB_CLOSE
        if (handle != IntPtr.Zero && SetInformationJobObject(handle, 9, limits, 144) &&
            AssignProcessToJobObject(handle, p.Handle))
            return handle;
        var error = new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        if (handle != IntPtr.Zero)
            CloseHandle(handle);
        if (!p.HasExited)
            p.Kill();
        throw error;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr CreateJobObject(IntPtr attr, string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] info, int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
}
