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
        if (busy || IsListeningOnce)
            return;
        Profile p = Read();
        string task = prompt.Text.Trim();
        bool control = Controlling && !test;
        bool realTask = !test && p.vendor != "fake";
        bool preview = Get<System.Windows.Controls.ComboBox>("Mode").SelectedIndex == 2;
        if (realTask && task == "")
        {
            prompt.Focus();
            return;
        }
        if (realTask)
        {
            if (!SetWindowDisplayAffinity(mainHandle, 0x11))
            {
                Log(T("Cannot exclude this window from capture. No image sent.",
                      "无法从截屏中排除本窗口，本次未发送图片。"));
                return;
            }
            Log("› " + task);
            prompt.Clear();
            ShowPanel(T("Reading screen…", "正在读取屏幕…"), true);
        }
        cancelled = false;
        SetBusy(true, T("Working…", "处理中…"));
        Log(names[vendor.SelectedIndex] + "  ·  " + (test ? T("Connection test", "连接测试") : p.model));
        bool ok = false;
        string reply = "";

        try
        {
            if (cancelled)
                return;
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
                var windowToken = Guid.NewGuid().ToString("N");
                var request = new { p.vendor, p.model,  p.url,   p.key,   task = task, test = test,
                                    zh = zh,  p.effort, control, preview, windowToken };
                byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(request) + "\n");
                await proc.StandardInput.BaseStream.WriteAsync(bytes, 0, bytes.Length);
                await proc.StandardInput.BaseStream.FlushAsync();
                string line;
                while ((line = await proc.StandardOutput.ReadLineAsync()) != null)
                {
                    if (control && line.StartsWith(windowToken, StringComparison.Ordinal))
                    {
                        var action = json.Deserialize<string[]>(line.Substring(windowToken.Length));
                        bool accepted = false;
                        if (!cancelled && action[0] == "minimize")
                        {
                            window.WindowState = WindowState.Minimized;
                            await Task.Delay(380);
                            accepted = !cancelled;
                        }
                        else if (!cancelled && action[0] == "launch" &&
                                 task.IndexOf(action[1], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            accepted = TryOpenApplication(action[1]);
                        }
                        if (!cancelled)
                        {
                            var ack = Encoding.ASCII.GetBytes(accepted ? "ok\n" : "no\n");
                            await proc.StandardInput.BaseStream.WriteAsync(ack, 0, ack.Length);
                            await proc.StandardInput.BaseStream.FlushAsync();
                        }
                    }
                    else if (test && p.vendor == "chatgpt" && line.StartsWith("EFFORTS="))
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
                    {
                        var safe = p.key == "" ? line : line.Replace(p.key, "***");
                        Log(safe);
                        if (realTask)
                        {
                            reply += safe + "\n";
                            ShowPanel(reply.Trim(), true);
                        }
                    }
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
            if (realTask)
                SetWindowDisplayAffinity(mainHandle, 0);
            ReleaseJob();
            string result = cancelled ? T("Stopped", "已停止") : ok ? T("Completed", "已完成") : T("Failed", "失败");
            SetBusy(false, result);
            Log(result);
            if (realTask)
                ShowPanel(cancelled || reply == "" ? result : reply.Trim(), false);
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
