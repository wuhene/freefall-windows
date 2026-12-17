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
    Process liveProcess;
    string liveTask, liveReply;
    sealed class ChatTurn
    {
        public string request, app = "", answer = "", status = "incomplete";
    }
    readonly System.Collections.Generic.List<ChatTurn> conversation = new System.Collections.Generic.List<ChatTurn>();
    string contextProfile;
    ChatTurn pendingTurn;
    bool resetOnStop;

    void FinishTurn(string status)
    {
        if (pendingTurn == null)
            return;
        pendingTurn.status = status;
        if (status != "completed")
            pendingTurn.answer = "";
        conversation.Add(pendingTurn);
        if (conversation.Count > 6)
            conversation.RemoveAt(0);
        pendingTurn = null;
    }

    void NewConversation()
    {
        conversation.Clear();
        output.Clear();
        if (liveProcess != null)
        {
            resetOnStop = true;
            Cancel();
        }
        else if (panel != null)
            panel.Hide();
    }

    async Task Submit(Process client, object payload)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(payload) + "\n");
        await client.StandardInput.BaseStream.WriteAsync(bytes, 0, bytes.Length);
        await client.StandardInput.BaseStream.FlushAsync();
    }
    bool Controlling
    {
        get {
            return Get<System.Windows.Controls.ComboBox>("Mode").SelectedIndex == 1;
        }
    }

    async void Start(bool test)
    {
        if (busy || IsListeningOnce || (test && liveProcess != null))
            return;
        Profile p = Read();
        string task = prompt.Text.Trim();
        bool control = Controlling && !test;
        bool realTask = !test && p.vendor != "fake";
        bool preview = Get<System.Windows.Controls.ComboBox>("Mode").SelectedIndex == 2;
        bool live = realTask && Get<System.Windows.Controls.CheckBox>("Live").IsChecked == true;
        if (realTask && p.vendor == "gemini-live" && !live)
        {
            Log(T("Enable Live session for Gemini Live.", "请先勾选实时会话，再使用 Gemini Live。"));
            return;
        }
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
        var profile = json.Serialize(new[] { p.vendor, p.model, p.url });
        if (realTask && profile != contextProfile)
        {
            conversation.Clear();
            contextProfile = profile;
        }
        var history = realTask && p.vendor != "gemini-live" ? conversation.ToArray() : new ChatTurn[0];
        if (realTask && p.vendor != "gemini-live")
        {
            pendingTurn = new ChatTurn { request = task };
            if (history.Length > 0)
                Log(T("Prior turns · ", "上下文 · 最近 ") + history.Length + T("", " 轮"));
        }
        cancelled = false;
        SetBusy(true, T("Working…", "处理中…"));
        Log(names[vendor.SelectedIndex] + "  ·  " + (test ? T("Connection test", "连接测试") : p.model));
        liveReply = "";
        liveTask = task + "\n" + string.Join("\n", history.Select(t => t.app));
        if (liveProcess != null)
        {
            try { await Submit(liveProcess, new { task, history }); }
            catch (Exception e) { Log(e.Message); Cancel(); }
            return;
        }
        bool ok = false;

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
                bool autonomous = control && Get<System.Windows.Controls.CheckBox>("Autonomous").IsChecked == true;
                var request = new { history, autonomous, p.vendor, p.model,  p.url,   p.key,   task = task, test = test,
                                    zh = zh,  p.effort, control, preview, live, windowToken };
                if (live)
                    liveProcess = proc;
                await Submit(proc, request);
                string line;
                while ((line = await proc.StandardOutput.ReadLineAsync()) != null)
                {
                    if (realTask && line.StartsWith(windowToken, StringComparison.Ordinal))
                    {
                        var action = json.Deserialize<string[]>(line.Substring(windowToken.Length));
                        if (action[0] == "answer")
                        {
                            if (pendingTurn != null)
                                pendingTurn.answer = p.key == "" ? action[1] : action[1].Replace(p.key, "***");
                            continue;
                        }
                        if (live && action[0] == "ready")
                        {
                            if (!cancelled)
                            {
                                FinishTurn("completed");
                                SetBusy(false, T("● Live", "● 实时会话中"));
                                Log(T("Live · frame ", "实时会话 · 帧 ") + action[1]);
                                if (liveReply.Length > 0)
                                    ShowPanel(liveReply.Trim(), false);
                                prompt.Focus();
                            }
                            continue;
                        }
                        if (!control)
                            continue;
                        bool accepted = false;
                        string location = null;
                        if (action[0] == "options")
                        {
                            var taskText = liveTask;
                            var options = await Task.Run(() => ApplicationOptions(taskText));
                            if (!cancelled)
                                await Submit(proc, options);
                            continue;
                        }
                        if (!cancelled && action[0] == "minimize")
                        {
                            window.WindowState = WindowState.Minimized;
                            await Task.Delay(380);
                            accepted = !cancelled;
                        }
                        else if (!cancelled && (action[0] == "launch" ||
                                 action[0] == "taskbar" || action[0] == "verify") &&
                                 liveTask.IndexOf(action[1], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            var path = ResolveApplication(action[1]);
                            if (action[0] == "taskbar")
                            {
                                if (path != null && IsForegroundApplication(path))
                                    location = "active";
                                else
                                    location = await Task.Run(() => TaskbarPoint(action[1]));
                            }
                            else
                                accepted = await OpenApplication(path, action[0]);
                        }
                        if (pendingTurn != null && (accepted || location == "active") &&
                            (action[0] == "verify" || action[0] == "launch" || action[0] == "taskbar"))
                            pendingTurn.app = action[1];
                        if (!cancelled)
                        {
                            var ack = Encoding.ASCII.GetBytes((location ?? (accepted ? "ok" : "no")) + "\n");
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
                            liveReply += safe + "\n";
                            ShowPanel(liveReply.Trim(), busy);
                        }
                    }
                }
                await Task.Run(() => proc.WaitForExit());
                string stderr = await errors;
                ok = proc.ExitCode == 0;
                if (!ok && !cancelled && stderr.Length > 0 && liveReply.Length == 0)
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
            FinishTurn(cancelled ? "stopped" : ok ? "completed" : "failed");
            liveProcess = null;
            if (realTask)
                SetWindowDisplayAffinity(mainHandle, 0);
            ReleaseJob();
            string result = cancelled ? T("Stopped", "已停止") : ok ? T("Completed", "已完成") : T("Failed", "失败");
            SetBusy(false, result);
            if (resetOnStop)
            {
                resetOnStop = false;
                NewConversation();
            }
            else
            {
                Log(result);
                if (realTask)
                    ShowPanel(cancelled || liveReply == "" ? result : liveReply.Trim(), false);
            }
        }
    }

    async void Cancel()
    {
        cancelled = true;
        var client = liveProcess;
        if (client != null && !busy && !closing && vendor.SelectedIndex != 10)
        {
            SetBusy(true, T("Stopping…", "正在停止…"));
            // EOF lets the upstream client release held input and the SDK clean up.
            try { client.StandardInput.BaseStream.Close(); }
            catch (IOException) { ReleaseJob(); return; }
            await Task.Delay(1200);
            if (client != liveProcess)
                return;
        }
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
