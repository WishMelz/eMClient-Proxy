using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

internal sealed class LogWindow : Form
{
    private readonly PanelLanguage language;
    private readonly string logPath;
    private readonly RichTextBox log = new RichTextBox
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        WordWrap = false,
        DetectUrls = false,
        BorderStyle = BorderStyle.None,
        BackColor = PanelPalette.ConsoleBg,
        ForeColor = PanelPalette.ConsoleText,
        ScrollBars = RichTextBoxScrollBars.Both,
        HideSelection = false
    };
    private readonly MetricCard configCard = new MetricCard();
    private readonly MetricCard recvCard = new MetricCard();
    private readonly MetricCard sendCard = new MetricCard();
    private readonly StatusBanner noticeBanner = new StatusBanner { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
    private readonly Label consoleTitle = new Label { AutoSize = true, ForeColor = PanelPalette.ConsoleMuted, Margin = new Padding(0), BackColor = Color.Transparent };
    private readonly Label liveBadge = new Label { AutoSize = true, ForeColor = PanelPalette.ConsoleOk, Anchor = AnchorStyles.Right, Margin = new Padding(0), BackColor = Color.Transparent };
    private readonly ModernButton openFile = new ModernButton { Kind = ButtonKind.Secondary, MinimumSize = new Size(106, 34), Margin = new Padding(0, 0, 8, 0) };
    private readonly ModernButton copyLog = new ModernButton { Kind = ButtonKind.Subtle, MinimumSize = new Size(92, 34), Margin = new Padding(0) };
    private readonly CheckBox follow = new CheckBox { AutoSize = true, Checked = true, ForeColor = PanelPalette.TextPrimary, Anchor = AnchorStyles.Right, Margin = new Padding(12, 6, 0, 0) };
    private readonly Timer timer = new Timer { Interval = 1000 };
    private readonly Timer copyResetTimer = new Timer { Interval = 1500 };
    private readonly TableLayoutPanel root;
    private readonly FontBag fonts = new FontBag();
    private readonly FontBag staticFonts = new FontBag();
    private bool? appliedChineseFont;
    private readonly Icon appIcon;
    private string lastSnapshot;
    private bool readFailed;
    private bool copiedFeedback;

    internal LogWindow(PanelLanguage language, string logPath = null)
    {
        this.language = language;
        this.logPath = logPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "eMClient-Proxy", "mail-proxy.log");

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = PanelPalette.WindowBg;
        ForeColor = PanelPalette.TextPrimary;
        appIcon = NativeUi.LoadAppIcon();
        if (appIcon != null) Icon = appIcon;

        root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(18, 16, 18, 14),
            BackColor = PanelPalette.WindowBg
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Top 3-card status strip
        var cards = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = new Padding(0, 0, 0, 10), BackColor = Color.Transparent };
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
        configCard.Margin = new Padding(0, 0, 8, 0);
        recvCard.Margin = new Padding(4, 0, 4, 0);
        sendCard.Margin = new Padding(8, 0, 0, 0);
        cards.Controls.Add(configCard, 0, 0);
        cards.Controls.Add(recvCard, 1, 0);
        cards.Controls.Add(sendCard, 2, 0);
        root.Controls.Add(cards, 0, 0);

        // Notice banner
        root.Controls.Add(noticeBanner, 0, 1);

        // Dark console card with subtle terminal header
        var logCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            SurfaceColor = PanelPalette.ConsoleBg,
            BorderColor = PanelPalette.ConsoleBorder,
            BackColor = PanelPalette.ConsoleBg,
            ShowElevation = true,
            Padding = new Padding(2, 2, 2, 3),
            Margin = new Padding(0, 0, 0, 12)
        };
        var consoleLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0),
            BackColor = PanelPalette.ConsoleBg
        };
        consoleLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        consoleLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        consoleLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var consoleHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 7, 12, 7),
            Margin = new Padding(0)
        };
        consoleHeader.Paint += (_, e) =>
        {
            using (var pen = new Pen(PanelPalette.ConsoleBorder, 1f))
                e.Graphics.DrawLine(pen, 0, consoleHeader.Height - 1, consoleHeader.Width, consoleHeader.Height - 1);
        };
        consoleHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        consoleHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        consoleTitle.Text = Path.GetFileName(this.logPath);
        consoleHeader.Controls.Add(consoleTitle, 0, 0);
        consoleHeader.Controls.Add(liveBadge, 1, 0);

        var logBody = new Panel { Dock = DockStyle.Fill, BackColor = PanelPalette.ConsoleBg, Padding = new Padding(10, 8, 6, 6), Margin = new Padding(0) };
        logBody.Controls.Add(log);

        consoleLayout.Controls.Add(consoleHeader, 0, 0);
        consoleLayout.Controls.Add(logBody, 0, 1);
        logCard.Controls.Add(consoleLayout);
        root.Controls.Add(logCard, 0, 2);

        // Bottom toolbar
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0), BackColor = Color.Transparent };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var leftBar = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0), BackColor = Color.Transparent };
        leftBar.Controls.Add(openFile);
        leftBar.Controls.Add(copyLog);
        bar.Controls.Add(leftBar, 0, 0);
        bar.Controls.Add(follow, 1, 0);
        root.Controls.Add(bar, 0, 3);

        Controls.Add(root);

        openFile.Click += (_, __) =>
        {
            try { Process.Start(new ProcessStartInfo(this.logPath) { UseShellExecute = true }); }
            catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        copyLog.Click += (_, __) => CopyDisplayedLog();
        follow.CheckedChanged += (_, __) => { if (follow.Checked) ScrollToEnd(); };
        timer.Tick += (_, __) => RefreshLog();
        copyResetTimer.Tick += (_, __) =>
        {
            copyResetTimer.Stop();
            copiedFeedback = false;
            UpdateCopyButtonText();
        };
        Resize += (_, __) => UpdateWrappingWidths();
        Shown += (_, __) => UpdateWrappingWidths();
        Disposed += (_, __) =>
        {
            timer.Dispose();
            copyResetTimer.Dispose();
            fonts.Dispose();
            staticFonts.Dispose();
            appIcon?.Dispose();
        };

        log.Font = staticFonts.Track(new Font("Consolas", 9.5f));
        consoleTitle.Font = staticFonts.Track(new Font("Consolas", 8.75f));
        ClientSize = new Size(940, 560);
        MinimumSize = new Size(680, 380);
        ApplyTypography();
        ResumeLayout(false);
        PerformLayout();

        ApplyLanguage();
        RefreshLog();
        UpdateWrappingWidths();
        timer.Start();
    }

    private string T(string zh, string en) => language.Text(zh, en);

    private void ApplyTypography()
    {
        bool zh = language.IsChinese;
        if (appliedChineseFont == zh) return;
        appliedChineseFont = zh;

        var body = NativeUi.CreateUiFont(zh, 9.5f);
        var caption = NativeUi.CreateUiFont(zh, 8.5f);
        var value = NativeUi.CreateUiFont(zh, 10f, FontStyle.Bold);
        var noticeFont = NativeUi.CreateUiFont(zh, 9f);

        Font = body;
        configCard.SetFonts(caption, value);
        recvCard.SetFonts(caption, value);
        sendCard.SetFonts(caption, value);
        noticeBanner.MessageFont = noticeFont;
        liveBadge.Font = caption;

        fonts.Clear();
        fonts.Track(body);
        fonts.Track(caption);
        fonts.Track(value);
        fonts.Track(noticeFont);
    }

    private void UpdateWrappingWidths()
    {
        int inner = Math.Max(320, root.ClientSize.Width - root.Padding.Horizontal - 4);
        noticeBanner.UpdateWrapWidth(inner);
    }

    internal void ApplyLanguage()
    {
        SuspendLayout();
        ApplyTypography();
        Text = T("eMClient-Proxy 实时日志", "eMClient-Proxy Live Log");
        follow.Text = T("跟随日志末尾", "Follow new entries");
        openFile.Text = T("打开日志文件", "Open Log File");
        configCard.Caption = T("配置", "Configuration");
        recvCard.Caption = T("收信", "Receiving");
        sendCard.Caption = T("发信", "Sending");
        liveBadge.Text = T("● 实时刷新", "● Live");
        UpdateCopyButtonText();
        UpdateSummary();
        ResumeLayout(true);
        UpdateWrappingWidths();
    }

    private void CopyDisplayedLog()
    {
        if (string.IsNullOrEmpty(lastSnapshot)) return;
        try
        {
            Clipboard.SetText(lastSnapshot);
            copiedFeedback = true;
            UpdateCopyButtonText();
            copyResetTimer.Stop();
            copyResetTimer.Start();
        }
        catch { }
    }

    private void UpdateCopyButtonText()
    {
        copyLog.Text = copiedFeedback ? T("已复制", "Copied") : T("复制日志", "Copy Log");
    }

    private void RefreshLog()
    {
        string snapshot;
        try { snapshot = ReadTail(logPath); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            readFailed = true;
            UpdateSummary();
            return;
        }
        if (!readFailed && snapshot == lastSnapshot) return;
        readFailed = false;
        if (snapshot != lastSnapshot)
        {
            int position = log.SelectionStart;
            int length = log.SelectionLength;
            var scrollPos = NativeUi.GetScrollPos(log);
            NativeUi.SetRedraw(log, false);
            try
            {
                if (lastSnapshot != null && snapshot.StartsWith(lastSnapshot, StringComparison.Ordinal))
                    AppendColorized(snapshot.Substring(lastSnapshot.Length));
                else
                {
                    log.Clear();
                    AppendColorized(snapshot);
                }

                if (follow.Checked) ScrollToEnd();
                else
                {
                    log.Select(Math.Min(position, log.TextLength), Math.Min(length, Math.Max(0, log.TextLength - position)));
                    NativeUi.SetScrollPos(log, scrollPos);
                }
            }
            finally
            {
                NativeUi.SetRedraw(log, true);
                log.Invalidate();
            }
            lastSnapshot = snapshot;
        }
        UpdateSummary();
    }

    private void AppendColorized(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        string normalized = text.Replace("\r\n", "\n");
        int index = 0;
        while (index < normalized.Length)
        {
            int nl = normalized.IndexOf('\n', index);
            int end = nl < 0 ? normalized.Length : nl + 1;
            string line = normalized.Substring(index, end - index);
            AppendColorizedLine(line);
            index = end;
        }
    }

    private void AppendColorizedLine(string line)
    {
        int header = line.IndexOf(" pid=", StringComparison.Ordinal);
        int body = header < 0 ? -1 : line.IndexOf(' ', header + 5);
        if (body < 0)
        {
            AppendSegment(line, line.Contains(" Inactive:") ? PanelPalette.ConsoleFail : PanelPalette.ConsoleText);
            return;
        }

        AppendSegment(line.Substring(0, body + 1), PanelPalette.ConsoleMuted);
        string rest = line.Substring(body + 1);

        if (rest.StartsWith("[", StringComparison.Ordinal))
        {
            int close1 = rest.IndexOf(']');
            if (close1 > 1)
            {
                string tag1 = rest.Substring(0, close1 + 1);
                Color tag1Color = tag1 == "[CONFIG]" ? PanelPalette.ConsoleConfig
                    : tag1 == "[SMTP]" ? PanelPalette.ConsoleSmtp
                    : PanelPalette.ConsoleMail;
                AppendSegment(tag1, tag1Color);
                rest = rest.Substring(close1 + 1);

                if (rest.StartsWith("[OK]", StringComparison.Ordinal))
                {
                    AppendSegment("[OK]", PanelPalette.ConsoleOk);
                    AppendSegment(rest.Substring(4), PanelPalette.ConsoleText);
                    return;
                }
                if (rest.StartsWith("[FAIL]", StringComparison.Ordinal))
                {
                    AppendSegment("[FAIL]", PanelPalette.ConsoleFail);
                    AppendSegment(rest.Substring(6), Color.FromArgb(254, 202, 202));
                    return;
                }
            }
        }

        Color bodyColor = rest.StartsWith("Inactive:", StringComparison.Ordinal) ? PanelPalette.ConsoleFail
            : rest.StartsWith("Active for ", StringComparison.Ordinal) ? PanelPalette.ConsoleOk
            : PanelPalette.ConsoleText;
        AppendSegment(rest, bodyColor);
    }

    private void AppendSegment(string segment, Color color)
    {
        if (string.IsNullOrEmpty(segment)) return;
        log.SelectionStart = log.TextLength;
        log.SelectionLength = 0;
        log.SelectionColor = color;
        log.AppendText(segment);
    }

    private void ScrollToEnd()
    {
        log.Select(log.TextLength, 0);
        log.ScrollToCaret();
    }

    private void UpdateSummary()
    {
        bool available = !string.IsNullOrEmpty(lastSnapshot);
        openFile.Enabled = File.Exists(logPath);
        copyLog.Enabled = available;

        if (readFailed)
        {
            noticeBanner.SetTone(BannerTone.Warning);
            noticeBanner.Message = T("暂时无法读取日志，会自动重试。", "Unable to read the log. Retrying automatically.");
        }
        else if (available)
        {
            noticeBanner.SetTone(BannerTone.Info);
            noticeBanner.Message = T("连接成功表示代理隧道已建立。同步、认证和邮件投递结果请在 eM Client 中查看。",
                "Connected means the proxy tunnel opened. Check eM Client for sync, authentication and delivery results.");
        }
        else
        {
            noticeBanner.SetTone(BannerTone.Neutral);
            noticeBanner.Message = T("等待日志。启动 eM Client 并尝试收信或发信。",
                "Waiting for the log. Open eM Client and try receiving or sending mail.");
        }

        string[] lines = (lastSnapshot ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        // A newer plugin startup starts a new configuration window. Subsequent connections belong to that window.
        int start = Array.FindLastIndex(lines, line => line.Contains(" Active for IMAP, SMTP, POP3") || line.Contains(" Inactive:"));
        var recent = lines.Skip(Math.Max(0, start)).Reverse().ToArray();

        BannerTone configTone;
        configCard.SetValue(Latest(recent, out configTone, "CONFIG"), configTone);
        BannerTone recvTone;
        recvCard.SetValue(Latest(recent, out recvTone, "IMAP", "POP3"), recvTone);
        BannerTone sendTone;
        sendCard.SetValue(Latest(recent, out sendTone, "SMTP"), sendTone);
    }

    private string Latest(string[] lines, out BannerTone tone, params string[] categories)
    {
        foreach (string line in lines)
        {
            int header = line.IndexOf(" pid=", StringComparison.Ordinal);
            int body = header < 0 ? -1 : line.IndexOf(' ', header + 5);
            if (body < 0) continue;
            foreach (string category in categories)
            {
                string tag = "[" + category + "]";
                if (line.IndexOf(tag, body + 1, StringComparison.Ordinal) != body + 1) continue;
                bool ok = line.IndexOf("[OK]", body + 1 + tag.Length, StringComparison.Ordinal) == body + 1 + tag.Length;
                tone = ok ? BannerTone.Success : BannerTone.Error;
                return ok ? (category == "CONFIG" ? T("已读取", "Loaded") : category + " " + T("代理已连接", "proxy connected"))
                    : (category == "CONFIG" ? T("失败", "Failed") : category + " " + T("代理连接失败", "proxy failed"));
            }
        }
        if (categories[0] == "CONFIG" && lines.Any(line => line.Contains(" Inactive:")))
        {
            tone = BannerTone.Error;
            return T("插件未加载", "Plugin inactive");
        }
        tone = BannerTone.Neutral;
        return T("暂无记录", "No activity");
    }

    private static string ReadTail(string path)
    {
        if (!File.Exists(path)) return "";
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(file, Encoding.UTF8))
        {
            const int maxBytes = 96 * 1024;
            if (file.Length > maxBytes)
            {
                file.Seek(-maxBytes, SeekOrigin.End);
                reader.ReadLine();
            }
            return reader.ReadToEnd();
        }
    }

    private sealed class MetricCard : CardPanel
    {
        private readonly Label captionLabel;
        private readonly Label valueLabel;
        private Color dotColor = Color.FromArgb(148, 163, 184);

        internal MetricCard()
        {
            Dock = DockStyle.Fill;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(14, 10, 12, 10);
            var stack = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, RowCount = 2, Margin = new Padding(0), BackColor = Color.Transparent };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            captionLabel = new Label { AutoSize = true, ForeColor = PanelPalette.TextMuted, Margin = new Padding(0, 0, 0, 3), BackColor = Color.Transparent };
            valueLabel = new Label { AutoSize = true, ForeColor = PanelPalette.TextPrimary, Margin = new Padding(14, 0, 0, 0), BackColor = Color.Transparent };
            stack.Controls.Add(captionLabel, 0, 0);
            stack.Controls.Add(valueLabel, 0, 1);
            Controls.Add(stack);
        }

        internal string Caption
        {
            get => captionLabel.Text;
            set => captionLabel.Text = value ?? "";
        }

        internal void SetFonts(Font captionFont, Font valueFont)
        {
            captionLabel.Font = captionFont;
            valueLabel.Font = valueFont;
        }

        internal void SetValue(string text, BannerTone tone)
        {
            PanelPalette.GetToneColors(tone, out _, out var border, out var accent, out var fg);
            dotColor = accent;
            BorderColor = tone == BannerTone.Neutral ? PanelPalette.CardBorder : border;
            valueLabel.ForeColor = tone == BannerTone.Neutral ? PanelPalette.TextSecondary : fg;
            valueLabel.Text = text ?? "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            float dot = NativeUi.Scale(this, 8);
            float x = Padding.Left + NativeUi.Scale(this, 1);
            float y = valueLabel.Top + Padding.Top + Math.Max(0f, (valueLabel.Height - dot) / 2f);
            NativeUi.DrawStatusDot(e.Graphics, x, y, dot, dotColor);
        }
    }
}
