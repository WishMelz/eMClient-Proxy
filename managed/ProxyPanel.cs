using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class ProxyPanel : Form
{
    private readonly TextBox path = new TextBox();
    private readonly TextBox host = new TextBox { Text = ProxyOptions.DefaultHost };
    private readonly NumericUpDown port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = ProxyOptions.DefaultPort };
    private readonly ModernComboBox protocol = new ModernComboBox { Dock = DockStyle.Fill };
    private readonly TextBox username = new TextBox();
    private readonly TextBox password = new TextBox { UseSystemPasswordChar = true };
    private readonly StatusBanner statusBanner = new StatusBanner { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 14) };
    private readonly StatusBanner feedbackBanner = new StatusBanner { Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0), Visible = false };
    private readonly ProgressBar busyBar = new ProgressBar { Dock = DockStyle.Top, Height = 3, Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 24, Visible = false };
    private readonly Label titleLabel = new Label { Text = "eMClient-Proxy", AutoSize = true, ForeColor = PanelPalette.TextPrimary, Margin = new Padding(0) };
    private readonly Label subtitleLabel = new Label { AutoSize = true, ForeColor = PanelPalette.TextSecondary, Margin = new Padding(0, 2, 0, 0) };
    private readonly BadgeLabel versionBadge = new BadgeLabel { Margin = new Padding(10, 9, 0, 0) };
    private readonly Label locationCaption = new Label { AutoSize = true, ForeColor = PanelPalette.TextPrimary, Margin = new Padding(0, 0, 0, 10) };
    private readonly Label proxyCaption = new Label { AutoSize = true, ForeColor = PanelPalette.TextPrimary, Margin = new Padding(0) };
    private readonly Label hint = new Label { AutoSize = true, ForeColor = PanelPalette.TextSecondary, Margin = new Padding(0, 10, 0, 0) };
    private readonly TableLayoutPanel controls;
    private readonly ModernButton install;
    private readonly ModernButton save;
    private readonly ModernButton uninstall;
    private readonly ModernButton openLog;
    private readonly ModernButton togglePassword;
    private readonly LinkLabel updateLink = new LinkLabel { AutoSize = true, LinkColor = PanelPalette.TextPrimary, Margin = new Padding(0, 2, 0, 0), Visible = false };
    private ReleaseCheck availableRelease;
    private readonly FontBag fonts = new FontBag();
    private readonly FontBag staticFonts = new FontBag();
    private bool? appliedChineseFont;
    private readonly Icon appIcon;
    private string loadedPath;
    private LogWindow logWindow;
    private readonly PanelLanguage language = new PanelLanguage(CultureInfo.CurrentUICulture);
    private readonly List<Action> localized = new List<Action>();
    private Func<string> feedbackText = () => "";
    private bool feedbackError;
    private bool feedbackBusy;
    private bool passwordVisible;
    private bool ready;
    private string T(string zh, string en) => language.Text(zh, en);
    private bool updating;

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ProxyPanel());
    }

    private ProxyPanel()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PanelPalette.WindowBg;
        ForeColor = PanelPalette.TextPrimary;
        MaximizeBox = false;
        appIcon = NativeUi.LoadAppIcon();
        if (appIcon != null) Icon = appIcon;

        protocol.Items.AddRange(new object[] { "SOCKS5", "HTTP CONNECT" });
        protocol.SelectedIndex = 0;

        controls = new TableLayoutPanel
        {
            ColumnCount = 1,
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 18, 22, 20),
            AutoScroll = true,
            BackColor = PanelPalette.WindowBg
        };
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(controls);
        Controls.Add(busyBar);

        // Header
        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 0, 0, 8), BackColor = Color.Transparent };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleBox = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0), BackColor = Color.Transparent };
        titleBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var titleRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0), BackColor = Color.Transparent };
        string displayVersion = NativeUi.GetDisplayVersion();
        versionBadge.Text = displayVersion;
        versionBadge.Visible = !string.IsNullOrEmpty(displayVersion);
        titleRow.Controls.Add(titleLabel);
        titleRow.Controls.Add(versionBadge);
        titleBox.Controls.Add(titleRow, 0, 0);
        titleBox.Controls.Add(subtitleLabel, 0, 1);
        titleBox.Controls.Add(updateLink, 0, 2);
        updateLink.LinkClicked += (_, __) => OpenRelease();
        Localize(UpdateReleaseLink);

        var langPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Anchor = AnchorStyles.Top | AnchorStyles.Right, Margin = new Padding(12, 6, 0, 0), BackColor = Color.Transparent };
        var languageLabel = new Label { AutoSize = true, ForeColor = PanelPalette.TextSecondary, Margin = new Padding(0, 7, 8, 0) };
        var languagePicker = new ModernComboBox { Width = 178, Margin = new Padding(0) };
        languagePicker.Items.AddRange(new object[] { "跟随系统 / System", "简体中文", "English" });
        languagePicker.SelectedIndex = language.Choice == "zh" ? 1 : language.Choice == "en" ? 2 : 0;
        Localize(() => languagePicker.AccessibleName = languageLabel.Text = T("语言", "Language"));
        languagePicker.SelectedIndexChanged += (_, __) => ChangeLanguage(languagePicker.SelectedIndex);
        langPanel.Controls.Add(languageLabel);
        langPanel.Controls.Add(languagePicker);

        header.Controls.Add(titleBox, 0, 0);
        header.Controls.Add(langPanel, 1, 0);
        Row(header);

        // Status banner
        Row(statusBanner);

        // Card 1: Installation directory
        var locationCard = new CardPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(16, 13, 16, 15), Margin = new Padding(0, 0, 0, 14) };
        var locationStack = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0), BackColor = Color.Transparent };
        locationStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Localize(() => locationCaption.Text = T("eM Client 安装位置", "eM Client installation"));
        locationStack.Controls.Add(locationCaption, 0, 0);

        var locations = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 3, Margin = new Padding(0), BackColor = Color.Transparent };
        locations.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        locations.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        locations.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var pathFrame = new RoundedInputBox(path) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
        var browseBtn = CreateButton("浏览…", "Browse…", Browse, ButtonKind.Secondary, false, 84);
        browseBtn.Margin = new Padding(0, 0, 6, 0);
        var detectBtn = CreateButton("自动识别", "Auto-detect", Detect, ButtonKind.Subtle, false, 90);
        detectBtn.Margin = new Padding(0);
        locations.Controls.Add(pathFrame, 0, 0);
        locations.Controls.Add(browseBtn, 1, 0);
        locations.Controls.Add(detectBtn, 2, 0);
        Localize(() =>
        {
            path.AccessibleName = T("eM Client 安装位置", "eM Client installation");
            NativeUi.SetCueBanner(path, T("选择 MailClient.exe 或输入安装目录", "Select MailClient.exe or enter folder path"));
        });
        path.TextChanged += (_, __) => { if (!updating) RefreshStatus(path.Text); };
        path.Leave += (_, __) => LoadPath(path.Text, false);
        path.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { LoadPath(path.Text, false); e.SuppressKeyPress = true; } };
        locationStack.Controls.Add(locations, 0, 1);
        locationCard.Controls.Add(locationStack);
        Row(locationCard);

        // Card 2: Proxy settings
        var proxyCard = new CardPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(16, 13, 16, 15), Margin = new Padding(0, 0, 0, 16) };
        var proxyStack = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0), BackColor = Color.Transparent };
        proxyStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var proxyHeader = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 0, 0, 11), BackColor = Color.Transparent };
        proxyHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        proxyHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Localize(() => proxyCaption.Text = T("代理设置", "Proxy settings"));
        proxyHeader.Controls.Add(proxyCaption, 0, 0);
        proxyStack.Controls.Add(proxyHeader, 0, 0);

        var fields = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 4, Margin = new Padding(0), BackColor = Color.Transparent };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        var hostFrame = new RoundedInputBox(host) { Dock = DockStyle.Fill };
        var portFrame = new RoundedInputBox(port) { Dock = DockStyle.Fill };
        var usernameFrame = new RoundedInputBox(username) { Dock = DockStyle.Fill };
        var passwordFrame = new RoundedInputBox(password) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0) };

        var passwordBox = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0), BackColor = Color.Transparent };
        passwordBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        passwordBox.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        togglePassword = CreateButton("显示", "Show", TogglePasswordVisibility, ButtonKind.Subtle, false, 58);
        togglePassword.Margin = new Padding(0);
        passwordBox.Controls.Add(passwordFrame, 0, 0);
        passwordBox.Controls.Add(togglePassword, 1, 0);

        AddField(fields, "协议", "Protocol", protocol, 0, 0);
        AddField(fields, "代理地址", "Host", hostFrame, 0, 1, host);
        AddField(fields, "端口", "Port", portFrame, 2, 1, port);
        AddField(fields, "代理账号", "Username", usernameFrame, 0, 2, username);
        AddField(fields, "代理密码", "Password", passwordBox, 2, 2, password);
        Localize(() =>
        {
            NativeUi.SetCueBanner(host, ProxyOptions.DefaultHost);
            NativeUi.SetCueBanner(username, T("可选，非邮箱账号", "Optional (proxy user)"));
            NativeUi.SetCueBanner(password, T("可选", "Optional"));
            UpdatePasswordToggleText();
        });
        proxyStack.Controls.Add(fields, 0, 1);

        Localize(() => hint.Text = T("代理地址可填主机名或 IP 地址。代理无需认证时，账号和密码均可留空。",
            "Enter a proxy hostname or IP address. Leave credentials blank if authentication is not required."));
        proxyStack.Controls.Add(hint, 0, 2);
        proxyCard.Controls.Add(proxyStack);
        Row(proxyCard);

        // Action bar
        var actionBar = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 5, Margin = new Padding(0), BackColor = Color.Transparent };
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        install = CreateButton("一键安装 / 升级", "Install / Upgrade", async () => await Run("Install"), ButtonKind.Primary, true, 132);
        install.Margin = new Padding(0, 0, 8, 0);
        save = CreateButton("保存配置", "Save Settings", async () => await Run("Save"), ButtonKind.Secondary, true, 100);
        save.Margin = new Padding(0, 0, 8, 0);
        uninstall = CreateButton("一键卸载", "Uninstall", async () => await Run("Uninstall"), ButtonKind.Danger, true, 98);
        uninstall.Margin = new Padding(0, 0, 8, 0);
        openLog = CreateButton("打开日志", "Open Live Log", ShowLog, ButtonKind.Subtle, false, 96);
        openLog.Anchor = AnchorStyles.Right;
        openLog.Margin = new Padding(8, 0, 0, 0);

        actionBar.Controls.Add(install, 0, 0);
        actionBar.Controls.Add(save, 1, 0);
        actionBar.Controls.Add(uninstall, 2, 0);
        actionBar.Controls.Add(openLog, 4, 0);
        Row(actionBar);

        // Feedback banner
        Row(feedbackBanner);

        Localize(() =>
        {
            Text = T("eMClient-Proxy 控制面板", "eMClient-Proxy Control Panel");
            subtitleLabel.Text = T("为 eM Client 提供 SOCKS5 / HTTP CONNECT 邮件代理", "SOCKS5 / HTTP CONNECT mail proxy for eM Client");
        });

        var badgeFont = staticFonts.Track(NativeUi.CreateUiFont(false, 8.5f, FontStyle.Bold));
        versionBadge.Font = badgeFont;

        ClientSize = new Size(760, 496);
        MinimumSize = new Size(680, 460);
        ApplyTypography();
        ResumeLayout(false);
        PerformLayout();

        Resize += (_, __) => UpdateWrappingWidths();
        Shown += async (_, __) =>
        {
            ready = true;
            UpdateWrappingWidths();
            FitWindowHeight();
            await CheckForRelease();
        };
        Disposed += (_, __) =>
        {
            fonts.Dispose();
            staticFonts.Dispose();
            appIcon?.Dispose();
        };

        Detect();
        UpdateWrappingWidths();
    }

    private async Task CheckForRelease()
    {
        try
        {
            var release = await ReleaseCheck.FindUpdate();
            if (IsDisposed || release == null) return;
            availableRelease = release;
            UpdateReleaseLink();
            UpdateWrappingWidths();
            FitWindowHeight();
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException || e is OperationCanceledException || e is IOException || e is ArgumentException || e is InvalidOperationException)
        {
            // Update checking is optional when GitHub is unreachable or returns unusable metadata.
            Debug.WriteLine(e.Message);
        }
    }

    private void UpdateReleaseLink()
    {
        if (availableRelease == null) return;
        updateLink.Text = T("有新版本 ", "Update available: ") + availableRelease.Tag;
        updateLink.Visible = true;
    }

    private void OpenRelease()
    {
        if (availableRelease == null) return;
        try { Process.Start(new ProcessStartInfo(availableRelease.Page.AbsoluteUri) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception)
        {
            ShowFeedback("无法打开浏览器，请从 README 中的 GitHub 链接访问 Releases。", "Could not open a browser. Visit Releases using the GitHub link in the README.", true);
        }
    }

    private void ApplyTypography()
    {
        bool zh = language.IsChinese;
        if (appliedChineseFont == zh) return;
        appliedChineseFont = zh;

        var body = NativeUi.CreateUiFont(zh, 9.5f);
        var title = NativeUi.CreateUiFont(zh, 17f, FontStyle.Bold);
        var subtitle = NativeUi.CreateUiFont(zh, 9f);
        var caption = NativeUi.CreateUiFont(zh, 10f, FontStyle.Bold);
        var hintFont = NativeUi.CreateUiFont(zh, 8.75f);
        var statusFont = NativeUi.CreateUiFont(zh, 9.5f, FontStyle.Bold);

        Font = body;
        titleLabel.Font = title;
        subtitleLabel.Font = subtitle;
        locationCaption.Font = caption;
        proxyCaption.Font = caption;
        hint.Font = hintFont;
        statusBanner.MessageFont = statusFont;
        feedbackBanner.MessageFont = body;
        togglePassword.Font = hintFont;

        fonts.Clear();
        fonts.Track(body);
        fonts.Track(title);
        fonts.Track(subtitle);
        fonts.Track(caption);
        fonts.Track(hintFont);
        fonts.Track(statusFont);
    }

    private void UpdateWrappingWidths()
    {
        int inner = Math.Max(320, controls.ClientSize.Width - controls.Padding.Horizontal - 6);
        statusBanner.UpdateWrapWidth(inner);
        feedbackBanner.UpdateWrapWidth(inner);
        int cardInner = Math.Max(260, inner - 36);
        if (hint.MaximumSize.Width != cardInner) hint.MaximumSize = new Size(cardInner, 0);
    }

    private void FitWindowHeight()
    {
        if (!ready || IsDisposed) return;
        controls.PerformLayout();
        int bottom = 0;
        foreach (Control child in controls.Controls)
        {
            if (child.Visible) bottom = Math.Max(bottom, child.Bottom + child.Margin.Bottom);
        }
        int needed = bottom + controls.Padding.Bottom;
        int minH = Math.Max(MinimumSize.Height - (Height - ClientSize.Height), needed);
        int maxH = Screen.FromControl(this).WorkingArea.Height - (Height - ClientSize.Height) - 40;
        int target = Math.Min(maxH, Math.Max(minH, needed));
        if (Math.Abs(ClientSize.Height - target) > 2)
            ClientSize = new Size(ClientSize.Width, target);
    }

    private void TogglePasswordVisibility()
    {
        passwordVisible = !passwordVisible;
        password.UseSystemPasswordChar = !passwordVisible;
        UpdatePasswordToggleText();
    }

    private void UpdatePasswordToggleText()
    {
        if (togglePassword == null) return;
        togglePassword.Text = passwordVisible ? T("隐藏", "Hide") : T("显示", "Show");
    }

    private void ShowLog()
    {
        if (logWindow == null || logWindow.IsDisposed)
        {
            logWindow = new LogWindow(language);
            logWindow.Show(this);
        }
        else
        {
            if (logWindow.WindowState == FormWindowState.Minimized) logWindow.WindowState = FormWindowState.Normal;
            logWindow.Activate();
        }
    }

    private void Row(Control control)
    {
        controls.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        controls.Controls.Add(control, 0, controls.RowCount++);
    }

    private void Localize(Action apply)
    {
        localized.Add(apply);
        apply();
    }

    private void ChangeLanguage(int selection)
    {
        bool saved = language.Select(selection == 1 ? "zh" : selection == 2 ? "en" : "auto");
        SuspendLayout();
        ApplyTypography();
        foreach (var apply in localized) apply();
        logWindow?.ApplyLanguage();
        RefreshStatus(path.Text);
        UpdateFeedbackDisplay();
        ResumeLayout(true);
        UpdateWrappingWidths();
        FitWindowHeight();
        if (!saved) ShowFeedback("本次切换已生效，无法保存语言偏好。", "Language changed for this session. The preference could not be saved.", true);
    }

    private ModernButton CreateButton(string zh, string en, Action click, ButtonKind kind, bool shield, int minWidth)
    {
        var button = new ModernButton
        {
            Kind = kind,
            ShowShield = shield,
            MinimumSize = new Size(minWidth, 34),
            Margin = new Padding(0, 2, 6, 2)
        };
        Localize(() => button.Text = T(zh, en));
        button.Click += (_, __) => click();
        return button;
    }

    private void AddField(TableLayoutPanel table, string zh, string en, Control input, int column, int row, Control accessibleTarget = null)
    {
        var label = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = PanelPalette.TextSecondary,
            Margin = new Padding(0, 8, 10, 8)
        };
        var target = accessibleTarget ?? input;
        Localize(() => target.AccessibleName = label.Text = T(zh, en));
        table.Controls.Add(label, column, row);
        input.Margin = new Padding(0, 4, column == 0 ? 18 : 0, 4);
        table.Controls.Add(input, column + 1, row);
    }

    private void Browse()
    {
        using (var dialog = new OpenFileDialog { Filter = "eM Client (MailClient.exe)|MailClient.exe", Title = T("选择 eM Client 的 MailClient.exe", "Select MailClient.exe"), CheckFileExists = true })
        {
            if (dialog.ShowDialog(this) == DialogResult.OK) LoadPath(dialog.FileName, true);
        }
    }

    private static string Normalize(string value)
    {
        string item = value.Trim().Trim('"');
        if (item.Length == 0) return "";
        try
        {
            item = Path.GetFullPath(Environment.ExpandEnvironmentVariables(item));
            if (string.Equals(Path.GetFileName(item), "MailClient.exe", StringComparison.OrdinalIgnoreCase)) item = Path.GetDirectoryName(item);
            return item.TrimEnd(Path.DirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) { return ""; }
    }

    private static bool Valid(string directory) => directory.Length != 0 && File.Exists(Path.Combine(directory, "MailClient.exe")) &&
        File.Exists(Path.Combine(directory, "MailClient.runtimeconfig.json"));

    private void Detect()
    {
        string found = Candidates().Select(Normalize).FirstOrDefault(Valid);
        LoadPath(found ?? "", true);
        if (found == null) ShowFeedback("未找到 eM Client，请浏览或输入安装目录。", "eM Client was not found. Browse or enter its installation folder.", true);
    }

    private static IEnumerable<string> Candidates()
    {
        foreach (var process in Process.GetProcessesByName("MailClient"))
        {
            using (process)
            {
                string filename = null;
                try { filename = process.MainModule.FileName; }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException) { }
                if (!string.IsNullOrEmpty(filename)) yield return filename;
            }
        }
        foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        foreach (RegistryView view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        using (var root = RegistryKey.OpenBaseKey(hive, view))
        using (var app = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\MailClient.exe"))
        using (var products = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
        {
            if (app?.GetValue(null) is string executable) yield return executable;
            if (products == null) continue;
            foreach (string key in products.GetSubKeyNames())
            using (var product = products.OpenSubKey(key))
            {
                if (!(product?.GetValue("DisplayName") is string name) || !name.StartsWith("eM Client", StringComparison.OrdinalIgnoreCase)) continue;
                if (product.GetValue("InstallLocation") is string location) yield return location;
                if (product.GetValue("DisplayIcon") is string icon)
                {
                    int comma = icon.LastIndexOf(',');
                    if (comma > 0 && int.TryParse(icon.Substring(comma + 1), out _)) icon = icon.Substring(0, comma);
                    yield return icon;
                }
            }
        }
        foreach (string common in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") })
            if (!string.IsNullOrEmpty(common)) yield return Path.Combine(common, "eM Client");
    }

    private void LoadPath(string value, bool force)
    {
        string directory = Normalize(value);
        if (!Valid(directory)) { RefreshStatus(value); return; }
        if (!force && string.Equals(loadedPath, directory, StringComparison.OrdinalIgnoreCase)) return;
        updating = true;
        try
        {
            loadedPath = directory;
            path.Text = directory;
            host.Text = ProxyOptions.DefaultHost;
            port.Value = ProxyOptions.DefaultPort;
            protocol.SelectedIndex = 0;
            username.Clear();
            password.Clear();

            string config = Path.Combine(directory, "MailClient.proxy.json");
            ShowFeedback("", "", false);
            if (File.Exists(config))
            {
                var json = ReadObject(config);
                var options = new ProxyOptions
                {
                    Host = Setting(json, "host", ProxyOptions.DefaultHost),
                    Port = json.TryGetValue("port", out var valuePort) && valuePort is int savedPort ? savedPort : 0,
                    Protocol = Setting(json, "protocol", "socks5"), Username = Setting(json, "username", ""),
                    PasswordProtected = Setting(json, "passwordProtected", "")
                };
                host.Text = options.Host;
                if (options.Port >= 1 && options.Port <= 65535) port.Value = options.Port;
                protocol.SelectedIndex = options.Protocol == "http" ? 1 : 0;
                username.Text = options.Username;
                password.Text = options.ReadPassword(language.IsChinese);
                options.Validate(password.Text, language.IsChinese);
            }
        }
        catch
        {
            ShowFeedback("无法读取现有代理配置。请核对设置，必要时重新输入密码后保存。",
                "Could not load existing proxy settings. Check the settings and re-enter the password if needed before saving.", true);
        }
        finally { updating = false; RefreshStatus(directory); }
    }

    private static string Setting(Dictionary<string, object> json, string key, string fallback) =>
        json.TryGetValue(key, out var value) ? value as string ?? throw new IOException("Invalid proxy setting: " + key) : fallback;

    private static Dictionary<string, object> ReadObject(string file) => new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(file));

    private void RefreshStatus(string value)
    {
        string directory = Normalize(value);
        bool exists = Valid(directory);
        bool owns = false;
        bool hookPresent = false;
        bool complete = false;
        bool needsUpgrade = false;
        bool versionSupported = false;
        bool runtimeSupported = false;
        string version = "";
        if (exists)
        {
            try
            {
                var fileVersion = FileVersionInfo.GetVersionInfo(Path.Combine(directory, "MailClient.exe"));
                version = fileVersion.FileVersion;
                versionSupported = fileVersion.FileMajorPart == 10;
                var runtime = ReadObject(Path.Combine(directory, "MailClient.runtimeconfig.json"));
                var runtimeOptions = (Dictionary<string, object>)runtime["runtimeOptions"];
                runtimeSupported = runtimeOptions.TryGetValue("tfm", out var tfm) && tfm is string framework && framework == "net8.0";
                var properties = (Dictionary<string, object>)runtimeOptions["configProperties"];
                string folder = Path.Combine(directory, "eMClient-Proxy.Managed");
                string hook = Path.Combine(folder, "eMClient.Proxy.Managed.dll");
                owns = File.Exists(Path.Combine(folder, "eMClient-Proxy.Managed.v1"));
                hookPresent = properties.TryGetValue("STARTUP_HOOKS", out var list) && list is string items && items.Split(';').Contains(hook, StringComparer.OrdinalIgnoreCase);
                complete = hookPresent && File.Exists(hook) && File.Exists(Path.Combine(folder, "0Harmony.dll"));
                string installedVersion = complete ? FileVersionInfo.GetVersionInfo(hook).FileVersion : "";
                needsUpgrade = complete && installedVersion != BuildVersion.FileVersion;

                string stateText = needsUpgrade
                    ? T("已安装其他版本", "Different plugin version installed") + FormatVersionHint(installedVersion)
                    : complete ? T("插件已注册", "Plugin registered")
                    : owns || hookPresent ? T("插件待修复", "Plugin needs repair")
                    : T("插件未安装", "Plugin not installed");

                if (!versionSupported || !runtimeSupported)
                {
                    stateText += !versionSupported
                        ? T("（仅支持 eM Client 10.x）", " (requires eM Client 10.x)")
                        : T("（需要 .NET 8 客户端）", " (requires a .NET 8 client)");
                    statusBanner.SetTone(BannerTone.Error);
                }
                else if (needsUpgrade || (!complete && (owns || hookPresent)))
                    statusBanner.SetTone(BannerTone.Warning);
                else if (complete)
                    statusBanner.SetTone(BannerTone.Success);
                else
                    statusBanner.SetTone(BannerTone.Info);

                statusBanner.Message = "eM Client " + (version ?? T("版本未知", "unknown version")) + "  ·  " + stateText;
            }
            catch
            {
                statusBanner.SetTone(BannerTone.Warning);
                runtimeSupported = false;
                statusBanner.Message = !versionSupported && version != ""
                    ? T("仅支持 eM Client 10.x。", "Only eM Client 10.x is supported.")
                    : T("已找到 eM Client，无法读取插件状态。", "eM Client found. Could not read plugin status.");
            }
        }
        else
        {
            statusBanner.SetTone(BannerTone.Neutral);
            statusBanner.Message = T("请选择包含 MailClient.exe 的安装目录", "Select the folder that contains MailClient.exe.");
        }
        install.Enabled = versionSupported && runtimeSupported;
        save.Enabled = install.Enabled && !needsUpgrade;
        uninstall.Enabled = owns || hookPresent;
    }

    private static string FormatVersionHint(string installedVersion)
    {
        if (string.IsNullOrWhiteSpace(installedVersion)) return "";
        string current = installedVersion.EndsWith(".0", StringComparison.Ordinal) ? installedVersion.Substring(0, installedVersion.Length - 2) : installedVersion;
        string target = NativeUi.GetDisplayVersion();
        return string.IsNullOrEmpty(target) ? " (v" + current + ")" : " (v" + current + " → " + target + ")";
    }

    private async Task Run(string action)
    {
        LoadPath(path.Text, false);
        string directory = Normalize(path.Text);
        if (!Valid(directory)) { ShowFeedback("请选择有效的 eM Client 安装位置。", "Select a valid eM Client installation.", true); return; }
        string temp = null;
        controls.Enabled = false;
        busyBar.Visible = true;
        UseWaitCursor = true;
        try
        {
            if (action != "Save")
            {
                var processes = Process.GetProcessesByName("MailClient");
                foreach (var process in processes) process.Dispose();
                if (processes.Length != 0) { ShowFeedback("请完全退出 eM Client 后重试。", "Exit eM Client completely, then try again.", true); return; }
            }
            temp = Path.Combine(Path.GetTempPath(), "eMClient-Proxy-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            string settings = null;
            if (action != "Uninstall")
            {
                var options = new ProxyOptions { Host = host.Text, Port = (int)port.Value, Protocol = protocol.SelectedIndex == 1 ? "http" : "socks5", Username = username.Text };
                options.Validate(password.Text, language.IsChinese);
                options.SetPassword(password.Text);
                settings = Path.Combine(temp, "settings.json");
                File.WriteAllText(settings, new JavaScriptSerializer().Serialize(new { host = options.Host, port = options.Port, protocol = options.Protocol, username = options.Username, passwordProtected = options.PasswordProtected }), new UTF8Encoding(false));
            }
            ShowFeedback("正在处理，Windows 可能会请求管理员权限。", "Working… Windows may request administrator approval.", false, true);
            await Task.Run(() => Apply(action, directory, settings, temp));
            RefreshStatus(directory);
            if (action == "Install") ShowFeedback("安装完成。请从原快捷方式打开 eM Client。", "Installed. Open eM Client using your usual shortcut.", false);
            else if (action == "Uninstall") ShowFeedback("卸载完成。代理配置已保留。", "Uninstalled. Proxy settings were kept.", false);
            else ShowFeedback("已保存。新建的邮件连接会使用此配置。", "Saved. New mail connections will use these settings.", false);
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { ShowFeedback("已取消管理员授权。", "Administrator approval was canceled.", true); }
        catch (Exception e) { ShowFeedback("操作失败。" + Environment.NewLine + e.Message, "Operation failed." + Environment.NewLine + e.Message, true); }
        finally
        {
            if (temp != null)
            {
                foreach (string name in new[] { "settings.json", "result.txt" })
                    try { File.Delete(Path.Combine(temp, name)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                try { Directory.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            UseWaitCursor = false;
            busyBar.Visible = false;
            controls.Enabled = true;
        }
    }

    private static string Quote(string value) => "'" + value.Replace("'", "''") + "'";

    private void Apply(string action, string directory, string settings, string temp)
    {
        string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Manage-MailProxy.ps1");
        if (!File.Exists(script)) throw new IOException(T("安装脚本缺失，请完整解压安装包。", "Installer script is missing. Extract the complete ZIP package."));
        string result = Path.Combine(temp, "result.txt");
        string command = "$ErrorActionPreference='Stop'; try { & " + Quote(script) + " " + action + " -InstallDir " + Quote(directory) + " -Quiet -Language " + language.Code +
            (settings == null ? "" : " -SettingsFile " + Quote(settings)) + "; exit 0 } catch { [IO.File]::WriteAllText(" + Quote(result) + ", $_.Exception.Message); exit 1 }";
        string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\WindowsPowerShell\v1.0\powershell.exe");
        var start = new ProcessStartInfo(powershell, "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(command)))
        { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory };
        using (var process = Process.Start(start))
        {
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new IOException(File.Exists(result) ? File.ReadAllText(result) : T("Windows PowerShell 退出码：", "Windows PowerShell exit code: ") + process.ExitCode);
        }
    }

    private void ShowFeedback(string zh, string en, bool error, bool busy = false)
    {
        feedbackError = error;
        feedbackBusy = busy;
        feedbackText = () => T(zh, en);
        UpdateFeedbackDisplay();
    }

    private void UpdateFeedbackDisplay()
    {
        string text = feedbackText();
        if (string.IsNullOrEmpty(text))
        {
            feedbackBanner.Visible = false;
            feedbackBanner.Message = "";
            FitWindowHeight();
            return;
        }
        feedbackBanner.SetTone(feedbackError ? BannerTone.Error : feedbackBusy ? BannerTone.Info : BannerTone.Success);
        feedbackBanner.Message = text;
        feedbackBanner.Visible = true;
        UpdateWrappingWidths();
        FitWindowHeight();
    }
}
