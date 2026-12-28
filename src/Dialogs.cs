using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace ScrcpyManager
{
    public class AddDeviceDialog : Form
    {
        private TextBox _addressBox;
        private TextBox _nameBox;
        private Label _errorLabel;
        private readonly bool _darkMode;
        private Panel _manualPanel;
        private Panel _pairPanel;
        private ModernButton _tabManualBtn;
        private ModernButton _tabPairBtn;
        private TextBox _pairAddrBox;
        private TextBox _pairCodeBox;
        private TextBox _connectAddrBox;
        private Label _pairStatusLabel;
        private ModernButton _doPairBtn;
        private ModernButton _pairAndAddBtn;
        private bool _pairSucceeded;

        public string HostAddress { get; private set; }
        public int DevicePort { get; private set; }
        public string DeviceName { get; private set; }

        public AddDeviceDialog() : this(false) { }

        public AddDeviceDialog(bool darkMode)
        {
            _darkMode = darkMode;
            ThemePalette palette = AppTheme.For(darkMode);
            Text = "添加设备";
            Font = new Font("Microsoft YaHei UI", 9.5F);
            BackColor = palette.DialogBg;
            ForeColor = palette.Text;
            ClientSize = new Size(500, 468);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;

            Label title = new Label();
            title.Text = "添加设备";
            title.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(22, 14);
            title.ForeColor = palette.Text;
            Controls.Add(title);

            Label topHint = new Label();
            topHint.Text = "USB 数据线连接的设备插上后会自动出现；无线连接可选择手动 IP 或安卓 11+ 配对码配对。";
            topHint.AutoEllipsis = true;
            topHint.Size = new Size(456, 22);
            topHint.Location = new Point(22, 44);
            topHint.Font = new Font("Microsoft YaHei UI", 8.5F);
            topHint.ForeColor = palette.Muted;
            Controls.Add(topHint);

            _tabManualBtn = new ModernButton();
            _tabManualBtn.Text = "手动输入 IP";
            _tabManualBtn.AccessibleName = "切换到手动IP添加";
            _tabManualBtn.Location = new Point(22, 74);
            _tabManualBtn.Size = new Size(222, 34);
            _tabManualBtn.Variant = ModernButtonStyle.Primary;
            _tabManualBtn.NightMode = darkMode;
            _tabManualBtn.CornerRadius = 17;
            Controls.Add(_tabManualBtn);

            _tabPairBtn = new ModernButton();
            _tabPairBtn.Text = "无线调试配对（安卓 11+）";
            _tabPairBtn.AccessibleName = "切换到无线调试配对";
            _tabPairBtn.Location = new Point(256, 74);
            _tabPairBtn.Size = new Size(222, 34);
            _tabPairBtn.Variant = ModernButtonStyle.Outline;
            _tabPairBtn.NightMode = darkMode;
            _tabPairBtn.CornerRadius = 17;
            Controls.Add(_tabPairBtn);

            // Manual panel
            _manualPanel = new Panel();
            _manualPanel.Location = new Point(0, 118);
            _manualPanel.Size = new Size(500, 286);
            _manualPanel.BackColor = palette.DialogBg;
            Controls.Add(_manualPanel);

            Label addressLabel = MakeLabel("设备地址", new Point(24, 18), palette.Text, false, _manualPanel);
            _addressBox = MakeInput(new Point(124, 14), palette, "设备地址", _manualPanel);
            MakeLabel("例如 192.168.1.188 或 192.168.1.188:5555（端口默认 5555）", new Point(124, 48), palette.Muted, true, _manualPanel);

            MakeLabel("显示名称", new Point(24, 86), palette.Text, false, _manualPanel);
            _nameBox = MakeInput(new Point(124, 82), palette, "显示名称", _manualPanel);
            MakeLabel("可留空；留空时显示从设备读到的型号。", new Point(124, 116), palette.Muted, true, _manualPanel);

            MakeLabel("提示：设备需已开启 ADB TCP 或已完成无线调试授权。", new Point(24, 154), palette.Muted, true, _manualPanel);
            MakeLabel("App 遥控请先通过「添加设备」完成配对；右键左侧设备列表项即可移除并解绑。", new Point(24, 180), palette.Muted, true, _manualPanel);
            _errorLabel = MakeLabel("", new Point(24, 212), palette.Error, false, _manualPanel);
            _errorLabel.Size = new Size(452, 40);

            Button okButton = new Button();
            okButton.Text = "添加并连接";
            okButton.Location = new Point(240, 236);
            okButton.Size = new Size(112, 36);
            okButton.Tag = "primary";
            okButton.AccessibleName = "添加并连接";
            okButton.Click += OkButton_Click;
            StyleButton(okButton, palette);
            _manualPanel.Controls.Add(okButton);

            Button cancelButton = new Button();
            cancelButton.Text = "取消";
            cancelButton.Location = new Point(364, 236);
            cancelButton.Size = new Size(104, 36);
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.AccessibleName = "取消添加";
            StyleButton(cancelButton, palette);
            _manualPanel.Controls.Add(cancelButton);
            CancelButton = cancelButton;
            AcceptButton = okButton;

            // Pair panel (Android 11+ Wireless Debugging)
            _pairPanel = new Panel();
            _pairPanel.Location = new Point(0, 118);
            _pairPanel.Size = new Size(500, 286);
            _pairPanel.BackColor = palette.DialogBg;
            _pairPanel.Visible = false;
            Controls.Add(_pairPanel);

            Label pairGuide = MakeLabel("在设备的「开发者选项 → 无线调试」里点「使用配对码配对设备」，依次填入：", new Point(22, 4), palette.Text, true, _pairPanel);
            pairGuide.Size = new Size(460, 22);

            MakeLabel("配对地址", new Point(24, 34), palette.Text, false, _pairPanel);
            _pairAddrBox = MakeInput(new Point(124, 30), palette, "配对地址", _pairPanel);
            MakeLabel("弹窗里的「IP 地址和端口」（配对端口，如 192.168.1.20:37123）", new Point(124, 64), palette.Muted, true, _pairPanel);

            MakeLabel("配对码", new Point(24, 96), palette.Text, false, _pairPanel);
            _pairCodeBox = MakeInput(new Point(124, 92), palette, "配对码", _pairPanel);
            _pairCodeBox.Width = 120;
            MakeLabel("6 位数字", new Point(256, 96), palette.Muted, true, _pairPanel).Location = new Point(256, 96);

            MakeLabel("连接地址", new Point(24, 134), palette.Text, false, _pairPanel);
            _connectAddrBox = MakeInput(new Point(124, 130), palette, "无线连接地址", _pairPanel);
            MakeLabel("无线调试主页的「IP 地址和端口」（注意：端口通常与配对端口不同！）", new Point(124, 164), palette.Muted, true, _pairPanel);

            _pairStatusLabel = MakeLabel("先点「执行配对」完成配对，再点「连接并添加」。", new Point(24, 190), palette.Muted, true, _pairPanel);
            _pairStatusLabel.Size = new Size(454, 24);
            _pairStatusLabel.AccessibleName = "配对状态";

            _doPairBtn = new ModernButton();
            _doPairBtn.Text = "执行配对";
            _doPairBtn.AccessibleName = "执行无线配对";
            _doPairBtn.Variant = ModernButtonStyle.Outline;
            _doPairBtn.NightMode = darkMode;
            _doPairBtn.Location = new Point(124, 232);
            _doPairBtn.Size = new Size(108, 36);
            _doPairBtn.CornerRadius = 18;
            _doPairBtn.Click += async delegate { await RunPairStepAsync(false); };
            _pairPanel.Controls.Add(_doPairBtn);

            _pairAndAddBtn = new ModernButton();
            _pairAndAddBtn.Text = "连接并添加";
            _pairAndAddBtn.AccessibleName = "配对并添加设备";
            _pairAndAddBtn.Variant = ModernButtonStyle.Primary;
            _pairAndAddBtn.NightMode = darkMode;
            _pairAndAddBtn.Location = new Point(244, 232);
            _pairAndAddBtn.Size = new Size(122, 36);
            _pairAndAddBtn.CornerRadius = 18;
            _pairAndAddBtn.Click += async delegate { await RunPairStepAsync(true); };
            _pairPanel.Controls.Add(_pairAndAddBtn);

            Button pairCancelBtn = new Button();
            pairCancelBtn.Text = "取消";
            pairCancelBtn.Location = new Point(378, 232);
            pairCancelBtn.Size = new Size(96, 36);
            pairCancelBtn.DialogResult = DialogResult.Cancel;
            pairCancelBtn.AccessibleName = "取消无线配对添加";
            StyleButton(pairCancelBtn, palette);
            _pairPanel.Controls.Add(pairCancelBtn);

            _tabManualBtn.Click += delegate { SwitchTab(false); };
            _tabPairBtn.Click += delegate { SwitchTab(true); };
            Shown += delegate { _addressBox.Focus(); };
        }

        public void SelectPairTabForExternal() { SwitchTab(true); }

        private void SwitchTab(bool pairMode)
        {
            _manualPanel.Visible = !pairMode;
            _pairPanel.Visible = pairMode;
            _tabManualBtn.Variant = pairMode ? ModernButtonStyle.Outline : ModernButtonStyle.Primary;
            _tabPairBtn.Variant = pairMode ? ModernButtonStyle.Primary : ModernButtonStyle.Outline;
            if (pairMode) _pairAddrBox.Focus(); else _addressBox.Focus();
        }

        private async Task RunPairStepAsync(bool connectAfter)
        {
            if (_doPairBtn == null || _pairAndAddBtn == null) return;
            _doPairBtn.Enabled = false;
            _pairAndAddBtn.Enabled = false;
            ThemePalette palette = AppTheme.For(_darkMode);
            _pairStatusLabel.ForeColor = palette.Muted;
            try
            {
                string pairAddr = _pairAddrBox.Text.Trim();
                string code = _pairCodeBox.Text.Trim();
                if (!_pairSucceeded || _lastPairAddr != pairAddr || _lastPairCode != code)
                {
                    _pairStatusLabel.Text = "正在通过 adb pair 配对…";
                    ToolResult pairRes = await Task.Run(() => DeviceToolsService.WirelessPair(pairAddr, code));
                    if (!pairRes.Ok)
                    {
                        _pairSucceeded = false;
                        _pairStatusLabel.Text = pairRes.Message;
                        _pairStatusLabel.ForeColor = palette.Error;
                        return;
                    }
                    _pairSucceeded = true;
                    _lastPairAddr = pairAddr;
                    _lastPairCode = code;
                    _pairStatusLabel.Text = pairRes.Message + "。";
                    _pairStatusLabel.ForeColor = palette.Accent;
                }
                if (!connectAfter) return;

                string connAddr = _connectAddrBox.Text.Trim();
                if (connAddr.Length == 0)
                {
                    _pairStatusLabel.Text = "配对已成功！请填写无线调试主页的「IP 地址和端口」（连接端口）。";
                    _pairStatusLabel.ForeColor = Color.FromArgb(217, 119, 6);
                    _connectAddrBox.Focus();
                    return;
                }
                _pairStatusLabel.Text = "正在 adb connect " + connAddr + " …";
                _pairStatusLabel.ForeColor = palette.Muted;
                ToolResult connRes = await Task.Run(() => DeviceToolsService.ConnectTcp(connAddr));
                if (!connRes.Ok)
                {
                    _pairStatusLabel.Text = connRes.Message;
                    _pairStatusLabel.ForeColor = palette.Error;
                    return;
                }
                string normalized = connAddr.Contains(":") ? connAddr : connAddr + ":5555";
                int lastColon = normalized.LastIndexOf(':');
                HostAddress = normalized.Substring(0, lastColon).Trim();
                DevicePort = int.Parse(normalized.Substring(lastColon + 1).Trim());
                DeviceName = "";
                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                if (!IsDisposed)
                {
                    _doPairBtn.Enabled = true;
                    _pairAndAddBtn.Enabled = true;
                }
            }
        }

        private string _lastPairAddr = "";
        private string _lastPairCode = "";

        private static Label MakeLabel(string text, Point loc, Color color, bool small, Control parent)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = !small;
            if (small) l.Font = new Font("Microsoft YaHei UI", 8.5F);
            l.ForeColor = color;
            l.Location = loc;
            parent.Controls.Add(l);
            return l;
        }

        private static TextBox MakeInput(Point loc, ThemePalette palette, string accessible, Control parent)
        {
            TextBox tb = new TextBox();
            tb.Location = loc;
            tb.Width = 336;
            tb.AccessibleName = accessible;
            tb.BackColor = palette.Dark ? palette.InputBg : Color.White;
            tb.ForeColor = palette.Text;
            tb.BorderStyle = BorderStyle.FixedSingle;
            parent.Controls.Add(tb);
            return tb;
        }

        private static void StyleButton(Button button, ThemePalette palette)
        {
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.Cursor = Cursors.Hand;
            bool primary = (button.Tag as string) == "primary" || button.AccessibleName == "添加并连接";
            if (primary)
            {
                button.BackColor = palette.Accent;
                button.ForeColor = Color.White;
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.MouseOverBackColor = Color.FromArgb(36, 94, 240);
                button.FlatAppearance.MouseDownBackColor = Color.FromArgb(28, 80, 214);
            }
            else
            {
                button.BackColor = palette.Dark ? palette.ButtonBg : Color.White;
                button.ForeColor = palette.Text;
                button.FlatAppearance.BorderSize = 1;
                button.FlatAppearance.BorderColor = palette.Dark ? palette.ButtonBorder : Color.FromArgb(218, 225, 236);
                button.FlatAppearance.MouseOverBackColor = palette.Dark ? palette.ButtonHover : Color.FromArgb(238, 244, 255);
                button.FlatAppearance.MouseDownBackColor = palette.ButtonPressed;
            }
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { WindowNative.ApplyWindowTitleBarTheme(Handle, _darkMode); }
            catch { }
        }
        private void OkButton_Click(object sender, EventArgs e)
        {
            string text = _addressBox.Text.Trim();
            if (text.Length == 0)
            {
                _errorLabel.Text = "请填写设备地址。";
                return;
            }
            string host = text;
            int port = 5555;
            int colon = text.LastIndexOf(':');
            if (colon >= 0)
            {
                host = text.Substring(0, colon).Trim();
                string portText = text.Substring(colon + 1).Trim();
                if (!int.TryParse(portText, out port) || port < 1 || port > 65535)
                {
                    _errorLabel.Text = "端口不正确，应为 1–65535。";
                    return;
                }
            }
            if (host.Length == 0 || !Regex.IsMatch(host, @"^[A-Za-z0-9](?:[A-Za-z0-9.-]*[A-Za-z0-9])?$"))
            {
                _errorLabel.Text = "地址格式不正确；请填写 IPv4 地址或主机名（可选 :端口）。";
                return;
            }
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip) && ip.AddressFamily != AddressFamily.InterNetwork)
            {
                _errorLabel.Text = "当前仅支持 IPv4 地址。";
                return;
            }
            HostAddress = host;
            DevicePort = port;
            DeviceName = _nameBox.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
    public class LogViewerForm : Form
    {
        private const int MaxDisplayChars = 500000;
        private readonly bool _darkMode;
        private readonly string _logPath;
        private readonly TextBox _textBox;
        private readonly Label _infoLabel;
        public Action ExportDiagnosticsHandler { get; set; }

        public LogViewerForm(bool darkMode, string logPath)
        {
            _darkMode = darkMode;
            _logPath = logPath ?? "";
            ThemePalette palette = AppTheme.For(darkMode);
            Text = "LinkMirror 运行日志";
            Font = new Font("Microsoft YaHei UI", 9.5F);
            BackColor = palette.DialogBg;
            ForeColor = palette.Text;
            ClientSize = new Size(1100, 740);
                        MinimumSize = new Size(920, 520);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
                        Panel headerBar = new Panel();
                        headerBar.Dock = DockStyle.Top;
                        headerBar.Height = 74;
                        headerBar.BackColor = palette.DialogBg;
                        Controls.Add(headerBar);

                        Label pathLabel = new Label();
                        pathLabel.Text = _logPath;
                        pathLabel.AutoEllipsis = true;
                        pathLabel.Location = new Point(18, 12);
                        pathLabel.Size = new Size(540, 20);
                        pathLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                        pathLabel.ForeColor = palette.Muted;
                        pathLabel.AccessibleName = "日志文件路径";
                        headerBar.Controls.Add(pathLabel);

                        _infoLabel = new Label();
                        _infoLabel.Text = "正在读取日志…";
                        _infoLabel.AutoEllipsis = true;
                        _infoLabel.Location = new Point(18, 38);
                        _infoLabel.Size = new Size(540, 22);
                        _infoLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                        _infoLabel.ForeColor = palette.Muted;
                        _infoLabel.AccessibleName = "日志读取状态";
                        headerBar.Controls.Add(_infoLabel);

                        ModernButton exportButton = new ModernButton();
                        exportButton.Text = "导出诊断报告";
                        exportButton.Variant = ModernButtonStyle.Primary;
                        exportButton.NightMode = darkMode;
                        exportButton.CornerRadius = 17;
                        exportButton.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                        exportButton.Location = new Point(620, 20);
                        exportButton.Size = new Size(132, 34);
                        exportButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                        exportButton.AccessibleName = "导出诊断报告";
                        exportButton.Click += delegate
                        {
                            if (ExportDiagnosticsHandler != null)
                            {
                                try { ExportDiagnosticsHandler(); } catch { }
                            }
                        };
                        headerBar.Controls.Add(exportButton);

                        ModernButton refreshButton = new ModernButton();
                        refreshButton.Text = "刷新";
                        refreshButton.Variant = ModernButtonStyle.Outline;
                        refreshButton.NightMode = darkMode;
                        refreshButton.CornerRadius = 17;
                        refreshButton.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
                        refreshButton.Location = new Point(764, 20);
                        refreshButton.Size = new Size(84, 34);
                        refreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                        refreshButton.AccessibleName = "刷新日志";
                        refreshButton.Click += delegate { RefreshLog(); };
                        headerBar.Controls.Add(refreshButton);

                        ModernButton copyButton = new ModernButton();
                        copyButton.Text = "复制显示内容";
                        copyButton.Variant = ModernButtonStyle.Outline;
                        copyButton.NightMode = darkMode;
                        copyButton.CornerRadius = 17;
                        copyButton.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
                        copyButton.Location = new Point(858, 20);
                        copyButton.Size = new Size(128, 34);
                        copyButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                        copyButton.AccessibleName = "复制显示的日志内容";
                        copyButton.Click += delegate { CopyDisplayedLog(); };
                        headerBar.Controls.Add(copyButton);

                        ModernButton closeButton = new ModernButton();
                        closeButton.Text = "关闭";
                        closeButton.Variant = ModernButtonStyle.Outline;
                        closeButton.NightMode = darkMode;
                        closeButton.CornerRadius = 17;
                        closeButton.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
                        closeButton.Location = new Point(996, 20);
                        closeButton.Size = new Size(84, 34);
                        closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                        closeButton.AccessibleName = "关闭日志窗口";
                        closeButton.Click += delegate { Close(); };
                        headerBar.Controls.Add(closeButton);

                        _textBox = new TextBox();
                        _textBox.Multiline = true;
                        _textBox.ReadOnly = true;
                        _textBox.WordWrap = false;
                        _textBox.ScrollBars = ScrollBars.Both;
                        _textBox.Font = new Font("Consolas", 9.5F);
                        _textBox.Location = new Point(16, 82);
                        _textBox.Size = new Size(1068, 642);
            _textBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _textBox.BackColor = darkMode ? palette.InputBg : Color.White;
            _textBox.ForeColor = palette.Text;
            _textBox.BorderStyle = BorderStyle.FixedSingle;
            _textBox.HideSelection = false;
            _textBox.AccessibleName = "日志内容";
            Controls.Add(_textBox);
            Shown += delegate { RefreshLog(); };
        }
        public void RefreshLog()
        {
            try
            {
                if (!File.Exists(_logPath))
                {
                    _textBox.Text = "日志文件尚未生成。";
                    _infoLabel.Text = "文件不存在：" + _logPath;
                    return;
                }
                string text;
                using (FileStream stream = new FileStream(_logPath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    text = reader.ReadToEnd();
                }
                bool truncated = text.Length > MaxDisplayChars;
                string shown = truncated ? text.Substring(text.Length - MaxDisplayChars) : text;
                shown = shown.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
                if (truncated)
                {
                    shown = "…（日志较长，仅显示最后 " + MaxDisplayChars.ToString("N0") + " 个字符；完整内容在 " + _logPath + "）\r\n\r\n" + shown;
                }
                _textBox.Text = shown;
                _textBox.SelectionStart = _textBox.TextLength;
                _textBox.ScrollToCaret();
                _infoLabel.Text = "更新于 " + DateTime.Now.ToString("HH:mm:ss")
                    + " · 文件 " + new FileInfo(_logPath).Length.ToString("N0") + " 字节"
                    + " · 已加载 " + shown.Length.ToString("N0") + " 字符"
                    + (truncated ? "（仅末尾）" : "");
            }
            catch (Exception ex)
            {
                _infoLabel.Text = "读取日志失败：" + ex.Message;
            }
        }
        private void CopyDisplayedLog()
        {
            try
            {
                if (_textBox.TextLength == 0) return;
                Clipboard.SetText(_textBox.Text);
                _infoLabel.Text = "已复制当前显示的日志内容（" + DateTime.Now.ToString("HH:mm:ss") + "）。";
            }
            catch (Exception ex)
            {
                _infoLabel.Text = "复制失败：" + ex.Message;
            }
        }
        
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { WindowNative.ApplyWindowTitleBarTheme(Handle, _darkMode); }
            catch { }
        }
    }
}
