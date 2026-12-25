using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScrcpyManager
{
    /// <summary>
    /// Unified "Add Device" dialog: Section (1) connects phone ADB over LAN (auto-scan mDNS + helper-app
    /// UDP + existing TCP scan, three editable fields and one-click pair+connect), Section (2)
    /// automatically issues the one-time LinkMirror pairing code once step (1) is ready (or USB/ADB is
    /// already recognized). Pair-first rule preserved: Wi-Fi devices only enter the main list after
    /// pairing succeeds. C# 5 syntax only.
    /// </summary>
    public sealed class AddPairDeviceDialog : Form
    {
        private readonly ConnectorSecurity _security;
        private readonly Func<bool> _nightGetter;
        private readonly Func<bool, Task<List<PairCandidateDevice>>> _scanHandler;
        private readonly Action<string, int, string> _onPairedAdd;
        private readonly string _initialHost;
        private readonly int _initialPort;

        private ModernButton _rescanBtn;
        private ModernButton _connectAddBtn;
        private ModernButton _reEditBtn;
        private ModernButton _regenBtn;
        private ModernButton _copyCodeBtn;
        private ModernButton _genCodeBtn;
        private Panel _pairGenPanel;
        private bool _codeIssuedByUser;
        private Panel _pairInputPanel;
        private TextBox _pairCodeInputBox;
        private ModernButton _doPairBtn;
        private Label _pairInputTip;
        private Label _pairMiniNote;
        private bool _pairBusy;
        private Label _sec1Pill;
        private Label _sec2Pill;
        private Label _scanSummaryLabel;
        private Label _adbStatusLabel;
                private Label _sec1DoneLabel;
                private Label _sec1HintDot;
        private Label _pairLockedLabel;
        private Label _mdnsHintLabel;
        private ModernCardPanel _listCard;
        private Label _divLabel;
        private ModernCardPanel _pairCard;
        private Label _bottomHint;
        private ModernButton _closeBtn;
        private Label _pairDoneLabel;
        private Label _statusLabel;
        private Label _codeLabel;
        private Label _expiryLabel;

        private ListBox _list;
        private RoundedListHost _listFrame;
        private Panel _sec1EditPanel;
        private Panel _sec1DonePanel;
        private Panel _pairActivePanel;

        private TextBox _pairAddrBox;
        private TextBox _sysPairCodeBox;
        private TextBox _connectAddrBox;
        private RoundedInputBox _pairAddrHost;
        private RoundedInputBox _sysPairCodeHost;
                private RoundedInputBox _connectAddrHost;
                private Label _connAddrLabel;
                private Label _connAddrHintLabel;
                private Label _connManualToggleLabel;
                private Label _pairAutoHintLabel;
                private ModernButton _collapseAdvBtn;
                private bool _manualConnAddrExpanded;

        private Timer _tickTimer;
        private Timer _closeTimer;
        private readonly Action _onTrustedChanged;
        private LanDiscoveryMonitor _monitor;

        private readonly List<PairCandidateDevice> _items = new List<PairCandidateDevice>();
        private HashSet<string> _kidsBefore = new HashSet<string>(StringComparer.Ordinal);
        private PairCandidateDevice _selected;
        private bool _loadingSelection;
        private bool _scanning;
        private bool _connectBusy;
        private bool _step1Ready;
        private bool _forceEditAdb;
        private bool _directReadyMode;
        private string _directModel = "";
        private bool _completed;
        private string _issuedCode = "";
        private string _codeForHost = "";
        private int _codeForPort;
        private string _pairedSkipAddr = "";
        private string _pairedSkipCode = "";
        private string _lastAutoPairAddr = "";
        private string _lastAutoConnAddr = "";
        private string _lastMdnsSig = "";
        private bool? _lastDark;
        private int _hoverIndex = -1;

        public AddPairDeviceDialog(ConnectorSecurity security, Func<bool> nightGetter,
            Func<bool, Task<List<PairCandidateDevice>>> scanHandler, Action<string, int, string> onPairedAdd,
            string initialHost, int initialPort)
        {
            _security = security;
            _nightGetter = nightGetter;
            _scanHandler = scanHandler;
            _onPairedAdd = onPairedAdd;
            _initialHost = initialHost ?? "";
            _initialPort = initialPort > 0 ? initialPort : 5555;

            Text = "添加设备 - LinkMirror";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(600, 826);
            Font = new Font("Microsoft YaHei UI", 9.5F);
            KeyPreview = true;

            Label tag = MakeLabel("ADD DEVICE · 统一连接与安全配对", 8.5F, FontStyle.Bold, 22, 12, 420, 20, null);
            tag.ForeColor = Color.FromArgb(47, 107, 255);
            tag.Tag = "accent";
            MakeLabel("添加设备", 16F, FontStyle.Bold, 20, 30, 400, 32, null);
            MakeLabel("插线直连投屏；无线先配对。", 8.5F, FontStyle.Regular, 22, 62, 556, 24, null).Tag = "muted";

            // Section 1 card
            ModernCardPanel listCard = MakeCard(18, 92, 564, 438);
            _listCard = listCard;
            Controls.Add(listCard);
            MakeLabel("① 选择要添加的手机", 10.5F, FontStyle.Bold, 16, 10, 260, 26, listCard);
            _sec1Pill = MakeLabel("待连接", 9F, FontStyle.Bold, 430, 12, 118, 22, listCard);
            _sec1Pill.TextAlign = ContentAlignment.MiddleRight;
            _sec1Pill.Tag = "accent";

            _scanSummaryLabel = MakeLabel("打开窗口自动扫描局域网设备…", 8.5F, FontStyle.Regular, 16, 40, 418, 26, listCard);
            _scanSummaryLabel.Tag = "muted";
            _rescanBtn = MakeButton("重新扫描", ModernButtonStyle.Outline, listCard, new Point(438, 38), new Size(110, 30), null);
            _rescanBtn.AccessibleName = "重新扫描局域网设备";
            _rescanBtn.Click += delegate { Task t = StartScanAsync(false); GC.KeepAlive(t); };

            _listFrame = new RoundedListHost();
            _listFrame.Location = new Point(16, 74);
            _listFrame.Size = new Size(532, 102);
            listCard.Controls.Add(_listFrame);

            _list = new ListBox();
            _list.Dock = DockStyle.Fill;
            _list.ItemHeight = 32;
            _list.IntegralHeight = false;
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.Font = new Font("Microsoft YaHei UI", 8.5F);
            _list.AccessibleName = "添加窗口候选设备列表";
            _list.DrawItem += DrawCandidateItem;
            _list.SelectedIndexChanged += delegate
            {
                if (_loadingSelection) return;
                PairCandidateDevice item = _list.SelectedItem as PairCandidateDevice;
                if (item != null) SelectCandidate(item);
            };
            _list.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                int idx = _list.IndexFromPoint(e.Location);
                _list.Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
                if (idx != _hoverIndex) { _hoverIndex = idx; _list.Invalidate(); }
            };
            _list.MouseLeave += delegate { _list.Cursor = Cursors.Default; _hoverIndex = -1; _list.Invalidate(); };
            _listFrame.Controls.Add(_list);

            // Editable step-1 panel
            _sec1EditPanel = MakePlainPanel(new Point(16, 184), new Size(532, 244), listCard);
            MakeLabel("配对地址", 9F, FontStyle.Regular, 0, 4, 64, 28, _sec1EditPanel);
            _pairAddrBox = MakeInputText("配对地址输入", 32);
            _pairAddrHost = new RoundedInputBox(_pairAddrBox, 10f) { Location = new Point(68, 0), Size = new Size(248, 32) };
            _sec1EditPanel.Controls.Add(_pairAddrHost);
            MakeLabel("填系统弹窗的 IP:端口", 8F, FontStyle.Regular, 324, 4, 208, 28, _sec1EditPanel).Tag = "muted";

            MakeLabel("配对码", 9F, FontStyle.Regular, 0, 44, 64, 28, _sec1EditPanel);
            _sysPairCodeBox = MakeInputText("安卓系统配对码输入", 32);
            _sysPairCodeBox.MaxLength = 6;
            _sysPairCodeHost = new RoundedInputBox(_sysPairCodeBox, 10f) { Location = new Point(68, 40), Size = new Size(150, 32) };
            _sec1EditPanel.Controls.Add(_sysPairCodeHost);
            MakeLabel("系统配对码（非 App 码）", 8F, FontStyle.Regular, 228, 44, 300, 28, _sec1EditPanel).Tag = "muted";

            _connAddrLabel = MakeLabel("连接地址", 9F, FontStyle.Regular, 0, 84, 64, 28, _sec1EditPanel);
            _connectAddrBox = MakeInputText("连接地址输入", 32);
            _connectAddrHost = new RoundedInputBox(_connectAddrBox, 10f) { Location = new Point(68, 80), Size = new Size(248, 32) };
            _sec1EditPanel.Controls.Add(_connectAddrHost);
            _connAddrHintLabel = MakeLabel("填无线调试首页 IP:端口", 8F, FontStyle.Regular, 324, 84, 208, 28, _sec1EditPanel);
            _connAddrHintLabel.Tag = "muted";

            _connManualToggleLabel = MakeLabel("手动填写连接端口（通常不用填，点此展开）", 8F, FontStyle.Regular, 0, 82, 360, 26, _sec1EditPanel);
            _connManualToggleLabel.Tag = "accent";
            _connManualToggleLabel.Cursor = Cursors.Hand;
            _connManualToggleLabel.Click += delegate
            {
            _manualConnAddrExpanded = !_manualConnAddrExpanded;
            RefreshSection1View();
            };

            _adbStatusLabel = MakeLabel("配对地址与配对码照填「配对弹窗」，连接地址填「无线调试」首页端口。", 8.5F, FontStyle.Regular, 0, 82, 532, 52, _sec1EditPanel);
            _adbStatusLabel.AutoEllipsis = false;
            _adbStatusLabel.Tag = "muted";
            _connectAddBtn = MakeButton("连接并添加", ModernButtonStyle.Primary, _sec1EditPanel, new Point(0, 138), new Size(196, 38), null);
            _connectAddBtn.AccessibleName = "连接并添加按钮";
            _connectAddBtn.Click += delegate { Task t = RunConnectAndAddAsync(); GC.KeepAlive(t); };
            _pairAutoHintLabel = MakeLabel("自动连接", 8F, FontStyle.Regular, 208, 144, 192, 30, _sec1EditPanel);
            _pairAutoHintLabel.Tag = "muted";
            _collapseAdvBtn = MakeButton("返回简单配对", ModernButtonStyle.Outline, _sec1EditPanel, new Point(404, 140), new Size(124, 32), null);
            _collapseAdvBtn.AccessibleName = "收起高级ADB配对按钮";
            _collapseAdvBtn.Click += delegate { _forceEditAdb = false; RefreshSection1View(); RefreshSection2View(); };

            // Done bar for step 1
            _sec1DonePanel = new RoundedListHost();
            _sec1DonePanel.Location = new Point(16, 184);
            _sec1DonePanel.Size = new Size(532, 46);
            _sec1DonePanel.Visible = false;
            listCard.Controls.Add(_sec1DonePanel);
            _sec1HintDot = MakeLabel("●", 8F, FontStyle.Regular, 10, 12, 16, 20, _sec1DonePanel);
            _sec1HintDot.TextAlign = ContentAlignment.MiddleCenter;
            _sec1HintDot.ForeColor = Color.FromArgb(47, 107, 255);
            _sec1DoneLabel = MakeLabel("点选上方手机后，在下方输入配对码即可", 8.5F, FontStyle.Regular, 28, 1, 356, 44, _sec1DonePanel);
            _sec1DoneLabel.TextAlign = ContentAlignment.MiddleLeft;
            _sec1DoneLabel.Padding = new Padding(0);
            _reEditBtn = MakeButton("手动配对（非 Root）", ModernButtonStyle.Outline, _sec1DonePanel, new Point(390, 5), new Size(134, 36), null);
            _reEditBtn.AccessibleName = "高级ADB配对按钮";
            _reEditBtn.Click += delegate
            {
            if (_pairBusy) return;
            _forceEditAdb = true;
            RefreshSection1View();
            RefreshSection2View();
            };

            _mdnsHintLabel = MakeLabel("若配对地址自动填入后又打开新的配对弹窗，软件会自动同步最新配对端口。", 8F, FontStyle.Regular, 16, 256, 532, 44, listCard);
            _mdnsHintLabel.Tag = "muted";

            // Section divider label
            Label divLbl = MakeLabel("— 选中手机后，在下方输入手机屏幕上显示的配对码 —", 8.5F, FontStyle.Regular, 18, 536, 564, 22, null);
            _divLabel = divLbl;
            divLbl.TextAlign = ContentAlignment.MiddleCenter;
            divLbl.Tag = "muted";

            // Section 2 card
            ModernCardPanel pairCard = MakeCard(18, 560, 564, 204);
            _pairCard = pairCard;
            Controls.Add(pairCard);
            MakeLabel("② 输入配对码", 10.5F, FontStyle.Bold, 16, 9, 330, 26, pairCard);
            _sec2Pill = MakeLabel("待①完成", 9F, FontStyle.Bold, 420, 11, 128, 22, pairCard);
            _sec2Pill.TextAlign = ContentAlignment.MiddleRight;
            _sec2Pill.Tag = "muted";

            _pairGenPanel = MakePlainPanel(new Point(16, 38), new Size(532, 108), pairCard);
            _pairGenPanel.Visible = true;
            _pairLockedLabel = MakeLabel("先点选上方手机，再在下方输入 6 位配对码。", 10F, FontStyle.Regular, 10, 20, 512, 68, _pairGenPanel);
            _pairLockedLabel.TextAlign = ContentAlignment.MiddleCenter;
            _pairLockedLabel.Tag = "muted";

            _pairInputPanel = MakePlainPanel(new Point(16, 38), new Size(532, 108), pairCard);
            _pairInputPanel.Visible = false;
            _pairInputTip = MakeLabel("输入手机上显示的 6 位配对码：", 9F, FontStyle.Regular, 6, 4, 520, 24, _pairInputPanel);
            _pairInputTip.Tag = "muted";
            _pairCodeInputBox = new TextBox();
            _pairCodeInputBox.Font = new Font("Consolas", 18F, FontStyle.Bold);
            _pairCodeInputBox.MaxLength = 6;
            _pairCodeInputBox.TextAlign = HorizontalAlignment.Center;
            _pairCodeInputBox.AccessibleName = "手机配对码输入框";
            _pairCodeInputBox.KeyPress += delegate(object s, KeyPressEventArgs ev)
            {
            if (!char.IsDigit(ev.KeyChar) && ev.KeyChar != '\b') ev.Handled = true;
            };
            _pairCodeInputBox.KeyDown += delegate(object s, KeyEventArgs ev)
            {
            if (ev.KeyCode == Keys.Enter) { ev.SuppressKeyPress = true; StartPairWithPhoneCode(); }
            };
            RoundedInputBox pairCodeHost = new RoundedInputBox(_pairCodeInputBox, 10f) { Location = new Point(40, 40), Size = new Size(204, 42) };
            _pairInputPanel.Controls.Add(pairCodeHost);
            _doPairBtn = MakeButton("确认配对", ModernButtonStyle.Primary, _pairInputPanel, new Point(262, 40), new Size(140, 40), null);
            _doPairBtn.AccessibleName = "确认配对按钮";
            _doPairBtn.Click += delegate { StartPairWithPhoneCode(); };
            _pairMiniNote = MakeLabel("5 分钟内有效\n过期可换新码", 8F, FontStyle.Regular, 412, 38, 116, 44, _pairInputPanel);
            _pairMiniNote.Tag = "muted";

            _pairActivePanel = MakePlainPanel(new Point(16, 38), new Size(532, 104), pairCard);
            _pairActivePanel.Visible = false;
            _codeLabel = MakeLabel("------", 28F, FontStyle.Bold, 0, 0, 270, 50, _pairActivePanel);
            _codeLabel.Font = new Font("Consolas", 28F, FontStyle.Bold);
            _codeLabel.AccessibleDescription = "6位配对码";
            _codeLabel.AccessibleName = "配对码大数字";
            _codeLabel.Tag = "accent";
            _expiryLabel = MakeLabel("尚未生成配对码", 8.5F, FontStyle.Regular, 280, 4, 250, 42, _pairActivePanel);
            _expiryLabel.Tag = "muted";

            _regenBtn = MakeButton("重新生成", ModernButtonStyle.Outline, _pairActivePanel, new Point(0, 56), new Size(130, 32), null);
            _regenBtn.AccessibleName = "重新生成配对码按钮";
            _regenBtn.Click += delegate { if (_step1Ready && !_completed) IssueNewCode(); };
            _copyCodeBtn = MakeButton("复制配对码", ModernButtonStyle.Outline, _pairActivePanel, new Point(140, 56), new Size(130, 32), null);
            _copyCodeBtn.AccessibleName = "复制配对码按钮";
            _copyCodeBtn.Click += delegate
            {
                if (_codeLabel.Text != null && _codeLabel.Text.Length == 6)
                {
                    try { Clipboard.SetText(_codeLabel.Text); SetStatus("已复制 6 位配对码到电脑剪贴板：" + _codeLabel.Text, false, "green"); } catch { }
                }
            };
            MakeLabel("5 分钟有效 · 用一次即失效", 8F, FontStyle.Regular, 280, 58, 250, 28, _pairActivePanel).Tag = "muted";

            _pairDoneLabel = MakeLabel("✓ 安全配对成功！已加入左侧列表，窗口即将自动关闭", 11F, FontStyle.Bold, 16, 44, 532, 96, pairCard);
            _pairDoneLabel.TextAlign = ContentAlignment.MiddleCenter;
            _pairDoneLabel.BackColor = Color.FromArgb(231, 247, 238);
            _pairDoneLabel.ForeColor = Color.FromArgb(20, 148, 91);
            _pairDoneLabel.Visible = false;

            _statusLabel = MakeLabel("配对一次即可，成功后自动加入列表。", 8.5F, FontStyle.Regular, 16, 154, 532, 40, pairCard);
            _statusLabel.AutoEllipsis = false;
            _statusLabel.AutoEllipsis = false;
            _statusLabel.Tag = "muted";

            Label bottomHint = MakeLabel("配对成功自动加入列表。", 8F, FontStyle.Regular, 22, 774, 420, 38, null);
            _bottomHint = bottomHint;
            bottomHint.Tag = "muted";
            bottomHint.AutoEllipsis = false;
            ModernButton closeBtn = MakeButton("关闭", ModernButtonStyle.Primary, this, new Point(444, 772), new Size(136, 36), null);
            _closeBtn = closeBtn;
            closeBtn.AccessibleName = "关闭添加设备窗口";
            closeBtn.Click += delegate { Close(); };

            _onTrustedChanged = delegate
            {
                try
                {
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(new Action(delegate { try { CheckPairSuccess(); } catch { } }));
                }
                catch { }
            };
            _security.TrustedChanged += _onTrustedChanged;

            _tickTimer = new Timer();
            _tickTimer.Interval = 500;
            _tickTimer.Tick += delegate { TickRefresh(); };

            _closeTimer = new Timer();
            _closeTimer.Interval = 1200;
            _closeTimer.Tick += delegate
            {
                _closeTimer.Stop();
                try { Close(); } catch { }
            };

            Shown += delegate
            {
                try
                {
                    if (Environment.GetEnvironmentVariable("SCRCPYPAD_LOOPBACK_ONLY") != "1")
                    {
                        _monitor = new LanDiscoveryMonitor();
                        _monitor.SendMdnsProbe();
                    }
                }
                catch (Exception ex) { AppLog.Write("Discovery monitor start failed: " + ex.Message); }

                SnapshotTrustedKids();
                ApplyPalette();
                _lastDark = _nightGetter();
                RefreshSection1View();
                RefreshSection2View();
                _tickTimer.Start();
                if (_directReadyMode) { Task t = StartDirectReadyAsync(); GC.KeepAlive(t); }
                else { Task t = StartScanAsync(true); GC.KeepAlive(t); }
            };
            VisibleChanged += delegate
            {
                if (_tickTimer == null) return;
                if (Visible) _tickTimer.Start(); else _tickTimer.Stop();
            };
            FormClosed += delegate
            {
                if (!_completed && _issuedCode.Length > 0) _security.CancelPairingCode(_issuedCode);
                _security.TrustedChanged -= _onTrustedChanged;
                _tickTimer.Stop();
                _tickTimer.Dispose();
                _closeTimer.Stop();
                _closeTimer.Dispose();
                try { if (_monitor != null) _monitor.Dispose(); } catch { }
            };
        }

        /// <summary>Pre-configure dialog to immediately issue a pairing code for an already-connected
        /// ADB / USB device (e.g. invoked from context menu "生成 App 遥控配对码").</summary>
        public void OpenForExistingDeviceCode(string host, int port, string model)
        {
            _directReadyMode = true;
            _directModel = model ?? "";
            PairCandidateDevice it = new PairCandidateDevice();
            it.Host = host ?? "";
            it.Port = port;
            it.ConnectPort = port > 0 ? port : 0;
            it.Model = model ?? "";
            it.State = "device";
            _selected = it;
        }

        private TextBox MakeInputText(string accessible, int height)
        {
            TextBox t = new TextBox();
            t.Font = new Font("Consolas", 10F);
            t.AccessibleName = accessible;
            t.Height = height;
            return t;
        }

        private Panel MakePlainPanel(Point loc, Size size, Control parent)
        {
            Panel p = new Panel();
            p.Location = loc;
            p.Size = size;
            p.Tag = "card-panel";
            p.BackColor = parent.BackColor;
            parent.Controls.Add(p);
            return p;
        }

        private async Task StartDirectReadyAsync()
        {
            // Keep candidate list consistent; unlock section 2 for manual code generation.
            if (_items.Count == 0 && _selected != null) AddItemToListTop(_selected);
            _forceEditAdb = false;
            MarkStep1Ready(false);
            await Task.Delay(10);
        }

        private void AddItemToListTop(PairCandidateDevice it)
        {
            if (it == null) return;
            _items.Insert(0, it);
            _loadingSelection = true;
            try { _list.Items.Insert(0, it); }
            finally { _loadingSelection = false; }
        }

        private async Task StartScanAsync(bool initial)
        {
            if (_scanning || IsDisposed || _completed) return;
            _scanning = true;
            _rescanBtn.Enabled = false;
            _scanSummaryLabel.Text = "正在自动扫描局域网（无线调试广播 + 设备发现询问 + ADB 端口探测）…";
            _scanSummaryLabel.Tag = "muted";
            _scanSummaryLabel.ForeColor = AppTheme.For(_nightGetter()).Muted;

            Task<List<PairCandidateDevice>> tcpTask = null;
            Task<Dictionary<string, KeyValuePair<string, int>>> udpTask = null;
            try
            {
                if (_scanHandler != null) tcpTask = _scanHandler(true);
                else tcpTask = Task.FromResult(new List<PairCandidateDevice>());
                udpTask = Task.Run(() => LanDiscoveryMonitor.QueryHelperApps(1500));
                if (_monitor != null) _monitor.SendMdnsProbe();
                try { await Task.Delay(500); if (_monitor != null) _monitor.SendMdnsProbe(); } catch { }

                List<PairCandidateDevice> baseList = await tcpTask;
                Dictionary<string, KeyValuePair<string, int>> udpMap = null;
                try { udpMap = await udpTask; } catch { }
                List<MdnsAdbEndpoint> mdnsSnap = _monitor != null ? _monitor.GetMdnsSnapshot() : new List<MdnsAdbEndpoint>();
                HashSet<string> listedKeys = GetKnownTrustedHosts();

                List<PairCandidateDevice> merged = CandidateMerger.Merge(baseList, mdnsSnap, udpMap, listedKeys);
                ApplyCandidateList(merged, true);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) _scanSummaryLabel.Text = "扫描出现异常：" + ex.Message + "（可直接在下方手填三框）";
            }
            finally
            {
                _scanning = false;
                if (!IsDisposed) _rescanBtn.Enabled = true;
            }
        }

        private HashSet<string> GetKnownTrustedHosts()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (TrustedDeviceInfo info in _security.GetTrustedSnapshot())
                {
                    if (info != null && !string.IsNullOrEmpty(info.Host))
                    {
                        set.Add(info.Host.Trim());
                    }
                }
            }
            catch { }
            return set;
        }

        private void ApplyCandidateList(List<PairCandidateDevice> merged, bool autoSelectBest)
        {
            if (IsDisposed) return;
            string prevHost = _selected != null ? _selected.Host : _initialHost;
            int prevPort = _selected != null ? _selected.Port : 0;

            _items.Clear();
            if (merged != null) _items.AddRange(merged);
            _loadingSelection = true;
            try
            {
                _list.Items.Clear();
                foreach (PairCandidateDevice item in _items) _list.Items.Add(item);
            }
            finally { _loadingSelection = false; }

            // Summary text for the three scan tiers.
            int fullCount = 0, ipOnlyCount = 0;
            foreach (PairCandidateDevice it in _items)
            {
                if (it.CanConnectDirectly || (it.PairPort > 0 && it.ConnectPort > 0)) fullCount++;
                else if (it.OnlyHostKnown || it.Port <= 0) ipOnlyCount++;
            }
            if (_items.Count == 0)
            {
                _scanSummaryLabel.Text = "未扫到广播设备（可手动填下方三框，或确认手机已开无线调试）。";
                _scanSummaryLabel.Tag = "amber";
                _scanSummaryLabel.ForeColor = Color.FromArgb(181, 71, 8);
            }
            else if (fullCount > 0)
            {
                _scanSummaryLabel.Text = "✓ 找到以下设备，点选一台继续：";
                _scanSummaryLabel.Tag = "green";
                _scanSummaryLabel.ForeColor = Color.FromArgb(20, 148, 91);
            }
            else
            {
                _scanSummaryLabel.Text = "找到 " + _items.Count + " 台设备，点选一台继续：";
                _scanSummaryLabel.Tag = "amber";
                _scanSummaryLabel.ForeColor = Color.FromArgb(181, 71, 8);
            }

            PairCandidateDevice target = null;
            foreach (PairCandidateDevice it in _items)
            {
                if (prevHost.Length > 0 && ConnectorSecurity.SameHost(it.Host, prevHost) && (prevPort <= 0 || it.Port == prevPort || it.Port == prevPort)) { target = it; break; }
            }
            if (target == null && autoSelectBest && _items.Count > 0) target = _items[0];
            if (target != null) SelectCandidate(target);
        }

        private void SelectCandidate(PairCandidateDevice item)
        {
            if (item == null || IsDisposed) return;
            CancelPendingIssuedCode();
            _selected = item;
            // 选中「端口待补」（Port <= 0）的设备时自动展开手动配对面板，无需用户再点右侧按钮
            _forceEditAdb = (item.Port <= 0);
            _step1Ready = false;
            if (!ReferenceEquals(_list.SelectedItem, item))
            {
                _loadingSelection = true;
                try { _list.SelectedItem = item; }
                finally { _loadingSelection = false; }
            }

            if (item.CanConnectDirectly)
            {
                _pairAddrBox.Text = item.Host + ":" + (item.Port > 0 ? item.Port : 5555);
                _connectAddrBox.Text = item.Host + ":" + (item.Port > 0 ? item.Port : 5555);
                _lastAutoPairAddr = _pairAddrBox.Text;
                _lastAutoConnAddr = _connectAddrBox.Text;
                MarkStep1Ready(false);
            }
            else
            {
                int pairP = item.PairPort;
                int connP = item.ConnectPort;
                _pairAddrBox.Text = pairP > 0 ? (item.Host + ":" + pairP) : (item.Host + ":");
                _connectAddrBox.Text = connP > 0 ? (item.Host + ":" + connP) : (item.Host + ":");
                _lastAutoPairAddr = _pairAddrBox.Text;
                _lastAutoConnAddr = _connectAddrBox.Text;
                _pairedSkipAddr = "";
                _pairedSkipCode = "";

                if (pairP > 0)
                    SetAdbStatus("配对地址已填好，填入配对码后点「连接并添加」。", "blue");
                else
                    SetAdbStatus("请补上配对端口和配对码。", "amber");
            }
            RefreshSection1View();
            RefreshSection2View();
            if (_forceEditAdb && _pairAddrBox != null)
            {
                try { BeginInvoke(new Action(delegate { if (!IsDisposed && _pairAddrBox != null) { _pairAddrBox.Focus(); _pairAddrBox.SelectionStart = _pairAddrBox.Text.Length; } })); } catch { }
            }
        }

        private void CancelPendingIssuedCode()
        {
            if (_issuedCode.Length > 0 && _security != null && !_completed)
            {
                try { _security.CancelPairingCode(_issuedCode); } catch { }
            }
            _issuedCode = "";
            _codeForHost = "";
            _codeForPort = 0;
        }

        private static int FindConnectPortViaMdns(string host, int timeoutMs, int excludePairPort)
        {
        LanDiscoveryMonitor mon = null;
        try
        {
        mon = new LanDiscoveryMonitor();
        int waited = 0;
        while (waited < timeoutMs)
        {
        mon.SendMdnsProbe();
        System.Threading.Thread.Sleep(500);
        waited += 500;
        List<MdnsAdbEndpoint> snap = mon.GetMdnsSnapshot();
        foreach (MdnsAdbEndpoint ep in snap)
        {
        if (ep != null && ConnectorSecurity.SameHost(ep.Host, host) && ep.ConnectPort >= 1024 && ep.ConnectPort <= 65535 && ep.ConnectPort != excludePairPort)
        return ep.ConnectPort;
        }
        }
        }
        catch { }
        finally { try { if (mon != null) mon.Dispose(); } catch { } }
        return 0;
        }

        private async Task RunConnectAndAddAsync()
        {
            if (_connectBusy || IsDisposed || _completed) return;
            string pairAddrRaw = (_pairAddrBox.Text ?? "").Trim();
            string code = (_sysPairCodeBox.Text ?? "").Trim();
            string connRaw = (_connectAddrBox.Text ?? "").Trim();

            string pairHost, connHost;
            int pairPort, connPort;
            if (!TrySplitHostPort(pairAddrRaw, out pairHost, out pairPort, false))
            {
                SetAdbStatus("配对地址格式不正确或缺少端口（如 192.168.5.100:40791）。请先开启手机配对弹窗或补端口。", "red");
                return;
            }
            if (code.Length != 6 || !IsDigits(code))
            {
                SetAdbStatus("请在「配对码」框填入手机配对弹窗上的 6 位数字。", "red");
                return;
            }
            bool hasManualConn = TrySplitHostPort(connRaw, out connHost, out connPort, true);
            if (hasManualConn && (connPort == pairPort || !ConnectorSecurity.SameHost(connHost, pairHost))) hasManualConn = false;

            _connectBusy = true;
            _connectAddBtn.Enabled = false;
            _rescanBtn.Enabled = false;
            SetAdbStatus("正在通过电脑软件执行 adb pair 配对（不用命令行）…", "blue");
            string finalConnHost = connHost;
            int finalConnPort = connPort;
            string errorMsg = null;
            bool pairStageOk = false;
            bool skipPair = (pairAddrRaw == _pairedSkipAddr && code == _pairedSkipCode && _pairedSkipAddr.Length > 0);

            await Task.Run(delegate
            {
                try
                {
                    if (!skipPair)
                    {
                        ToolResult pairRes = DeviceToolsService.WirelessPair(pairHost + ":" + pairPort, code);
                        if (!pairRes.Ok)
                        {
                            errorMsg = pairRes.Message;
                            return;
                        }
                    }
                    pairStageOk = true;
                    bool manualGiven = hasManualConn && finalConnPort > 0 && finalConnPort != pairPort;
                    if (!manualGiven)
                    {
                    int autoPort = FindConnectPortViaMdns(pairHost, 3800, pairPort);
                    if (autoPort > 0)
                    {
                    finalConnHost = pairHost;
                    finalConnPort = autoPort;
                    }
                    else
                    {
                    errorMsg = "need_manual_connect_port";
                    return;
                    }
                    }
                    ToolResult connRes = DeviceToolsService.ConnectTcp(finalConnHost + ":" + finalConnPort);
                    if (!connRes.Ok)
                    {
                        errorMsg = connRes.Message;
                        return;
                    }
                    EndpointProbe probe = AdbService.ProbeEndpoint(finalConnHost, finalConnPort, 2500);
                    if (probe.State == "unauthorized")
                    {
                        errorMsg = "connect_failed_auth";
                    }
                }
                catch (Exception ex) { errorMsg = "连接异常：" + ex.Message; }
            });

            _connectBusy = false;
            if (IsDisposed || _completed) return;
            _connectAddBtn.Enabled = true;
            _rescanBtn.Enabled = true;
            if (pairStageOk)
            {
            _pairedSkipAddr = pairHost + ":" + pairPort;
            _pairedSkipCode = code;
            if (_connectAddrBox != null) _connectAddrBox.Text = pairHost + ":" + finalConnPort;
            }

            if (errorMsg != null)
            {
                if (errorMsg == "need_manual_connect_port")
                {
                _manualConnAddrExpanded = true;
                if (_connectAddrBox != null) _connectAddrBox.Text = pairHost + ":";
                RefreshSection1View();
                SetAdbStatus("配对已成功！但未自动识别到连接端口，请把「无线调试」首页的端口填入下方「连接地址」再点「连接并添加」（会自动跳过重复配对）。", "amber");
                }
                else if (errorMsg == "connect_failed_auth")
                    SetAdbStatus("已在电脑上发起连接，但手机调试授权未确认。请在手机弹窗点「允许」后重试。", "amber");
                else if (pairStageOk)
                    SetAdbStatus("配对已成功，但连接失败：" + errorMsg + "（请检查连接端口是否填成了配对端口）", "red");
                else
                    SetAdbStatus("配对失败：" + errorMsg, "red");
                return;
            }

            _pairedSkipAddr = pairHost + ":" + pairPort;
            _pairedSkipCode = code;
            if (_connectAddrBox != null) _connectAddrBox.Text = pairHost + ":" + finalConnPort;
            PairCandidateDevice connected = new PairCandidateDevice();
            connected.Host = finalConnHost;
            connected.Port = finalConnPort;
            connected.ConnectPort = finalConnPort;
            connected.State = "device";
            connected.Model = (_selected != null && !string.IsNullOrEmpty(_selected.Model) && !_selected.Model.StartsWith("adb-", StringComparison.OrdinalIgnoreCase)) ? _selected.Model : ("设备 " + finalConnHost);
            connected.Source = "adb";
            foreach (PairCandidateDevice it in _items)
            {
                if (ConnectorSecurity.SameHost(it.Host, finalConnHost)) { connected.Model = string.IsNullOrEmpty(it.Model) ? connected.Model : it.Model; break; }
            }
            _selected = connected;
            SetAdbStatus("已连接 " + finalConnHost + ":" + finalConnPort, "green");
            MarkStep1Ready(false);
        }

        private void MarkStep1Ready(bool generateCodeNow)
        {
        _step1Ready = true;
        _forceEditAdb = false;
        if (_kidsBefore.Count == 0) SnapshotTrustedKids();
        RefreshSection1View();
        RefreshSection2View();
        if (_pairCodeInputBox != null && _step1Ready && !_completed && !_pairBusy)
        {
        try { _pairCodeInputBox.Focus(); } catch { }
        }
        }

        private string GetTargetHostForPair()
        {
        if (_selected != null && !string.IsNullOrEmpty(_selected.Host)) return _selected.Host.Trim();
        if (_list != null)
        {
        PairCandidateDevice sel = _list.SelectedItem as PairCandidateDevice;
        if (sel != null && !string.IsNullOrEmpty(sel.Host)) return sel.Host.Trim();
        }
        if (_pairAddrBox != null)
        {
        string raw = (_pairAddrBox.Text ?? "").Trim();
        if (raw.Length > 0)
        {
        string ph; int pp;
        if (TrySplitHostPort(raw, out ph, out pp, false) && !string.IsNullOrEmpty(ph)) return ph.Trim();
        int colon = raw.IndexOf(':');
        return (colon > 0 ? raw.Substring(0, colon) : raw).Trim();
        }
        }
        return "";
        }

        private async void StartPairWithPhoneCode()
        {
        if (_pairBusy || _completed || IsDisposed || _security == null) return;
        string code = (_pairCodeInputBox != null ? _pairCodeInputBox.Text : "").Trim();
        if (code.Length != 6 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^\\d{6}$"))
        {
        SetStatus("请输入手机上显示的 6 位数字配对码（6 位数字）。", false, "amber");
        if (_pairCodeInputBox != null) { _pairCodeInputBox.Focus(); _pairCodeInputBox.SelectAll(); }
        return;
        }
        string targetHost = GetTargetHostForPair();
        if (string.IsNullOrEmpty(targetHost))
        {
        SetStatus("尚未获取到手机 IP，请先完成上方「① 连接手机」。", true, "amber");
        return;
        }
        _pairBusy = true;
        RefreshSection2View();
        if (_doPairBtn != null) { _doPairBtn.Enabled = false; _doPairBtn.Text = "核对中…"; }
        if (_pairCodeInputBox != null) _pairCodeInputBox.Enabled = false;
        SetStatus("正在向手机发送配对请求（" + targetHost + "），请稍候…", false, "blue");

        string err = "";
        try { err = await _security.PairWithPhoneAsync(targetHost, code); }
        catch (Exception ex) { err = "exception:" + ex.GetType().Name; }

        _pairBusy = false;
        if (IsDisposed) return;
        if (_doPairBtn != null) { _doPairBtn.Enabled = true; _doPairBtn.Text = "确认配对"; }
        if (_pairCodeInputBox != null) _pairCodeInputBox.Enabled = true;

        if (err.Length == 0)
        {
        SetStatus("配对成功！正在加入左侧设备列表…", false, "green");
        CheckPairSuccess();
        return;
        }

        string msg;
        if (err.StartsWith("bad_code", StringComparison.Ordinal))
        {
        string rem = err.Contains(":") ? err.Substring(err.IndexOf(':') + 1) : "";
        msg = "配对码不正确：请核对手机屏幕上当前显示的 6 位数字" + (rem.Length > 0 ? ("（手机端剩余可尝试 " + rem + " 次）") : "") + "。";
        }
        else if (err == "locked")
        {
        msg = "手机上的配对码已被作废（连续输错次数过多或已使用），请在手机上点「换一个新的配对码」后再输入。";
        }
        else if (err == "expired")
        {
        msg = "手机上的配对码已过期或已被使用，请在手机上点「换一个新的配对码」获取新码后重试。";
        }
        else if (err == "timeout")
        {
        msg = "未收到手机配对回应：请确认手机 App 正显示配对码、与电脑在同一 Wi-Fi，且电脑防火墙允许本软件通信。";
        }
        else
        {
        msg = "配对失败（" + err + "），请在手机上换一个新的配对码后重试。";
        }
        SetStatus(msg, true, "red");
        if (_pairCodeInputBox != null && err.StartsWith("bad_code", StringComparison.Ordinal)) { _pairCodeInputBox.SelectAll(); _pairCodeInputBox.Focus(); }
        RefreshSection2View();
        }

        private void IssueNewCode()
        {
            if (_selected == null || _completed || _security == null) return;
            _closeTimer.Stop();
            CancelPendingIssuedCode();
            SnapshotTrustedKids();
            string code = _security.GeneratePairCode();
            _issuedCode = code;
            _codeForHost = _selected.Host ?? "";
            _codeForPort = _selected.Port;
            _pairDoneLabel.Visible = false;
            RefreshSection2View();
            ThemePalette p = AppTheme.For(_nightGetter());
            _codeLabel.Text = code;
            _codeLabel.ForeColor = p.Accent;
            _expiryLabel.Text = "一次性 · 5 分钟内有效\r\n剩余 299 秒";
            _expiryLabel.ForeColor = p.Muted;
            string targetLabel = string.IsNullOrEmpty(_selected.Model) ? _selected.Host : (_selected.Model + "（" + _selected.Host + "）");
            SetStatus("已生成配对码（预填目标：" + targetLabel + "）——任意一台手机输入正确的当前配对码即可完成绑定并自动加入列表。", false, "muted");
        }

        private void TickRefresh()
        {
            try
            {
                if (IsDisposed || !Visible) return;
                if (_lastDark != _nightGetter())
                {
                    ApplyPalette();
                    _lastDark = _nightGetter();
                }
                MergeLiveMdnsUpdates();
                if (!_pairBusy) { RefreshSection1View(); RefreshSection2View(); CheckPairSuccess(); }
            }
            catch { }
        }

        private void MergeLiveMdnsUpdates()
        {
            if (_monitor == null || _completed) return;
            List<MdnsAdbEndpoint> snap = _monitor.GetMdnsSnapshot();
            if (snap.Count == 0) return;

            string sig = "";
            foreach (MdnsAdbEndpoint ep in snap) sig += ep.Host + ":" + ep.ConnectPort + ":" + ep.PairPort + ";";
            if (sig == _lastMdnsSig) return;
            _lastMdnsSig = sig;

            // Merge mDNS findings into the list without clobbering user's manual edits.
            HashSet<string> listedKeys = GetKnownTrustedHosts();
            List<PairCandidateDevice> merged = CandidateMerger.Merge(_items, snap, null, listedKeys);
            string prevHost = _selected != null ? _selected.Host : "";
            int prevPort = _selected != null ? _selected.Port : 0;

            _items.Clear();
            _items.AddRange(merged);
            _loadingSelection = true;
            try
            {
                int selectedIdx = -1;
                _list.Items.Clear();
                foreach (PairCandidateDevice item in _items)
                {
                    int idx = _list.Items.Add(item);
                    if (prevHost.Length > 0 && ConnectorSecurity.SameHost(item.Host, prevHost) && (prevPort <= 0 || item.Port == prevPort)) selectedIdx = idx;
                }
                if (selectedIdx >= 0) _list.SelectedIndex = selectedIdx;
            }
            finally { _loadingSelection = false; }

            // Auto-fill latest pair port while pairing dialog is open, unless user typed custom text.
            if (!_step1Ready || _forceEditAdb)
            {
                foreach (MdnsAdbEndpoint ep in snap)
                {
                    if (ep.PairPort <= 0) continue;
                    bool isCurrent = _selected == null || ConnectorSecurity.SameHost(_selected.Host, ep.Host);
                    string currentPairBox = (_pairAddrBox.Text ?? "").Trim();
                    bool untouched = currentPairBox.Length == 0 || currentPairBox == _lastAutoPairAddr;
                    if (isCurrent && untouched)
                    {
                        string nextPair = ep.Host + ":" + ep.PairPort;
                        if (currentPairBox != nextPair)
                        {
                            _pairAddrBox.Text = nextPair;
                            _lastAutoPairAddr = nextPair;
                            SetAdbStatus("已自动同步系统配对弹窗的最新端口！请填入 6 位配对码。", "green");
                        }
                    }
                }
            }
        }

        private void CheckPairSuccess()
        {
            if (_completed || _pairBusy || _selected == null || _security == null) return;
            List<TrustedDeviceInfo> snapshot = _security.GetTrustedSnapshot();
            foreach (TrustedDeviceInfo info in snapshot)
            {
                if (info == null || string.IsNullOrEmpty(info.Kid)) continue;
                if (_kidsBefore.Contains(info.Kid)) continue;
                // Any new key added via the code issued by THIS dialog is authorized by this code.
                // Bind to the ACTUAL device IP that completed the handshake (never reject just because
                // a different pre-selected candidate row was highlighted in the list).
                _completed = true;
                _tickTimer.Stop();
                string actualHost = !string.IsNullOrEmpty(info.Host) ? info.Host : (_selected.Host ?? "");
                int actualPort = _selected.Port >= 1024 ? _selected.Port : 5555;
                string actualModel = _selected.Model ?? "";
                try
                {
                    Dictionary<string, AdbDeviceInfo> devs = AdbService.GetDevices();
                    foreach (KeyValuePair<string, AdbDeviceInfo> kv in devs)
                    {
                        AdbDeviceInfo di = kv.Value;
                        if (di == null || string.IsNullOrEmpty(di.Serial)) continue;
                        int col = di.Serial.LastIndexOf(':');
                        if (col > 0)
                        {
                            string sh = di.Serial.Substring(0, col);
                            int sp;
                            if (ConnectorSecurity.SameHost(sh, actualHost) && int.TryParse(di.Serial.Substring(col + 1), out sp) && sp >= 1024)
                            {
                                actualPort = sp;
                                if (!string.IsNullOrEmpty(di.Model)) actualModel = di.Model;
                                break;
                            }
                        }
                    }
                }
                catch { }

                _sec2Pill.Text = "配对成功";
                _sec2Pill.ForeColor = Color.FromArgb(20, 148, 91);
                _pairLockedLabel.Visible = false;
                if (_pairInputPanel != null) _pairInputPanel.Visible = false;
                _pairActivePanel.Visible = false;
                _pairDoneLabel.Visible = true;
                SetStatus("配对成功！已加入左侧设备列表，本窗口即将自动关闭。", false, "green");
                try
                {
                    if (_onPairedAdd != null && !string.IsNullOrEmpty(actualHost))
                    {
                        _onPairedAdd(actualHost, actualPort, actualModel);
                    }
                }
                catch (Exception ex) { AppLog.Write("AddPairDeviceDialog onPairedAdd failed: " + ex.Message); }
                _closeTimer.Start();
                return;
            }
        }

        private int LayoutManualPanel()
        {
        if (_connAddrLabel == null) return 244;
        // 配对端口与连接端口是两个不同端口，连接地址默认直接显示三行平铺
        _connAddrLabel.Visible = true;
        _connAddrLabel.Top = 84;
        if (_connectAddrHost != null) { _connectAddrHost.Visible = true; _connectAddrHost.Top = 80; }
        if (_connAddrHintLabel != null) { _connAddrHintLabel.Visible = true; _connAddrHintLabel.Top = 84; _connAddrHintLabel.Width = 208; }
        if (_connManualToggleLabel != null) _connManualToggleLabel.Visible = false;
        if (_adbStatusLabel != null)
        {
            _adbStatusLabel.Top = 118; _adbStatusLabel.Height = 52;
            _adbStatusLabel.Text = "配对地址与配对码照填「配对弹窗」，连接地址填「无线调试」首页端口。";
        }
        if (_connectAddBtn != null) _connectAddBtn.Top = 176;
        if (_pairAutoHintLabel != null) { _pairAutoHintLabel.Top = 182; _pairAutoHintLabel.Width = 192; _pairAutoHintLabel.Text = "自动连接"; }
        if (_collapseAdvBtn != null) _collapseAdvBtn.Top = 180;
        return 244;
        }

        private void RefreshSection1View()
        {
        if (_sec1EditPanel == null) return;
        bool showAdvanced = _forceEditAdb;
        bool showDone = _step1Ready && !showAdvanced;
        _sec1EditPanel.Visible = showAdvanced;
        _sec1DonePanel.Visible = !showAdvanced;
        _sec1Pill.Text = showAdvanced ? "手动配对模式" : (showDone ? "已连接" : (_connectBusy ? "扫描中…" : "待配对"));
        _sec1Pill.ForeColor = showDone ? Color.FromArgb(20, 148, 91) : AppTheme.For(_nightGetter()).Accent;
        if (_reEditBtn != null) _reEditBtn.Text = "手动配对（非 Root）";
        ThemePalette tp = AppTheme.For(_nightGetter());
        _sec1DoneLabel.BackColor = tp.CardBg;
        if (IsSelectedTargetAlreadyPaired())
        {
        _sec1DoneLabel.ForeColor = tp.Dark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(20, 148, 91);
        _sec1DoneLabel.Text = "✓ 已配对，回主界面选中即可投屏";
        if (_sec1HintDot != null) _sec1HintDot.Visible = false;
        }
        else
        {
        _sec1DoneLabel.ForeColor = tp.Muted;
        _sec1DoneLabel.Text = "下一步：在下方输入手机的 6 位配对码";
        if (_sec1HintDot != null) { _sec1HintDot.Visible = true; _sec1HintDot.BackColor = tp.CardBg; _sec1HintDot.ForeColor = tp.Accent; }
        }
        // Compact mode is the default (three-box ADB form hidden unless Advanced is clicked).
        _mdnsHintLabel.Visible = false;
        UpdateSectionVisibilityAndHeight();
        if (!IsDisposed) { Invalidate(true); }
        }

        private bool IsSelectedTargetAlreadyPaired()
        {
        string th = GetTargetHostForPair();
        if (string.IsNullOrEmpty(th)) return false;
        try
        {
        DeviceConfig tmp = new DeviceConfig();
        tmp.Host = th;
        if (_security != null && _security.IsDeviceTrusted(tmp)) return true;
        }
        catch { }
        return false;
        }

        private void UpdateSectionVisibilityAndHeight()
        {
        if (_completed) return;
        bool showAdvanced = _forceEditAdb;
        bool alreadyPaired = IsSelectedTargetAlreadyPaired();
        bool showSec2 = !showAdvanced && !alreadyPaired;

        _listCard.Height = showAdvanced ? (LayoutManualPanel() + 212) : 262;
        if (_divLabel != null) { _divLabel.Visible = showSec2; _divLabel.Top = 360; }
        if (_pairCard != null) { _pairCard.Visible = showSec2; _pairCard.Top = 384; }

        int pairBottom = showSec2 ? (_pairCard.Top + _pairCard.Height) : (_listCard.Top + _listCard.Height);
        if (_bottomHint != null)
        {
        _bottomHint.Top = pairBottom + 10;
        if (alreadyPaired && !showAdvanced)
        {
        _bottomHint.Text = "已配对，回主界面选中即可投屏。";
        }
        else
        {
        _bottomHint.Text = "配对成功自动加入列表。";
        }
        }
        if (_closeBtn != null) _closeBtn.Top = pairBottom + 8;
        if (_bottomHint != null && _closeBtn != null) _bottomHint.Width = Math.Max(120, _closeBtn.Left - _bottomHint.Left - 16);
        ClientSize = new Size(600, (_closeBtn != null ? _closeBtn.Top : pairBottom + 8) + 52);
        }

        private void RefreshSection2View()
        {
        if (_sec2Pill == null) return;
        if (_completed) return;
        string th = GetTargetHostForPair();
        bool ready = !string.IsNullOrEmpty(th) && !_forceEditAdb;
        if (_pairGenPanel != null) _pairGenPanel.Visible = !ready;
        if (_pairActivePanel != null) _pairActivePanel.Visible = false;
        if (_pairInputPanel != null) _pairInputPanel.Visible = ready;
        if (_pairInputTip != null) _pairInputTip.Text = "输入手机上显示的 6 位配对码：";
        if (_pairCodeInputBox != null && !_pairBusy) _pairCodeInputBox.Enabled = ready;
        _sec2Pill.Text = _pairBusy ? "正在配对…" : (ready ? "待输入配对码" : "请先选手机");
        _sec2Pill.ForeColor = ready ? AppTheme.For(_nightGetter()).Accent : AppTheme.For(_nightGetter()).Muted;
        UpdateSectionVisibilityAndHeight();
        }

        private void SetAdbStatus(string text, string kind)
        {
            if (_adbStatusLabel == null) return;
            _adbStatusLabel.Text = text;
            _adbStatusLabel.Tag = kind ?? "muted";
            if (kind == "red") _adbStatusLabel.ForeColor = Color.FromArgb(220, 38, 38);
            else if (kind == "green") _adbStatusLabel.ForeColor = Color.FromArgb(20, 148, 91);
            else if (kind == "amber") _adbStatusLabel.ForeColor = Color.FromArgb(181, 71, 8);
            else if (kind == "blue") _adbStatusLabel.ForeColor = AppTheme.For(_nightGetter()).Accent;
            else _adbStatusLabel.ForeColor = AppTheme.For(_nightGetter()).Muted;
        }

        private void SetStatus(string text, bool isError, string kind)
        {
            if (_statusLabel == null || IsDisposed) return;
            _statusLabel.Text = text;
            if (isError || kind == "red") _statusLabel.ForeColor = Color.FromArgb(220, 38, 38);
            else if (kind == "green") _statusLabel.ForeColor = Color.FromArgb(20, 148, 91);
            else if (kind == "amber") _statusLabel.ForeColor = Color.FromArgb(181, 71, 8);
            else _statusLabel.ForeColor = AppTheme.For(_nightGetter()).Text;
        }

        private static bool TrySplitHostPort(string raw, out string host, out int port, bool requireExplicitPort)
        {
            host = "";
            port = 0;
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return false;
            int colon = s.LastIndexOf(':');
            if (colon < 0)
            {
                if (requireExplicitPort) return false;
                host = s.Trim();
                IPAddress ip0;
                return IPAddress.TryParse(host, out ip0);
            }
            host = s.Substring(0, colon).Trim();
            string pText = s.Substring(colon + 1).Trim();
            IPAddress ip;
            if (!IPAddress.TryParse(host, out ip)) return false;
            if (!int.TryParse(pText, out port) || port < 1024 || port > 65535) { port = 0; return false; }
            return true;
        }

        private static bool IsDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        private void SnapshotTrustedKids()
        {
            _kidsBefore = new HashSet<string>(StringComparer.Ordinal);
            if (_security == null) return;
            foreach (TrustedDeviceInfo info in _security.GetTrustedSnapshot())
            {
                if (info != null && !string.IsNullOrEmpty(info.Kid)) _kidsBefore.Add(info.Kid);
            }
        }

        private void DrawCandidateItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            PairCandidateDevice item = _list.Items[e.Index] as PairCandidateDevice;
            if (item == null) return;
            bool dark = _nightGetter();
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = UiThemeColors.CardBg(dark);
            using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            if (selected || e.Index == _hoverIndex)
            {
                RectangleF rr = new RectangleF(4, e.Bounds.Top + 2, _list.ClientSize.Width - 10, e.Bounds.Height - 4);
                using (GraphicsPath path = OverlayDrawing.Rounded(rr, 8f))
                using (SolidBrush sb = new SolidBrush(selected ? (dark ? Color.FromArgb(33, 58, 108) : Color.FromArgb(233, 241, 255)) : (dark ? Color.FromArgb(35, 48, 76) : Color.FromArgb(244, 247, 252))))
                    g.FillPath(sb, path);
            }

            string title = string.IsNullOrEmpty(item.Model) ? "局域网设备" : item.Model;
            string addr = item.Port > 0 ? (item.Host + ":" + item.Port) : (item.Host + "（端口待补）");
            using (Font tf = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold))
            using (Font af = new Font("Consolas", 8F, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, title, tf, new Rectangle(e.Bounds.Left + 12, e.Bounds.Top + 3, 260, 15), ThemePalette(dark).Text,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, addr, af, new Rectangle(e.Bounds.Left + 12, e.Bounds.Top + 17, 300, 14), ThemePalette(dark).Muted,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            bool candPaired = false;
            try { DeviceConfig tcd = new DeviceConfig(); tcd.Host = item.Host; if (_security != null && _security.IsDeviceTrusted(tcd)) candPaired = true; } catch { }
            string tag = candPaired ? "已配对" : "待配对";
            Color tagColor = candPaired ? Color.FromArgb(20, 148, 91) : AppTheme.For(dark).Accent;
            TextRenderer.DrawText(g, tag, new Font("Microsoft YaHei UI", 8F, FontStyle.Bold),
                new Rectangle(e.Bounds.Right - 158, e.Bounds.Top, 148, e.Bounds.Height), tagColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        private static ThemePalette ThemePalette(bool dark) { return AppTheme.For(dark); }

        private ModernCardPanel MakeCard(int x, int y, int w, int h)
        {
            ModernCardPanel card = new ModernCardPanel();
            card.Location = new Point(x, y);
            card.Size = new Size(w, h);
            card.CornerRadius = 18f;
            return card;
        }

        private Label MakeLabel(string text, float size, FontStyle style, int x, int y, int w, int h, Control parent)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Microsoft YaHei UI", size, style);
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.AutoEllipsis = true;
            l.TextAlign = ContentAlignment.MiddleLeft;
            (parent ?? this).Controls.Add(l);
            return l;
        }

        private ModernButton MakeButton(string text, ModernButtonStyle style, Control parent, Point loc, Size size, string icon)
        {
            ModernButton b = new ModernButton();
            b.Text = text;
            b.Variant = style;
            b.IconKind = icon ?? "";
            b.Location = loc;
            b.Size = size;
            b.CornerRadius = Math.Min(17, size.Height / 2);
            b.Font = new Font("Microsoft YaHei UI", 9F, style == ModernButtonStyle.Primary ? FontStyle.Bold : FontStyle.Regular);
            parent.Controls.Add(b);
            return b;
        }

        private void ApplyPalette()
        {
            bool dark = _nightGetter();
            ThemePalette p = AppTheme.For(dark);
            BackColor = p.DialogBg;
            ForeColor = p.Text;
            ApplyColorsRecursive(this, p);
            // Preserve semantic colors after palette refresh.
            if (_sec1DoneLabel != null) _sec1DoneLabel.BackColor = p.CardBg;
                        if (_sec1HintDot != null) { _sec1HintDot.BackColor = p.CardBg; _sec1HintDot.ForeColor = p.Accent; }
                        RefreshSection1View();
            if (_pairDoneLabel != null) { _pairDoneLabel.BackColor = dark ? Color.FromArgb(22, 62, 42) : Color.FromArgb(231, 247, 238); _pairDoneLabel.ForeColor = dark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(20, 148, 91); }
            if (_adbStatusLabel != null) _adbStatusLabel.Tag = _adbStatusLabel.Tag;
        }

        private void ApplyColorsRecursive(Control parent, ThemePalette p)
        {
            foreach (Control c in parent.Controls)
            {
                RoundedInputBox rin = c as RoundedInputBox;
                if (rin != null)
                {
                    rin.ApplyTheme(p.Dark ? p.InputBg : p.CardBg, p.CardBorder, p.Text, p.Accent);
                    continue;
                }
                RoundedListHost rlh = c as RoundedListHost;
                if (rlh != null) rlh.ApplyTheme(p.CardBg, p.CardBorder);

                ModernCardPanel card = c as ModernCardPanel;
                if (card != null) { card.BackColor = p.CardBg; card.BorderColor = p.CardBorder; }

                ModernButton mb = c as ModernButton;
                if (mb != null) { mb.NightMode = p.Dark; mb.Invalidate(); }

                if (c is ListBox) { c.BackColor = p.CardBg; c.ForeColor = p.Text; c.Invalidate(); }
                else if (c is TextBox) { c.BackColor = p.InputBg; c.ForeColor = p.Text; }
                else if (c is Panel && !(c is ModernCardPanel))
                {
                    c.BackColor = (parent is ModernCardPanel) ? p.CardBg : p.DialogBg;
                }
                else if (c is Label)
                {
                    Label lbl = (Label)c;
                    string role = lbl.Tag as string;
                    if (lbl == _sec1DoneLabel || lbl == _pairDoneLabel || lbl == _sec1HintDot) { }
                    else
                    {
                        lbl.BackColor = (parent is ModernCardPanel || parent is Panel) ? parent.BackColor : p.DialogBg;
                        if (role == "accent") lbl.ForeColor = p.Accent;
                        else if (role == "muted") lbl.ForeColor = p.Muted;
                        else if (role == "green") lbl.ForeColor = Color.FromArgb(20, 148, 91);
                        else if (role == "amber") lbl.ForeColor = Color.FromArgb(181, 71, 8);
                        else if (lbl.ForeColor != Color.FromArgb(220, 38, 38) && lbl.ForeColor != Color.FromArgb(20, 148, 91)) lbl.ForeColor = p.Text;
                    }
                }
                if (!(c is Label) && !(c is TextBox) && !(c is RoundedInputBox)) ApplyColorsRecursive(c, p);
            }
        }

        private sealed class RoundedListHost : Panel
        {
            private Color _borderColor = Color.FromArgb(232, 237, 245);
            private Color _surface = Color.White;
            private const float Radius = 12f;
            public RoundedListHost()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Padding = new Padding(3);
                BackColor = Color.White;
            }
            public void ApplyTheme(Color surface, Color border)
            {
                _surface = surface;
                _borderColor = border;
                BackColor = surface;
                Invalidate(true);
            }
            protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); UpdateRegionSafe(); }
            protected override void OnLayout(LayoutEventArgs levent) { base.OnLayout(levent); UpdateRegionSafe(); }
            private void UpdateRegionSafe()
            {
                if (Width <= 2 || Height <= 2) return;
                using (GraphicsPath gp = OverlayDrawing.Rounded(new RectangleF(0, 0, Width, Height), Radius))
                {
                    if (Region != null) Region.Dispose();
                    Region = new Region(gp);
                }
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush sb = new SolidBrush(_surface)) g.FillRectangle(sb, ClientRectangle);
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath p = OverlayDrawing.Rounded(rect, Radius))
                using (Pen pen = new Pen(_borderColor, 1f)) g.DrawPath(pen, p);
            }
        }

        private sealed class RoundedInputBox : Panel
        {
            private readonly TextBox _inner;
            private readonly float _radius;
            private Color _borderColor = Color.FromArgb(225, 231, 240);
            private Color _focusColor = Color.FromArgb(47, 107, 255);

            public RoundedInputBox(TextBox inner, float radius)
            {
                _inner = inner;
                _radius = radius;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                TabStop = false;
                BackColor = Color.White;
                _inner.BorderStyle = BorderStyle.None;
                Controls.Add(_inner);
            }
            protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); UpdateRegionAndInner(); }
            protected override void OnLayout(LayoutEventArgs levent) { base.OnLayout(levent); UpdateRegionAndInner(); }
            private void UpdateRegionAndInner()
            {
                if (Width <= 2 || Height <= 2) return;
                using (GraphicsPath gp = OverlayDrawing.Rounded(new RectangleF(0, 0, Width, Height), _radius))
                {
                    if (Region != null) Region.Dispose();
                    Region = new Region(gp);
                }
                int th = Math.Max(18, _inner.PreferredHeight);
                int top = Math.Max(3, (Height - th) / 2);
                _inner.SetBounds(11, top, Math.Max(20, Width - 22), th);
            }
            public void ApplyTheme(Color surface, Color border, Color textColor, Color focusColor)
            {
                BackColor = surface;
                _borderColor = border;
                _focusColor = focusColor;
                _inner.BackColor = surface;
                _inner.ForeColor = textColor;
                Invalidate(true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath p = OverlayDrawing.Rounded(rect, _radius))
                using (Pen pen = new Pen(ContainsFocus ? _focusColor : _borderColor, ContainsFocus ? 1.5f : 1f))
                    g.DrawPath(pen, p);
            }
        }
    }
}
