using System;
using System.Linq;
using System.Speech.Recognition;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class Desktop
{
    SpeechRecognitionEngine microphone;
    bool continuous;
    bool Direct
    {
        get {
            return continuous && Get<CheckBox>("Direct").IsChecked == true;
        }
    }
    bool IsListeningOnce
    {
        get {
            return microphone != null && !continuous;
        }
    }
    Window panel;
    TextBlock panelText, panelTitle;
    Button panelButton;
    DispatcherTimer emergency;
    DateTime lastEsc;
    bool down, hotkey, closing;
    IntPtr mainHandle;

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    void SetupVoice()
    {
        Get<Button>("Talk").Click += delegate
        {
            ToggleSpeech();
        };
        var hands = Get<CheckBox>("HandsFree");
        var direct = Get<CheckBox>("Direct");
        direct.Checked += delegate
        {
            VoiceLabels();
            if (!busy)
                ShowPanel(Get<TextBlock>("MicState").Text, false);
        };
        direct.Unchecked += delegate
        {
            VoiceLabels();
            if (continuous && !busy)
                ShowPanel(Get<TextBlock>("MicState").Text, false);
        };
        hands.Checked += delegate
        {
            StopListening();
            Listen(true);
            direct.IsEnabled = continuous;
        };
        hands.Unchecked += delegate
        {
            StopListening();
            direct.IsChecked = false;
            direct.IsEnabled = false;
            if (!busy && panel != null)
                panel.Hide();
        };
        Get<Button>("Stop").Click += delegate
        {
            DisableMic();
        };
        window.SourceInitialized += delegate
        {
            mainHandle = new WindowInteropHelper(window).Handle;
            HwndSource.FromHwnd(mainHandle).AddHook(VoiceKey);
            hotkey = RegisterHotKey(mainHandle, 4711, 0x4003, 0x20);
            if (!hotkey)
                Log(T("Voice shortcut unavailable. Use Speak.", "快捷键已被占用，请点击说话。"));
        };
        emergency = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
        emergency.Tick += delegate
        {
            if (!busy && microphone == null && liveProcess == null)
                return;
            bool held = (GetAsyncKeyState(27) & 0x8000) != 0;
            if (held && !down)
            {
                var now = DateTime.UtcNow;
                if ((now - lastEsc).TotalMilliseconds < 650)
                {
                    Cancel();
                    DisableMic();
                    if (panel != null)
                        panel.Hide();
                }
                lastEsc = now;
            }
            down = held;
        };
        emergency.Start();
    }

    IntPtr VoiceKey(IntPtr handle, int msg, IntPtr wp, IntPtr lp, ref bool handled)
    {
        if (msg == 0x312 && wp.ToInt32() == 4711)
        {
            handled = true;
            if (continuous)
                DisableMic();
            else
                ToggleSpeech();
        }
        return IntPtr.Zero;
    }

    void VoiceLabels()
    {
        Get<Button>("Talk").Content = IsListeningOnce ? T("Cancel", "取消") : T("Speak", "按键说话");
        Get<TextBlock>("MicState").Text =
            Direct       ? T("Live mic · Recognized speech can send your screen and run commands without a wake word.",
                             "免唤醒已开启 · 听到的语句可直接发送屏幕并执行操作，包括旁人说话。")
            : continuous ? T("Mic on · Say “Hey Freefall” and your request. Local captions stay on this device.",
                             "麦克风已开启 · 说“小助手”加指令。其他对话仅在本机转写。")
            : IsListeningOnce ? T("Listening for one request…", "正在听，请说一句话…")
                              : T("Mic off · Hands-free listens locally for “Hey Freefall”.",
                                  "麦克风已关闭 · 全接入在本机持续听写，唤醒词“小助手”。");
        Get<Button>("Talk").IsEnabled = !busy && !continuous;
        Get<Button>("Stop").IsEnabled = busy || liveProcess != null || microphone != null;
    }

    void ToggleSpeech()
    {
        if (busy || continuous)
            return;
        if (microphone != null)
        {
            DisableMic();
            if (panel != null)
                panel.Hide();
            return;
        }
        Listen(false);
    }

    void Listen(bool always)
    {
        try
        {
            var choices = SpeechRecognitionEngine.InstalledRecognizers();
            var choice = choices.FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == (zh ? "zh" : "en")) ??
                         choices.FirstOrDefault();
            if (choice == null)
                throw new InvalidOperationException(
                    T("Install Windows speech recognition.", "请安装 Windows 语音识别语言包。"));
            var engine = new SpeechRecognitionEngine(choice);
            microphone = engine;
            continuous = always;
            engine.LoadGrammar(new DictationGrammar());
            engine.SetInputToDefaultAudioDevice();
            engine.InitialSilenceTimeout = TimeSpan.FromSeconds(always ? 0 : 9);
            engine.SpeechHypothesized += (o, e) =>
                window.Dispatcher.BeginInvoke(new Action(() =>
                                                         {
                                                             if (microphone == engine && !busy)
                                                                 ShowPanel(e.Result.Text, false);
                                                         }));
            engine.SpeechRecognized += (o, e) =>
                window.Dispatcher.BeginInvoke(new Action(() =>
                                                         {
                                                             if (microphone != engine || closing)
                                                                 return;
                                                             string words = e.Result.Text.Trim();
                                                             if (!always)
                                                                 StopListening();
                                                             Heard(words, e.Result.Confidence, always);
                                                         }));
            engine.RecognizeCompleted += (o, e) => window.Dispatcher.BeginInvoke(new Action(
                () =>
                {
                    if (microphone != engine || closing)
                        return;
                    DisableMic();
                    if (!busy)
                        ShowPanel(e.Error == null ? T("No speech recognized.", "未识别到语音。") : e.Error.Message,
                                  false);
                }));
            engine.RecognizeAsync(always ? RecognizeMode.Multiple : RecognizeMode.Single);
            VoiceLabels();
            if (!busy)
                ShowPanel(always ? T("Say “Hey Freefall” to ask or act.", "说“小助手”加问题或指令。")
                                 : T("Listening…", "正在听…"),
                          false);
        }
        catch (Exception e)
        {
            DisableMic();
            Log(e.Message);
            ShowPanel(e.Message, false);
        }
    }

    void Heard(string words, float confidence, bool always)
    {
        string request = words;
        if (always)
        {
            var match =
                Regex.Match(words, @"^\s*(?:小\s*助\s*手|hey\s+freefall)[，,。:：\s]*(.+)$", RegexOptions.IgnoreCase);
            if (!match.Success && !Direct)
            {
                if (!busy)
                    ShowPanel(words, false);
                return;
            }
            if (match.Success)
                request = match.Groups[1].Value.Trim();
            if (Regex.IsMatch(request, @"^(停止|停止任务|stop|cancel)[。.!！]?$", RegexOptions.IgnoreCase))
            {
                Cancel();
                return;
            }
            if (Regex.IsMatch(request, @"^(关闭麦克风|停止监听|mic off)[。.!！]?$", RegexOptions.IgnoreCase))
            {
                DisableMic();
                ShowPanel(T("Mic off", "麦克风已关闭"), false);
                return;
            }
        }
        if (busy)
            return;
        if (confidence < (Direct ? 0.70 : 0.45) || request == "")
        {
            ShowPanel(T("Please repeat · ", "没听清，请重说 · ") + words, false);
            return;
        }
        prompt.Text = request;
        Start(false);
    }

    void DisableMic()
    {
        Get<CheckBox>("HandsFree").IsChecked = false;
        StopListening();
    }
    void StopListening()
    {
        var engine = microphone;
        microphone = null;
        continuous = false;
        if (engine != null)
        {
            try
            {
                engine.RecognizeAsyncCancel();
            }
            catch (InvalidOperationException)
            {
            }
            engine.Dispose();
        }
        VoiceLabels();
    }
    void CloseVoice()
    {
        closing = true;
        emergency.Stop();
        if (hotkey)
            UnregisterHotKey(mainHandle, 4711);
        StopListening();
        if (panel != null)
            panel.Close();
    }

    void ShowPanel(string text, bool working)
    {
        if (closing)
            return;
        if (panel == null)
        {
            panel = new Window { Title = "Freefall",
                                 Width = 410,
                                 SizeToContent = SizeToContent.Height,
                                 ShowInTaskbar = false,
                                 WindowStyle = WindowStyle.None,
                                 ResizeMode = ResizeMode.NoResize,
                                 ShowActivated = false,
                                 Topmost = true,
                                 Background = Brushes.White,
                                 FontFamily = window.FontFamily,
                                 FontSize = 15 };
            panelTitle = new TextBlock { Foreground = Brushes.OrangeRed, FontWeight = FontWeights.Bold,
                                         VerticalAlignment = VerticalAlignment.Center };
            panelText = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0),
                                        Foreground = Brushes.MidnightBlue };
            panelButton = new Button { Padding = new Thickness(9, 4, 9, 4) };
            panelButton.Click += delegate
            {
                if (busy || liveProcess != null)
                {
                    DisableMic();
                    Cancel();
                    return;
                }
                DisableMic();
                panel.Hide();
            };
            var open = new Button { Content = "Freefall ↗", Margin = new Thickness(6, 0, 0, 0),
                                    Padding = new Thickness(9, 4, 9, 4) };
            open.Click += delegate
            {
                if (busy)
                    Cancel();
                window.WindowState = WindowState.Normal;
                window.Activate();
                prompt.Focus();
                if (!continuous)
                    panel.Hide();
            };
            var header = new DockPanel();
            DockPanel.SetDock(open, Dock.Right);
            header.Children.Add(open);
            DockPanel.SetDock(panelButton, Dock.Right);
            header.Children.Add(panelButton);
            header.Children.Add(panelTitle);
            var body = new StackPanel { Margin = new Thickness(16) };
            body.Children.Add(header);
            body.Children.Add(new ScrollViewer { Content = panelText, MaxHeight = 290,
                                                 VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            panel.Content =
                new Border { BorderThickness = new Thickness(1), BorderBrush = Brushes.LightGray, Child = body };
            panel.Left = SystemParameters.WorkArea.Right - 430;
            panel.Top = SystemParameters.WorkArea.Top + 20;
            panel.SourceInitialized += delegate
            {
                SetWindowDisplayAffinity(new WindowInteropHelper(panel).Handle, 0x11);
            };
            panel.Closing += (o, e) =>
            {
                if (!closing)
                {
                    e.Cancel = true;
                    if (liveProcess != null)
                        Cancel();
                    DisableMic();
                    panel.Hide();
                }
            };
        }
        panelTitle.Text = liveProcess != null ? T("● Live session", "● 实时会话中")
                          : Direct               ? T("● Live · no wake word", "● 免唤醒开启")
                          : microphone != null ? T("● Mic on", "● 麦克风开启")
                          : working            ? T("Working…", "处理中…")
                                               : T("Answer", "回答");
        panelText.Text = text;
        panelButton.Content = working || liveProcess != null ? T("Stop", "停止")
                              : microphone != null ? T("Mic off", "关闭麦克风")
                                                   : T("Close", "关闭");
        panel.Show();
    }
}
