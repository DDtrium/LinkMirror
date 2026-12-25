using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScrcpyManager
{
    public sealed class BatchPreflightItem
    {
        public string Label;
        public string SubLabel = "";
        public bool CanRun = true;
        public string Note = "";
        public string ResolvedSerial = "";
        public object Tag;
        public string StatusText = "";

        public override string ToString()
        {
            string suffix = StatusText.Length > 0 ? ("  —  " + StatusText) : (CanRun ? "" : ("（不可执行：" + Note + "）"));
            return (string.IsNullOrEmpty(Label) ? "未命名" : Label) + suffix;
        }
    }

    /// <summary>
    /// Reusable three-stage dialog: Preflight (choose devices) -> Running (bounded concurrency,
    /// cancel support) -> Done (per-device real success/failure report, never fake full success).
    /// </summary>
    public sealed class BatchTaskDialog : Form
    {
        private readonly bool _darkMode;
        private readonly string _confirmPrompt;
        private readonly int _concurrency;
        private readonly Func<string, string, CancellationToken, Task<ToolResult>> _runner;
        private readonly List<BatchPreflightItem> _items;
        private CheckedListBox _deviceList;
        private ListBox _resultList;
        private Label _stageHint;
        private ProgressBar _progress;
        private ModernButton _startBtn;
        private ModernButton _cancelBtn;
        private ModernButton _closeBtn;
        private ModernButton _selectAllBtn;
        private CancellationTokenSource _cts;
        private bool _running;

        public BatchTaskDialog(string title, string summary, bool darkMode, string confirmPrompt,
            List<BatchPreflightItem> items, int concurrency, Control extraInputPanel, int extraInputHeight,
            Func<string, string, CancellationToken, Task<ToolResult>> runner)
        {
            _darkMode = darkMode;
            _confirmPrompt = confirmPrompt ?? "";
            _concurrency = Math.Max(1, concurrency);
            _runner = runner;
            _items = items ?? new List<BatchPreflightItem>();

            ThemePalette p = AppTheme.For(darkMode);
            Text = title;
            Font = new Font("Microsoft YaHei UI", 9.5F);
            BackColor = p.DialogBg;
            ForeColor = p.Text;
            ClientSize = new Size(660, 640 + extraInputHeight);
            MinimumSize = new Size(600, 560);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;

            Label header = new Label();
            header.Text = title;
            header.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
            header.Location = new Point(20, 16);
            header.Size = new Size(610, 30);
            header.ForeColor = p.Text;
            Controls.Add(header);

            Label summaryLabel = new Label();
            summaryLabel.Text = summary ?? "";
            summaryLabel.Font = new Font("Microsoft YaHei UI", 9F);
            summaryLabel.Location = new Point(22, 50);
            summaryLabel.Size = new Size(612, 42);
            summaryLabel.ForeColor = p.Muted;
            Controls.Add(summaryLabel);

            int topY = 98;
            if (extraInputPanel != null && extraInputHeight > 0)
            {
                extraInputPanel.Location = new Point(20, topY);
                extraInputPanel.Size = new Size(620, extraInputHeight);
                extraInputPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                Controls.Add(extraInputPanel);
                topY += extraInputHeight + 10;
            }

            _stageHint = new Label();
            _stageHint.Text = "预检：勾选要执行的在线设备（灰字项当前不可执行）。";
            _stageHint.Location = new Point(22, topY);
            _stageHint.Size = new Size(450, 24);
            _stageHint.ForeColor = p.Text;
            Controls.Add(_stageHint);

            _selectAllBtn = MakeButton("全选可执行", ModernButtonStyle.Outline, new Point(530, topY - 4), new Size(112, 30));
            _selectAllBtn.Click += delegate
            {
                bool anyUnchecked = false;
                for (int i = 0; i < _deviceList.Items.Count; i++)
                    if (!_deviceList.GetItemChecked(i)) { anyUnchecked = true; break; }
                for (int i = 0; i < _deviceList.Items.Count; i++)
                    _deviceList.SetItemChecked(i, anyUnchecked && _items[i].CanRun);
            };
            Controls.Add(_selectAllBtn);

            _deviceList = new CheckedListBox();
            _deviceList.Location = new Point(20, topY + 30);
            _deviceList.Size = new Size(620, 132);
            _deviceList.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _deviceList.CheckOnClick = true;
            _deviceList.Font = new Font("Microsoft YaHei UI", 9F);
            _deviceList.BackColor = p.InputBg;
            _deviceList.ForeColor = p.Text;
            _deviceList.BorderStyle = BorderStyle.FixedSingle;
            _deviceList.IntegralHeight = false;
            _deviceList.AccessibleName = "批量预检设备列表";
            Controls.Add(_deviceList);

            foreach (BatchPreflightItem item in _items)
            {
                _deviceList.Items.Add(item, item.CanRun);
            }

            Label resLabel = new Label();
            resLabel.Text = "逐台执行明细（部分失败不会显示为整体成功）";
            resLabel.Location = new Point(22, topY + 172);
            resLabel.Size = new Size(500, 24);
            resLabel.ForeColor = p.Muted;
            Controls.Add(resLabel);

            _resultList = new ListBox();
            _resultList.Location = new Point(20, topY + 200);
            _resultList.Size = new Size(620, 116);
            _resultList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _resultList.Font = new Font("Microsoft YaHei UI", 9F);
            _resultList.BackColor = p.InputBg;
            _resultList.ForeColor = p.Text;
            _resultList.BorderStyle = BorderStyle.FixedSingle;
            _resultList.IntegralHeight = false;
            _resultList.AccessibleName = "批量任务结果列表";
            Controls.Add(_resultList);

            _progress = new ProgressBar();
            _progress.Location = new Point(20, ClientSize.Height - 94);
            _progress.Size = new Size(620, 14);
            _progress.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _progress.Minimum = 0;
            _progress.Value = 0;
            Controls.Add(_progress);

            _startBtn = MakeButton("开始执行", ModernButtonStyle.Primary, new Point(386, ClientSize.Height - 66), new Size(120, 40));
            _startBtn.AccessibleName = "开始批量任务";
            _startBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _startBtn.Click += async delegate { await StartBatchAsync(); };
            Controls.Add(_startBtn);

            _cancelBtn = MakeButton("取消任务", ModernButtonStyle.DangerSoft, new Point(516, ClientSize.Height - 66), new Size(124, 40));
            _cancelBtn.AccessibleName = "取消批量任务";
            _cancelBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _cancelBtn.Enabled = false;
            _cancelBtn.Click += delegate { if (_cts != null) _cts.Cancel(); };
            Controls.Add(_cancelBtn);

            _closeBtn = MakeButton("关闭", ModernButtonStyle.Outline, new Point(20, ClientSize.Height - 66), new Size(104, 40));
            _closeBtn.AccessibleName = "关闭批量对话框";
            _closeBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _closeBtn.Click += delegate { if (!_running) Close(); };
            Controls.Add(_closeBtn);

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (_running) { e.Cancel = true; if (_cts != null) _cts.Cancel(); }
            };
        }

        private static string GetPreferredBatchSerial(DeviceConfig dc)
        {
            if (dc.PreferUsb && !string.IsNullOrEmpty(dc.UsbSerial)) return dc.UsbSerial;
            if (!string.IsNullOrEmpty(dc.Host)) return dc.GetAddress();
            return dc.UsbSerial ?? "";
        }

        private ModernButton MakeButton(string text, ModernButtonStyle style, Point loc, Size size)
        {
            ModernButton b = new ModernButton();
            b.Text = text;
            b.Variant = style;
            b.Location = loc;
            b.Size = size;
            b.NightMode = _darkMode;
            b.CornerRadius = size.Height / 2;
            b.Font = new Font("Microsoft YaHei UI", 9F, style == ModernButtonStyle.Primary ? FontStyle.Bold : FontStyle.Regular);
            return b;
        }

        private async Task StartBatchAsync()
        {
            if (_running || _runner == null) return;
            List<BatchPreflightItem> targets = new List<BatchPreflightItem>();
            for (int i = 0; i < _deviceList.Items.Count; i++)
                if (_deviceList.GetItemChecked(i) && _items[i].CanRun) targets.Add(_items[i]);
            if (targets.Count == 0)
            {
                MessageBox.Show(this, "请至少勾选一台当前可执行的目标设备。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_confirmPrompt.Length > 0)
            {
                string msg = _confirmPrompt.Replace("{count}", targets.Count.ToString());
                if (MessageBox.Show(this, msg, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            }

            _running = true;
            _cts = new CancellationTokenSource();
            _startBtn.Enabled = false;
            _selectAllBtn.Enabled = false;
            _deviceList.Enabled = false;
            _cancelBtn.Enabled = true;
            _closeBtn.Text = "执行中…";
            _resultList.Items.Clear();
            _progress.Maximum = targets.Count;
            _progress.Value = 0;
            _stageHint.Text = string.Format("正在执行：0 / {0}（并发上限 {1}）", targets.Count, _concurrency);

            object sync = new object();
            int completed = 0;
            int successCount = 0;
            int failCount = 0;
            int nextIndex = 0;

            Func<Task> worker = async delegate()
            {
                while (true)
                {
                    int current;
                    lock (sync)
                    {
                        if (nextIndex >= targets.Count) return;
                        current = nextIndex++;
                    }
                    BatchPreflightItem item = targets[current];
                    if (_cts.IsCancellationRequested)
                    {
                        lock (sync)
                        {
                            item.StatusText = "已取消（未执行）";
                            failCount++;
                        }
                        continue;
                    }
                    ToolResult result;
                    try
                    {
                        if (item.Tag == null) result = ToolResult.Fail("目标无效");
                        else
                        {
                            string serial = item.ResolvedSerial;
                            if (string.IsNullOrEmpty(serial))
                            {
                                if (item.Tag is DeviceConfig)
                                {
                                    DeviceConfig dc = (DeviceConfig)item.Tag;
                                    serial = GetPreferredBatchSerial(dc);
                                }
                                else serial = Convert.ToString(item.Tag);
                            }
                            result = await _runner(serial, item.Label, _cts.Token);
                        }
                    }
                    catch (Exception ex)
                    {
                        result = ToolResult.Fail("异常：" + ex.Message);
                    }
                    lock (sync)
                    {
                        item.StatusText = result.Ok ? ("成功：" + result.Message) : ("失败：" + result.Message);
                        if (result.Ok) successCount++; else failCount++;
                        completed++;
                    }
                    try
                    {
                        if (IsDisposed || !IsHandleCreated) return;
                        BeginInvoke(new Action(delegate
                        {
                            if (IsDisposed) return;
                            _progress.Value = Math.Min(_progress.Maximum, completed);
                            _stageHint.Text = string.Format("执行进度：{0} / {1}（成功 {2}，失败 {3}）", completed, targets.Count, successCount, failCount);
                            _resultList.Items.Add((result.Ok ? "✔ " : "✖ ") + item.Label + "：" + item.StatusText);
                        }));
                    }
                    catch { }
                }
            };

            List<Task> tasks = new List<Task>();
            int workers = Math.Min(_concurrency, targets.Count);
            for (int w = 0; w < workers; w++) tasks.Add(worker());
            await Task.WhenAll(tasks);

            bool cancelled = _cts.IsCancellationRequested;
            _running = false;
            _cancelBtn.Enabled = false;
            _closeBtn.Text = "关闭";
            _closeBtn.Enabled = true;
            _stageHint.Text = string.Format("执行结束：共 {0} 台，成功 {1} 台，失败/未执行 {2} 台{3}。",
                targets.Count, successCount, failCount, cancelled ? "（已手动取消）" : "");
            _stageHint.ForeColor = failCount == 0 ? Color.FromArgb(7, 148, 85) : Color.FromArgb(220, 100, 20);
            _resultList.TopIndex = Math.Max(0, _resultList.Items.Count - 1);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { WindowNative.ApplyWindowTitleBarTheme(Handle, _darkMode); } catch { }
        }
    }
}
