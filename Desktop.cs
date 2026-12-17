using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;

partial class Desktop
{
    public class Profile
    {
        public string vendor, model, url, key, effort;
        public Profile()
        {
        }
        public Profile(string id, string endpoint = "", string name = "")
        {
            vendor = id;
            url = endpoint;
            model = name;
            key = "";
        }
    }

    public class Preferences
    {
        public int selected;
        public Dictionary<string, Profile> profiles = new Dictionary<string, Profile>();
    }

    static bool zh = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    static string T(string en, string cn)
    {
        return zh ? cn : en;
    }
    readonly string[] names = { "ChatGPT · Codex",  T("OpenAI compatible", "自定义 · OpenAI 兼容"),
                                "OpenAI",           "Anthropic",
                                "Gemini",           "OpenRouter",
                                "Ollama",           T("Offline demo", "离线演示"),
                                "DeepSeek Harness", "DeepSeek API", "Gemini Live" };
    readonly Profile[] defaults = { new Profile("chatgpt"),
                                    new Profile("openai-compatible", "http://localhost:8000/v1"),
                                    new Profile("openai", "https://api.openai.com/v1"),
                                    new Profile("anthropic", "https://api.anthropic.com/v1"),
                                    new Profile("gemini", "https://generativelanguage.googleapis.com/v1beta"),
                                    new Profile("openrouter", "https://openrouter.ai/api/v1"),
                                    new Profile("openai-compatible", "http://localhost:11434/v1"),
                                    new Profile("fake", "", "demo"),
                                    new Profile("harness", "", "deepseek-flash"),
                                    new Profile("deepseek", "https://api.deepseek.com", "deepseek-flash"),
                                    new Profile("gemini-live", "https://generativelanguage.googleapis.com/v1beta", "gemini-live-1") };
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                        "FreefallDesk", "profiles.dat");
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    Preferences prefs = new Preferences();
    Window window;
    ComboBox vendor, model, effort;
    Dictionary<string, string[]> levels = new Dictionary<string, string[]>();
    string pendingEffort = "";
    TextBox url, prompt, output;
    PasswordBox key;
    bool busy, cancelled, translating;
    string languageFile
    {
        get {
            return Path.Combine(Path.GetDirectoryName(file), "language.txt");
        }
    }
    string[] models = new string[0];
    C Get<C>(string name)
    {
        return (C)window.FindName(name);
    }

    [STAThread]
    static void Main()
    {
        try
        {
            new Desktop().Open();
        }
        catch (Exception e)
        {
            MessageBox.Show(e.GetBaseException().Message, "Freefall");
        }
    }

    void Open()
    {
        var app = new Application();
        string xml = File.ReadAllText(Path.Combine(root, "Window.xaml"));
        window = (Window)XamlReader.Parse(xml);
        vendor = Get<ComboBox>("Vendor");
        model = Get<ComboBox>("Model");
        effort = Get<ComboBox>("Effort");
        Get<Label>("EffortLabel").Content = T("Reasoning effort", "推理强度");
        model.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(delegate {
                             if (vendor.SelectedIndex == 0)
                                 RefreshEfforts(effort.SelectedValue as string ?? pendingEffort);
                         }));
        url = Get<TextBox>("Url");
        key = Get<PasswordBox>("Key");
        prompt = Get<TextBox>("Prompt");
        output = Get<TextBox>("Output");
        try
        {
            if (File.Exists(languageFile))
                zh = File.ReadAllText(languageFile).Trim() == "zh";
            if (File.Exists(file))
                prefs = json.Deserialize<Preferences>(Encoding.UTF8.GetString(
                    ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)));
        }
        catch (Exception e)
        {
            Log(e.Message);
        }
        var picker = Get<ComboBox>("LanguagePicker");
        picker.ItemsSource = new[] { "简体中文", "English" };
        picker.SelectedIndex = zh ? 0 : 1;
        Translate(zh);
        picker.SelectionChanged += delegate
        {
            Translate(picker.SelectedIndex == 0);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(languageFile, zh ? "zh" : "en");
            }
            catch (Exception e)
            {
                Log(e.Message);
            }
        };
        Get<ComboBox>("Mode").SelectionChanged += delegate
        {
            DescribeProfile();
        };
        Get<CheckBox>("Live").Click += delegate { DescribeProfile(); };
        var auto = Get<CheckBox>("Autonomous");
        var autoFile = Path.Combine(Path.GetDirectoryName(file), "autonomous.txt");
        auto.IsChecked = File.Exists(autoFile) && File.ReadAllText(autoFile).Trim() == "on";
        auto.Click += delegate {
            DescribeProfile();
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(autoFile, auto.IsChecked == true ? "on" : "off");
            }
            catch (Exception ex) { Log(ex.Message); }
        };
        vendor.ItemsSource = names;
        vendor.SelectionChanged += delegate
        {
            if (translating)
                return;
            Select();
            if (window.IsLoaded && vendor.SelectedIndex == 0 && models.Length == 0)
                Start(true);
        };
        url.TextChanged += delegate
        {
            key.Clear();
        };
        SetupVoice();
        vendor.SelectedIndex = prefs.selected;
        Get<Button>("Save").Click += delegate
        {
            Save();
        };
        Get<Button>("Clear").Click += delegate
        {
            NewConversation();
        };
        Get<Button>("Test").Click += delegate
        {
            Start(true);
        };
        Get<Button>("Run").Click += delegate
        {
            Start(false);
        };
        Get<Button>("Stop").Click += delegate
        {
            Cancel();
        };
        window.Closing += delegate
        {
            CloseVoice();
            Cancel();
        };
        prompt.PreviewKeyDown += (o, e) =>
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
            {
                e.Handled = true;
                Start(false);
            }
        };
        SetBusy(false, T("Ready", "就绪"));
        window.ContentRendered += delegate
        {
            if (vendor.SelectedIndex == 0)
                Start(true);
        };
        app.Run(window);
    }

    void Translate(bool chinese)
    {
        zh = chinese;
        names[1] = T("OpenAI compatible", "自定义 · OpenAI 兼容");
        names[7] = T("Offline demo", "离线演示");
        Get<ComboBoxItem>("PreviewMode").Content = T("Ask screen", "屏幕问答");
        Get<ComboBoxItem>("ControlMode").Content = T("Desktop control", "桌面接管");
        Get<ComboBoxItem>("PlanMode").Content = T("Preview", "预览模式");
        Get<TextBlock>("Shortcut").Text = T("Enter to send · Shift + Enter ↵", "回车发送 · Shift + 回车换行");
        Get<CheckBox>("Autonomous").Content = T("Auto-approve", "自主执行");
        Get<CheckBox>("Autonomous").ToolTip = T("Allows sending, deleting and closing without asking. Saved on this PC.",
            "允许模型直接发送、删除、关闭窗口，不再逐步确认。此选项在本机保存。");
        Get<CheckBox>("Live").Content = T("Live session", "实时会话");
        Get<CheckBox>("Live").ToolTip = T("Start on send. Stop ends capture and unlocks model settings.",
                                          "发送后持续采集，点击停止结束会话并解锁模型设置。");
        Get<CheckBox>("HandsFree").Content = T("Hands-free", "全接入");
        Get<CheckBox>("Direct").Content = T("No wake word", "免唤醒");
        VoiceLabels();
        Get<TextBlock>("ModelTitle").Text = T("Model settings", "模型设置");
        Get<TextBlock>("TaskTitle").Text = T("New task", "新任务");
        Get<TextBlock>("ActivityTitle").Text = T("Activity", "活动记录");
        Get<Label>("ProviderLabel").Content = T("Provider", "服务商");
        Get<Label>("ModelLabel").Content = T("Model ID", "模型 ID");
        Get<Label>("EffortLabel").Content = T("Reasoning effort", "推理强度");
        Get<Button>("Test").Content = T("Test", "测试连接");
        Get<Button>("Save").Content = T("Save", "保存设置");
        Get<Button>("Run").Content = T("Run preview", "开始预览");
        Get<Button>("Stop").Content = T("Stop", "停止");
        Get<Button>("Clear").Content = T("New chat", "新对话");
        Get<Button>("Clear").ToolTip = T("Clear the last six turns and end the live session.",
                                         "清空最近六轮上下文和活动记录，并断开实时会话。");
        var state = Get<TextBlock>("State");
        string[] en = { "Ready", "Working…", "Stopped", "Completed", "Failed" };
        string[] cn = { "就绪", "处理中…", "已停止", "已完成", "失败" };
        for (int i = 0; i < en.Length; i++)
            if (state.Text == en[i] || state.Text == cn[i])
                state.Text = T(en[i], cn[i]);
        int index = vendor.SelectedIndex;
        if (index < 0)
            return;
        translating = true;
        try
        {
            vendor.Items.Refresh();
            vendor.SelectedIndex = index;
            RefreshEfforts(effort.SelectedValue as string ?? "");
            DescribeProfile();
        }
        finally
        {
            translating = false;
        }
    }

    void Select()
    {
        int i = vendor.SelectedIndex;
        if (i < 0)
            return;
        Profile p;
        if (!prefs.profiles.TryGetValue(i.ToString(), out p))
            p = defaults[i];
        bool demo = i == 7, codex = i == 0, harness = i == 8;
        if (demo || i == 10)
            Get<CheckBox>("Live").IsChecked = false;
        Get<CheckBox>("Live").IsEnabled = !demo;
        if (demo)
            Get<ComboBox>("Mode").SelectedIndex = 2;
        Get<ComboBoxItem>("ControlMode").IsEnabled = !demo;
        pendingEffort = p.effort ?? "";
        model.ItemsSource = codex ? models : null;
        model.Text = codex && p.model == "" ? models.FirstOrDefault() ?? "" : p.model;
        model.IsEnabled = !demo && !harness;
        Get<StackPanel>("Reasoning").Visibility = codex || harness ? Visibility.Visible : Visibility.Collapsed;
        RefreshEfforts(pendingEffort);
        url.Text = p.url;
        key.Password = p.key;
        Get<StackPanel>("Api").Visibility = codex || demo || harness ? Visibility.Collapsed : Visibility.Visible;
        DescribeProfile();
    }

    void DescribeProfile()
    {
        Get<Button>("Run").Content = T("Send", "发送");
        bool demo = vendor.SelectedIndex == 7, codex = vendor.SelectedIndex == 0, harness = vendor.SelectedIndex == 8;
        Get<TextBlock>("Hint").Text =
            vendor.SelectedIndex == 10 ? T("Enable Live session to stream screen changes to Gemini. Speech is transcribed locally.",
                                           "勾选实时会话，持续向 Gemini 发送变化画面。语音在本机转写。")
            : codex     ? T("Uses your signed-in Codex CLI. Test refreshes models. No API key needed.",
                          "使用本机 Codex 登录授权，无需 API Key。测试连接可刷新模型列表。")
            : harness ? T("Uses the local Harness account. Test sends a short prompt. Harness may retain sessions " +
                              "and images.",
                          "使用本机 Harness 账号。测试会发送简短文本。Harness 可能保留会话和截图。")
            : demo    ? T("Uses synthetic frames. No network access.", "使用模拟画面和预设步骤，无需联网。")
                      : T("Use a vision model. Test sends a short text request. Windows encrypts saved keys. Editing " +
                              "the URL clears the key.",
                          "请选择视觉模型。测试会发送简短文本。保存时用 Windows 账户加密，更改地址会清空密钥。");
        var autonomous = Get<CheckBox>("Autonomous");
        autonomous.Visibility = Controlling && !demo ? Visibility.Visible : Visibility.Collapsed;
        Get<TextBlock>("Notice").Text =
            demo ? T("Offline demo · synthetic screen only.", "离线演示 · 仅使用模拟画面。")
            : Controlling && autonomous.IsChecked == true
                ? (vendor.SelectedIndex == 10 ? T("Gemini streams screen changes. ", "持续向 Gemini 发送变化画面。")
                    : Get<CheckBox>("Live").IsChecked == true ? T("Continuous local capture. ", "持续本地采集。")
                    : T("Shares the screen. ", "发送屏幕画面。")) +
                    T("AI can send or delete without asking. Double Esc stops.", "AI 可直接发送或删除，无需确认。连按两次 Esc 停止。")
            : vendor.SelectedIndex == 10
                ? T("Continuously shares screen changes with Gemini until Stop. Desktop control can click and type.",
                    "持续向 Gemini 发送变化画面直至停止。桌面接管可点击和输入。")
            : Get<CheckBox>("Live").IsChecked == true
                ? (Controlling ? T("Continuous local capture. Tasks send images and may control apps. Stop to switch models.",
                                   "持续本地采集，任务期间发送画面并可操作电脑。停止后可切换模型。")
                               : T("Continuous local capture. Tasks send images only as needed. Stop to switch models.",
                                   "持续本地采集，任务期间按需发送画面，只读。停止后可切换模型。"))
            : Controlling
                ? T("Sends the primary screen to the model. Can click and type across apps. Double Esc stops the task.",
                    "发送主屏幕给模型，可跨应用点击、输入。连按两次 Esc 停止。")
                : T("Shares the primary screen with the model. No clicks or typing.",
                    "将主屏幕发送给模型，只读，不会点击或输入。");
    }

    Profile Read()
    {
        return new Profile(defaults[vendor.SelectedIndex].vendor, url.Text.Trim(),
                           model.Text.Trim()) { key = key.Password.Trim(),
                                                effort = effort.SelectedValue as string ?? "" };
    }

    void RefreshEfforts(string selected)
    {
        string[] supported;
        if (vendor.SelectedIndex == 8)
            supported = new[] { "off", "low", "high", "max" };
        else if (!levels.TryGetValue(model.Text.Trim(), out supported))
            supported = new string[0];
        var labels = new Dictionary<string, string> { { "off", "关闭" },   { "low", "低" },
                                                      { "medium", "中" },  { "high", "高" },
                                                      { "xhigh", "特高" }, { "max", "最大" },
                                                      { "ultra", "超高" }, { "persistent", "持续推理" } };
        var choices = new Dictionary<string, string> { { "", T("Model default", "模型默认") } };
        foreach (string value in supported)
            choices[value] = zh && labels.ContainsKey(value) ? labels[value] + " · " + value : value;
        effort.ItemsSource = choices;
        effort.SelectedValue = choices.ContainsKey(selected) ? selected : "";
    }

    void Save()
    {
        try
        {
            prefs.selected = vendor.SelectedIndex;
            prefs.profiles[prefs.selected.ToString()] = Read();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            byte[] raw = Encoding.UTF8.GetBytes(json.Serialize(prefs));
            File.WriteAllBytes(file, ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser));
            Log(T("Saved for this Windows account.", "已为当前 Windows 账户加密保存。"));
        }
        catch (Exception e)
        {
            Log(e.Message);
        }
    }

    void Log(string line)
    {
        output.AppendText(DateTime.Now.ToString("HH:mm:ss") + "   " + line + Environment.NewLine);
        output.ScrollToEnd();
    }

    void SetBusy(bool value, string state)
    {
        busy = value;
        bool unlocked = !busy && liveProcess == null;
        foreach (string id in new[] { "Settings", "Mode", "Autonomous" })
            Get<UIElement>(id).IsEnabled = unlocked;
        Get<CheckBox>("Live").IsEnabled = unlocked && vendor.SelectedIndex != 7;
        Get<Button>("Clear").IsEnabled = !busy;
        Get<Button>("Run").IsEnabled = prompt.IsEnabled = !busy;
        Get<Button>("Stop").IsEnabled = !unlocked || microphone != null;
        Get<Button>("Talk").IsEnabled = !busy && !continuous;
        Get<TextBlock>("State").Text = state;
    }
}
