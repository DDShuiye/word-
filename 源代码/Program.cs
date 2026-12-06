using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool firstInstance;
        using (var instance = new Mutex(true, "Local\\WordContextTranslation", out firstInstance))
        {
            if (!firstInstance)
            {
                MessageBox.Show("工具已在运行。请在任务栏右下角查看托盘图标。", "Word 划词翻译");
                return;
            }
            if (args.Length != 1 || args[0] != "--quiet")
                MessageBox.Show("在桌面版 Word 或 WPS 文字中选中英文单词或句子，即可查看译文。\n\n"
                    + "可在任务栏右下角暂停或退出工具。", "Word 划词翻译");
            using (var app = new TranslationApp()) Application.Run(app);
        }
    }

    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
}

internal sealed class TranslationApp : ApplicationContext
{
    private readonly WordReader word = new WordReader();
    private readonly LocalTranslator translator = new LocalTranslator();
    private readonly TranslationPopup popup = new TranslationPopup();
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem pause;
    private readonly System.Windows.Forms.Timer timer;
    private readonly Dictionary<string, string> cache = new Dictionary<string, string>();
    private WordSelection current;
    private CancellationTokenSource request;
    private Stopwatch stable = Stopwatch.StartNew();
    private string display;
    private bool requested;
    private bool paused;

    public TranslationApp()
    {
        var menu = new ContextMenuStrip();
        pause = new ToolStripMenuItem("暂停翻译", null, TogglePause);
        menu.Items.Add(pause);
        menu.Items.Add("退出", null, (sender, args) => ExitThread());
        tray = new NotifyIcon
        {
            Icon = SystemIcons.Information,
            Text = "Word 划词翻译",
            ContextMenuStrip = menu,
            Visible = true
        };
        timer = new System.Windows.Forms.Timer { Interval = 120 };
        timer.Tick += CheckSelection;
        timer.Start();
    }

    private void TogglePause(object sender, EventArgs args)
    {
        paused = !paused;
        pause.Text = paused ? "继续翻译" : "暂停翻译";
        ResetSelection();
    }

    private void CheckSelection(object sender, EventArgs args)
    {
        WordSelection selection = paused ? null : word.Read();
        if (selection == null)
        {
            if (current != null) ResetSelection();
            return;
        }

        if (!selection.Matches(current))
        {
            ResetSelection();
            current = selection;
            stable.Restart();
        }
        else current = selection;

        if (display != null) popup.ShowBelow(current, display);
        if (requested || stable.ElapsedMilliseconds < 220) return;

        requested = true;
        string translation;
        if (selection.Selected.Length > 2500)
            Show("选中的内容较长，请试着只选一个单词或一句话。");
        else if (cache.TryGetValue(selection.CacheKey, out translation))
            Show(translation);
        else
        {
            request = new CancellationTokenSource();
            Translate(selection, request);
        }
    }

    private async void Translate(WordSelection selection, CancellationTokenSource pending)
    {
        try
        {
            Show("正在翻译…");
            string result = await translator.TranslateAsync(selection, pending.Token);
            if (pending.IsCancellationRequested || !selection.Matches(word.Read())) return;
            if (cache.Count >= 200) cache.Clear();
            cache[selection.CacheKey] = result;
            Show(result);
        }
        catch (OperationCanceledException)
        {
            if (!pending.IsCancellationRequested && selection.Matches(word.Read()))
                Show("翻译超时。取消选中后可以重试。");
        }
        catch (Exception)
        {
            if (!pending.IsCancellationRequested && selection.Matches(word.Read()))
                Show(translator.IsInstalled ? "本地翻译失败。取消选中后可以重试。" : "缺少本地翻译组件，请查看工具目录里的使用说明。");
        }
        finally
        {
            if (request == pending) request = null;
            pending.Dispose();
        }
    }

    private void Show(string translation)
    {
        display = translation;
        popup.ShowBelow(current, translation);
    }

    private void ResetSelection()
    {
        if (request != null) request.Cancel();
        request = null;
        current = null;
        requested = false;
        display = null;
        if (popup.Visible) popup.Hide();
    }

    protected override void ExitThreadCore()
    {
        timer.Stop();
        ResetSelection();
        word.Forget();
        translator.Dispose();
        timer.Dispose();
        popup.Dispose();
        tray.Visible = false;
        tray.ContextMenuStrip.Dispose();
        tray.Dispose();
        base.ExitThreadCore();
    }
}

internal sealed class TranslationPopup : Form
{
    private readonly Label text;

    public TranslationPopup()
    {
        FormBorderStyle = FormBorderStyle.None;
        Text = "Word 划词翻译";
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        Opacity = 0.99;
        TopMost = true;
        BackColor = Color.FromArgb(36, 78, 112);
        text = new Label
        {
            Font = new Font("Microsoft YaHei UI", 10),
            BackColor = Color.FromArgb(240, 248, 255),
            ForeColor = Color.FromArgb(18, 44, 64),
            Padding = new Padding(10, 4, 10, 4),
            AutoEllipsis = true,
            UseMnemonic = false,
            Location = new Point(1, 1)
        };
        Controls.Add(text);
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT
            parameters.ExStyle |= 0x08000000 | 0x80 | 0x20;
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x84) { message.Result = new IntPtr(-1); return; } // HTTRANSPARENT
        base.WndProc(ref message);
    }

    public void ShowBelow(WordSelection selection, string translation)
    {
        Rectangle anchor = selection.Bounds;
        Rectangle screen = Screen.FromRectangle(anchor).WorkingArea;
        Rectangle area = Rectangle.Intersect(screen, selection.Viewport);
        if (area.Width < 70 || area.Height < 40) return;

        const int gap = 4;
        int maxWidth = Math.Min(760, area.Width - 4);
        int width = Math.Min(maxWidth, TextRenderer.MeasureText(translation, text.Font).Width + 26);
        int height = TextRenderer.MeasureText(translation, text.Font, new Size(width - 22, 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height + 10;

        int below = area.Bottom - anchor.Bottom - gap;
        int above = anchor.Top - area.Top - gap;
        bool placeBelow = below >= height || below >= above;
        height = Math.Min(height, placeBelow ? below : above);
        if (height < 26)
        {
            if (Visible) Hide();
            return;
        }
        int x = Math.Max(area.Left + 2, Math.Min(anchor.Left, area.Right - width - 2));
        int y = placeBelow ? anchor.Bottom + gap : anchor.Top - height - gap;
        var bounds = new Rectangle(x, y, width, height);
        if (Bounds != bounds) Bounds = bounds;
        if (text.Size != new Size(width - 2, height - 2)) text.Size = new Size(width - 2, height - 2);
        if (text.Text != translation) text.Text = translation;
        if (!Visible) Show();
    }
}
