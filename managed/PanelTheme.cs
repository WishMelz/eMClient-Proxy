using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal enum BannerTone
{
    Neutral,
    Info,
    Success,
    Warning,
    Error
}

internal enum ButtonKind
{
    Primary,
    Secondary,
    Danger,
    Subtle
}

internal static class PanelPalette
{
    internal static readonly Color WindowBg = Color.FromArgb(244, 246, 250);
    internal static readonly Color CardBg = Color.White;
    internal static readonly Color CardBorder = Color.FromArgb(221, 228, 238);
    internal static readonly Color CardShadow = Color.FromArgb(16, 15, 23, 42);
    internal static readonly Color Divider = Color.FromArgb(232, 238, 246);

    internal static readonly Color InputBg = Color.White;
    internal static readonly Color InputBorder = Color.FromArgb(203, 213, 225);
    internal static readonly Color InputHoverBorder = Color.FromArgb(148, 163, 184);
    internal static readonly Color InputFocusBorder = Color.FromArgb(29, 91, 184);

    internal static readonly Color TextPrimary = Color.FromArgb(17, 29, 48);
    internal static readonly Color TextSecondary = Color.FromArgb(78, 93, 114);
    internal static readonly Color TextMuted = Color.FromArgb(118, 132, 152);

    internal static readonly Color Primary = Color.FromArgb(29, 91, 184);
    internal static readonly Color PrimaryHover = Color.FromArgb(22, 74, 155);
    internal static readonly Color PrimaryPressed = Color.FromArgb(17, 60, 128);

    internal static readonly Color SecondaryBg = Color.White;
    internal static readonly Color SecondaryBorder = Color.FromArgb(201, 211, 224);
    internal static readonly Color SecondaryHover = Color.FromArgb(243, 246, 251);
    internal static readonly Color SecondaryPressed = Color.FromArgb(231, 238, 248);

    internal static readonly Color SubtleBg = Color.FromArgb(245, 247, 251);
    internal static readonly Color SubtleBorder = Color.FromArgb(217, 225, 236);
    internal static readonly Color SubtleHover = Color.FromArgb(235, 240, 249);
    internal static readonly Color SubtlePressed = Color.FromArgb(223, 232, 245);

    internal static readonly Color DangerText = Color.FromArgb(180, 35, 24);
    internal static readonly Color DangerBorder = Color.FromArgb(235, 186, 182);
    internal static readonly Color DangerHover = Color.FromArgb(254, 242, 242);
    internal static readonly Color DangerPressed = Color.FromArgb(252, 226, 226);

    internal static readonly Color DisabledBg = Color.FromArgb(239, 243, 248);
    internal static readonly Color DisabledBorder = Color.FromArgb(222, 228, 236);
    internal static readonly Color DisabledText = Color.FromArgb(152, 163, 179);

    internal static readonly Color FocusRing = Color.FromArgb(96, 155, 245);

    internal static readonly Color ConsoleBg = Color.FromArgb(20, 27, 38);
    internal static readonly Color ConsoleHeaderBg = Color.FromArgb(28, 37, 52);
    internal static readonly Color ConsoleBorder = Color.FromArgb(44, 56, 75);
    internal static readonly Color ConsoleText = Color.FromArgb(226, 232, 240);
    internal static readonly Color ConsoleMuted = Color.FromArgb(139, 155, 180);
    internal static readonly Color ConsoleOk = Color.FromArgb(52, 211, 153);
    internal static readonly Color ConsoleFail = Color.FromArgb(248, 113, 113);
    internal static readonly Color ConsoleConfig = Color.FromArgb(96, 165, 250);
    internal static readonly Color ConsoleMail = Color.FromArgb(45, 212, 191);
    internal static readonly Color ConsoleSmtp = Color.FromArgb(251, 191, 36);

    internal static void GetToneColors(BannerTone tone, out Color bg, out Color border, out Color accent, out Color text)
    {
        switch (tone)
        {
            case BannerTone.Success:
                bg = Color.FromArgb(236, 253, 243);
                border = Color.FromArgb(171, 239, 198);
                accent = Color.FromArgb(18, 183, 106);
                text = Color.FromArgb(6, 118, 71);
                break;
            case BannerTone.Warning:
                bg = Color.FromArgb(255, 250, 235);
                border = Color.FromArgb(254, 223, 137);
                accent = Color.FromArgb(247, 144, 9);
                text = Color.FromArgb(166, 65, 8);
                break;
            case BannerTone.Error:
                bg = Color.FromArgb(254, 243, 242);
                border = Color.FromArgb(254, 205, 202);
                accent = Color.FromArgb(240, 68, 56);
                text = Color.FromArgb(180, 35, 24);
                break;
            case BannerTone.Info:
                bg = Color.FromArgb(239, 246, 255);
                border = Color.FromArgb(191, 219, 254);
                accent = Color.FromArgb(37, 99, 235);
                text = Color.FromArgb(29, 78, 166);
                break;
            default:
                bg = Color.FromArgb(241, 245, 249);
                border = Color.FromArgb(203, 213, 225);
                accent = Color.FromArgb(100, 116, 139);
                text = Color.FromArgb(51, 65, 85);
                break;
        }
    }
}

internal static class NativeUi
{
    private const int EmSetCueBanner = 0x1501;
    private const int WmSetRedraw = 0x000B;
    private const int EmGetScrollPos = 0x04DD;
    private const int EmSetScrollPos = 0x04DE;

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativePoint
    {
        internal int X;
        internal int Y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref NativePoint lParam);

    internal static void SetCueBanner(TextBox box, string placeholder)
    {
        if (box == null || box.IsDisposed) return;
        if (box.IsHandleCreated)
            SendMessage(box.Handle, EmSetCueBanner, (IntPtr)1, placeholder ?? "");
        else
            box.HandleCreated += (_, __) =>
            {
                if (!box.IsDisposed) SendMessage(box.Handle, EmSetCueBanner, (IntPtr)1, placeholder ?? "");
            };
    }

    internal static void SetRedraw(Control control, bool enabled)
    {
        if (control == null || control.IsDisposed || !control.IsHandleCreated) return;
        SendMessage(control.Handle, WmSetRedraw, enabled ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
    }

    internal static NativePoint GetScrollPos(RichTextBox box)
    {
        var pt = new NativePoint();
        if (box != null && !box.IsDisposed && box.IsHandleCreated)
            SendMessage(box.Handle, EmGetScrollPos, IntPtr.Zero, ref pt);
        return pt;
    }

    internal static void SetScrollPos(RichTextBox box, NativePoint pt)
    {
        if (box != null && !box.IsDisposed && box.IsHandleCreated)
            SendMessage(box.Handle, EmSetScrollPos, IntPtr.Zero, ref pt);
    }

    internal static Color ResolveOpaqueBackColor(Control control)
    {
        for (var current = control; current != null; current = current.Parent)
        {
            if (current is CardPanel card && card.SurfaceColor.A == 255) return card.SurfaceColor;
            if (current.BackColor.A == 255) return current.BackColor;
        }
        return PanelPalette.WindowBg;
    }

    internal static float DpiScale(Control control)
    {
        if (control != null && control.DeviceDpi > 0) return control.DeviceDpi / 96f;
        return 1f;
    }

    internal static int Scale(Control control, int px) => (int)Math.Round(px * DpiScale(control));

    internal static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height)));
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void DrawStatusDot(Graphics g, float x, float y, float diameter, Color accent)
    {
        float halo = diameter * 0.42f;
        using (var haloBrush = new SolidBrush(Color.FromArgb(46, accent)))
            g.FillEllipse(haloBrush, x - halo, y - halo, diameter + halo * 2f, diameter + halo * 2f);
        using (var dotBrush = new SolidBrush(accent))
            g.FillEllipse(dotBrush, x, y, diameter, diameter);
    }

    internal static Font CreateUiFont(bool chinese, float sizePt, FontStyle style = FontStyle.Regular)
    {
        string preferred = chinese ? "Microsoft YaHei UI" : "Segoe UI";
        try { return new Font(preferred, sizePt, style); }
        catch (ArgumentException) { return new Font(SystemFonts.MessageBoxFont.FontFamily, sizePt, style); }
    }

    internal static Icon LoadAppIcon()
    {
        try
        {
            string exe = typeof(NativeUi).Assembly.Location;
            if (string.IsNullOrEmpty(exe)) exe = Application.ExecutablePath;
            return !string.IsNullOrEmpty(exe) ? Icon.ExtractAssociatedIcon(exe) : null;
        }
        catch { return null; }
    }

    internal static string GetDisplayVersion()
    {
        try
        {
            var attrs = typeof(NativeUi).Assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
            if (attrs.Length > 0 && attrs[0] is AssemblyInformationalVersionAttribute info && !string.IsNullOrWhiteSpace(info.InformationalVersion))
                return info.InformationalVersion.Trim();
        }
        catch { }
        string raw = BuildVersion.FileVersion ?? "";
        if (raw.EndsWith(".0", StringComparison.Ordinal)) raw = raw.Substring(0, raw.Length - 2);
        return string.IsNullOrEmpty(raw) ? "" : "v" + raw;
    }
}

internal sealed class FontBag : IDisposable
{
    private readonly List<Font> owned = new List<Font>();

    internal Font Track(Font font)
    {
        if (font != null) owned.Add(font);
        return font;
    }

    internal void Clear()
    {
        for (int i = 0; i < owned.Count; i++)
            try { owned[i].Dispose(); } catch { }
        owned.Clear();
    }

    public void Dispose() => Clear();
}

internal class CardPanel : Panel
{
    internal Color SurfaceColor { get; set; } = PanelPalette.CardBg;
    internal Color BorderColor { get; set; } = PanelPalette.CardBorder;
    internal int CornerRadius { get; set; } = 9;
    internal bool ShowElevation { get; set; } = true;

    internal CardPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = PanelPalette.CardBg;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Color outside = NativeUi.ResolveOpaqueBackColor(Parent);
        using (var bg = new SolidBrush(outside))
            e.Graphics.FillRectangle(bg, ClientRectangle);

        if (ClientRectangle.Width < 4 || ClientRectangle.Height < 4) return;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float radius = CornerRadius * NativeUi.DpiScale(this);
        float bottomReserve = ShowElevation ? 1f : 0f;

        if (ShowElevation && ClientRectangle.Height > 8)
        {
            var shadowRect = new RectangleF(0.5f, 1.5f, ClientRectangle.Width - 1.5f, ClientRectangle.Height - 2.0f);
            using (var shadowPath = NativeUi.RoundedRect(shadowRect, radius))
            using (var shadowFill = new SolidBrush(PanelPalette.CardShadow))
                e.Graphics.FillPath(shadowFill, shadowPath);
        }

        var rect = new RectangleF(0.5f, 0.5f, ClientRectangle.Width - 1.5f, ClientRectangle.Height - 1.5f - bottomReserve);
        using (var path = NativeUi.RoundedRect(rect, radius))
        using (var fill = new SolidBrush(SurfaceColor))
        using (var pen = new Pen(BorderColor, 1f))
        {
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }
    }
}

internal sealed class RoundedInputBox : Panel
{
    private readonly Control inner;
    private bool hovered;
    private bool focused;

    internal RoundedInputBox(Control child)
    {
        inner = child;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = PanelPalette.InputBg;
        Cursor = Cursors.IBeam;

        if (inner is TextBox tb) tb.BorderStyle = BorderStyle.None;
        else if (inner is NumericUpDown nud) nud.BorderStyle = BorderStyle.None;
        inner.BackColor = PanelPalette.InputBg;
        inner.ForeColor = PanelPalette.TextPrimary;
        inner.Dock = DockStyle.None;

        inner.Enter += (_, __) => { focused = true; Invalidate(); };
        inner.Leave += (_, __) => { focused = false; Invalidate(); };
        inner.MouseEnter += (_, __) => { hovered = true; Invalidate(); };
        inner.MouseLeave += (_, __) => { hovered = false; Invalidate(); };
        inner.FontChanged += (_, __) => SyncHeightAndLayout();
        inner.EnabledChanged += (_, __) => SyncEnabled();

        Controls.Add(inner);
        SyncHeightAndLayout();
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (inner.CanFocus) inner.Focus(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); SyncHeightAndLayout(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); SyncEnabled(); }

    private void SyncEnabled()
    {
        Color bg = Enabled ? PanelPalette.InputBg : PanelPalette.DisabledBg;
        BackColor = bg;
        inner.BackColor = bg;
        Invalidate();
    }

    private void SyncHeightAndLayout()
    {
        int targetHeight = Math.Max(NativeUi.Scale(this, 34), inner.PreferredSize.Height + NativeUi.Scale(this, 12));
        if (Height != targetHeight) Height = targetHeight;
        MinimumSize = new Size(0, targetHeight);
        LayoutInner();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        LayoutInner();
    }

    private void LayoutInner()
    {
        if (inner == null) return;
        int padX = NativeUi.Scale(this, 10);
        int innerH = inner is TextBox tb ? tb.PreferredHeight : inner.PreferredSize.Height;
        int y = Math.Max(3, (Height - innerH) / 2);
        int w = Math.Max(16, Width - padX * 2);
        inner.SetBounds(padX, y, w, innerH);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Color outside = NativeUi.ResolveOpaqueBackColor(Parent);
        using (var clear = new SolidBrush(outside))
            e.Graphics.FillRectangle(clear, ClientRectangle);

        if (Width < 4 || Height < 4) return;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float radius = 6f * NativeUi.DpiScale(this);
        Color fillColor = Enabled ? PanelPalette.InputBg : PanelPalette.DisabledBg;
        Color borderColor = !Enabled ? PanelPalette.DisabledBorder
            : focused ? PanelPalette.InputFocusBorder
            : hovered ? PanelPalette.InputHoverBorder
            : PanelPalette.InputBorder;
        float borderWidth = focused && Enabled ? 1.5f : 1f;
        float inset = borderWidth * 0.5f;

        var rect = new RectangleF(inset, inset, Width - borderWidth - 0.5f, Height - borderWidth - 0.5f);
        using (var path = NativeUi.RoundedRect(rect, radius))
        using (var fill = new SolidBrush(fillColor))
        using (var pen = new Pen(borderColor, borderWidth))
        {
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }
    }
}

internal sealed class ModernComboBox : ComboBox
{
    private const int WmPaint = 0x000F;
    private const int WmPrint = 0x0317;
    private const int WmPrintClient = 0x0318;
    private bool hovered;

    internal ModernComboBox()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        BackColor = PanelPalette.InputBg;
        ForeColor = PanelPalette.TextPrimary;
        IntegralHeight = false;
        UpdateItemHeight();
    }

    private void UpdateItemHeight()
    {
        int h = Math.Max(NativeUi.Scale(this, 28), Font.Height + NativeUi.Scale(this, 9));
        if (ItemHeight != h) ItemHeight = h;
    }

    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); UpdateItemHeight(); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnDropDown(EventArgs e) { Invalidate(); base.OnDropDown(e); }
    protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool isEdit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
        bool selected = !isEdit && (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color bg = !Enabled ? PanelPalette.DisabledBg : selected ? Color.FromArgb(236, 243, 255) : PanelPalette.InputBg;
        Color fg = !Enabled ? PanelPalette.DisabledText : selected ? PanelPalette.Primary : PanelPalette.TextPrimary;
        using (var brush = new SolidBrush(bg))
            e.Graphics.FillRectangle(brush, e.Bounds);

        int padX = NativeUi.Scale(this, 10);
        var textRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y, Math.Max(1, e.Bounds.Width - padX * 2), e.Bounds.Height);
        string text = GetItemText(Items[e.Index]);
        TextRenderer.DrawText(e.Graphics, text, Font, textRect, fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WmPaint)
        {
            using (var g = Graphics.FromHwnd(Handle))
                PaintChrome(g);
        }
        else if ((m.Msg == WmPrint || m.Msg == WmPrintClient) && m.WParam != IntPtr.Zero)
        {
            using (var g = Graphics.FromHdc(m.WParam))
                PaintChrome(g);
        }
    }

    private void PaintChrome(Graphics g)
    {
        Color outside = NativeUi.ResolveOpaqueBackColor(Parent);
        using (var clear = new SolidBrush(outside))
            g.FillRectangle(clear, ClientRectangle);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        bool active = Focused || DroppedDown;
        Color bg = Enabled ? PanelPalette.InputBg : PanelPalette.DisabledBg;
        Color border = !Enabled ? PanelPalette.DisabledBorder
            : active ? PanelPalette.InputFocusBorder
            : hovered ? PanelPalette.InputHoverBorder
            : PanelPalette.InputBorder;
        float borderWidth = active && Enabled ? 1.5f : 1f;
        float inset = borderWidth * 0.5f;
        float radius = 6f * NativeUi.DpiScale(this);

        var rect = new RectangleF(inset, inset, Width - borderWidth - 0.5f, Height - borderWidth - 0.5f);
        using (var path = NativeUi.RoundedRect(rect, radius))
        using (var fill = new SolidBrush(bg))
        using (var pen = new Pen(border, borderWidth))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        int padX = NativeUi.Scale(this, 10);
        int arrowArea = NativeUi.Scale(this, 26);
        string text = SelectedIndex >= 0 ? GetItemText(Items[SelectedIndex]) : "";
        var textRect = new Rectangle(padX, 0, Math.Max(1, Width - padX - arrowArea), Height);
        TextRenderer.DrawText(g, text, Font, textRect, Enabled ? PanelPalette.TextPrimary : PanelPalette.DisabledText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

        float cx = Width - NativeUi.Scale(this, 14);
        float cy = Height / 2f + NativeUi.DpiScale(this) * 0.5f;
        float half = NativeUi.Scale(this, 4);
        float drop = NativeUi.Scale(this, 2);
        using (var pen = new Pen(Enabled ? PanelPalette.TextSecondary : PanelPalette.DisabledText, Math.Max(1.4f, 1.4f * NativeUi.DpiScale(this))))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            g.DrawLines(pen, new[]
            {
                new PointF(cx - half, cy - drop),
                new PointF(cx, cy + drop),
                new PointF(cx + half, cy - drop)
            });
        }
    }
}

internal sealed class BadgeLabel : Control
{
    private Color bgColor = Color.FromArgb(228, 238, 253);
    private Color borderColor = Color.FromArgb(196, 215, 246);
    private Color textColor = PanelPalette.Primary;

    internal BadgeLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = true;
        TabStop = false;
    }

    internal void SetColors(Color bg, Color border, Color fg)
    {
        bgColor = bg;
        borderColor = border;
        textColor = fg;
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var textSize = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
        int padX = NativeUi.Scale(this, 6);
        int padY = NativeUi.Scale(this, 3);
        return new Size(textSize.Width + padX * 2, textSize.Height + padY * 2);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent) { }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (AutoSize) Size = GetPreferredSize(Size.Empty); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); if (AutoSize) Size = GetPreferredSize(Size.Empty); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color outside = NativeUi.ResolveOpaqueBackColor(Parent);
        using (var brush = new SolidBrush(outside))
            e.Graphics.FillRectangle(brush, ClientRectangle);

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(2f, Width - 1.5f), Math.Max(2f, Height - 1.5f));
        float radius = rect.Height / 2f;
        using (var path = NativeUi.RoundedRect(rect, radius))
        using (var fill = new SolidBrush(bgColor))
        using (var pen = new Pen(borderColor, 1f))
        {
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }

        TextRenderer.DrawText(e.Graphics, Text ?? "", Font, ClientRectangle, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

internal sealed class StatusBanner : CardPanel
{
    private readonly Label messageLabel;
    private Color accentColor;
    private BannerTone tone = BannerTone.Info;

    internal StatusBanner()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        CornerRadius = 9;
        ShowElevation = false;
        Padding = new Padding(30, 10, 14, 10);
        messageLabel = new Label
        {
            AutoSize = true,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };
        Controls.Add(messageLabel);
        SetTone(BannerTone.Info);
    }

    internal string Message
    {
        get => messageLabel.Text;
        set
        {
            messageLabel.Text = value ?? "";
            PerformLayout();
            Invalidate();
        }
    }

    internal Font MessageFont
    {
        get => messageLabel.Font;
        set
        {
            messageLabel.Font = value;
            PerformLayout();
            Invalidate();
        }
    }

    internal void SetTone(BannerTone newTone)
    {
        tone = newTone;
        PanelPalette.GetToneColors(tone, out var bg, out var border, out var accent, out var text);
        SurfaceColor = bg;
        BackColor = bg;
        BorderColor = border;
        accentColor = accent;
        messageLabel.ForeColor = text;
        Invalidate();
    }

    internal void UpdateWrapWidth(int containerWidth)
    {
        int available = Math.Max(160, containerWidth - Padding.Horizontal - NativeUi.Scale(this, 8));
        if (messageLabel.MaximumSize.Width != available)
            messageLabel.MaximumSize = new Size(available, 0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float dotSize = NativeUi.Scale(this, 8);
        float x = NativeUi.Scale(this, 13);
        float y = Padding.Top + Math.Max(0f, (messageLabel.Font.Height - dotSize) / 2f);
        NativeUi.DrawStatusDot(e.Graphics, x, y, dotSize, accentColor);
    }
}

internal sealed class ModernButton : Button
{
    private bool hovered;
    private bool pressed;

    internal ButtonKind Kind { get; set; } = ButtonKind.Secondary;
    internal bool ShowShield { get; set; }
    internal int CornerRadius { get; set; } = 6;

    internal ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var textSize = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
        int padX = NativeUi.Scale(this, 13);
        int padY = NativeUi.Scale(this, 7);
        int shieldExtra = ShowShield ? NativeUi.Scale(this, 18) : 0;
        int w = Math.Max(MinimumSize.Width, textSize.Width + padX * 2 + shieldExtra);
        int h = Math.Max(MinimumSize.Height, Math.Max(NativeUi.Scale(this, 34), textSize.Height + padY * 2));
        return new Size(w, h);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent) { }
    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) { hovered = false; pressed = false; } Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color outside = NativeUi.ResolveOpaqueBackColor(Parent);
        using (var clear = new SolidBrush(outside))
            e.Graphics.FillRectangle(clear, ClientRectangle);

        Color bg, border, fg;
        if (!Enabled)
        {
            bg = PanelPalette.DisabledBg;
            border = PanelPalette.DisabledBorder;
            fg = PanelPalette.DisabledText;
        }
        else
        {
            switch (Kind)
            {
                case ButtonKind.Primary:
                    bg = pressed ? PanelPalette.PrimaryPressed : hovered ? PanelPalette.PrimaryHover : PanelPalette.Primary;
                    border = bg;
                    fg = Color.White;
                    break;
                case ButtonKind.Danger:
                    bg = pressed ? PanelPalette.DangerPressed : hovered ? PanelPalette.DangerHover : PanelPalette.SecondaryBg;
                    border = hovered || pressed ? Color.FromArgb(220, 104, 104) : PanelPalette.DangerBorder;
                    fg = PanelPalette.DangerText;
                    break;
                case ButtonKind.Subtle:
                    bg = pressed ? PanelPalette.SubtlePressed : hovered ? PanelPalette.SubtleHover : PanelPalette.SubtleBg;
                    border = PanelPalette.SubtleBorder;
                    fg = PanelPalette.TextPrimary;
                    break;
                default:
                    bg = pressed ? PanelPalette.SecondaryPressed : hovered ? PanelPalette.SecondaryHover : PanelPalette.SecondaryBg;
                    border = PanelPalette.SecondaryBorder;
                    fg = PanelPalette.TextPrimary;
                    break;
            }
        }

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float radius = CornerRadius * NativeUi.DpiScale(this);
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(2f, Width - 1.5f), Math.Max(2f, Height - 1.5f));
        using (var path = NativeUi.RoundedRect(rect, radius))
        using (var fill = new SolidBrush(bg))
        using (var pen = new Pen(border, 1f))
        {
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }

        if (Focused && ShowFocusCues && Enabled)
        {
            var focusRect = new RectangleF(2f, 2f, Math.Max(2f, Width - 4.5f), Math.Max(2f, Height - 4.5f));
            using (var focusPath = NativeUi.RoundedRect(focusRect, Math.Max(2f, radius - 1.5f)))
            using (var focusPen = new Pen(Kind == ButtonKind.Primary ? Color.FromArgb(190, 255, 255, 255) : PanelPalette.FocusRing, 1.5f))
                e.Graphics.DrawPath(focusPen, focusPath);
        }

        string label = Text ?? "";
        if (!ShowShield)
        {
            TextRenderer.DrawText(e.Graphics, label, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            return;
        }

        var textSize = TextRenderer.MeasureText(label, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        int shieldW = NativeUi.Scale(this, 12);
        int gap = NativeUi.Scale(this, 6);
        int totalW = shieldW + gap + textSize.Width;
        int startX = Math.Max(NativeUi.Scale(this, 8), (Width - totalW) / 2);

        int shieldH = NativeUi.Scale(this, 14);
        int sy = (Height - shieldH) / 2;
        DrawShield(e.Graphics, startX, sy, shieldW, shieldH, fg);

        var textRect = new Rectangle(startX + shieldW + gap, 0, Math.Max(1, Width - (startX + shieldW + gap) - NativeUi.Scale(this, 6)), Height);
        TextRenderer.DrawText(e.Graphics, label, Font, textRect, fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    private static void DrawShield(Graphics g, int x, int y, int w, int h, Color color)
    {
        float fx = x;
        float fy = y;
        float fw = w;
        float fh = h;
        using (var path = new GraphicsPath())
        {
            path.AddLine(fx + fw * 0.5f, fy, fx + fw, fy + fh * 0.18f);
            path.AddLine(fx + fw, fy + fh * 0.18f, fx + fw * 0.92f, fy + fh * 0.62f);
            path.AddQuad(fx + fw * 0.92f, fy + fh * 0.62f, fx + fw * 0.78f, fy + fh * 0.88f, fx + fw * 0.5f, fy + fh);
            path.AddQuad(fx + fw * 0.5f, fy + fh, fx + fw * 0.22f, fy + fh * 0.88f, fx + fw * 0.08f, fy + fh * 0.62f);
            path.AddLine(fx + fw * 0.08f, fy + fh * 0.62f, fx, fy + fh * 0.18f);
            path.CloseFigure();
            using (var pen = new Pen(color, Math.Max(1.2f, fw / 9f)))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, path);
            }
            using (var fill = new SolidBrush(Color.FromArgb(55, color)))
                g.FillPath(fill, path);
        }
    }
}

internal static class GraphicsPathExtensions
{
    internal static void AddQuad(this GraphicsPath path, float x0, float y0, float cx, float cy, float x1, float y1)
    {
        float c1x = x0 + (2f / 3f) * (cx - x0);
        float c1y = y0 + (2f / 3f) * (cy - y0);
        float c2x = x1 + (2f / 3f) * (cx - x1);
        float c2y = y1 + (2f / 3f) * (cy - y1);
        path.AddBezier(x0, y0, c1x, c1y, c2x, c2y, x1, y1);
    }
}
