// ============================================================================
// ViperV4Pro-OpenConfig — 非盈利开源研究项目 / Non-Profit Research Project
// Original Author: Qiye-Theideamaker
// Original Repo:   https://github.com/Qiye-Theideamaker/ViperV4Pro-OpenConfig
// Copyright (c) 2026 Qiye-Theideamaker. All Rights Reserved.
//
// 【严禁商用 · 严禁转载 · 允许署名二次开发】
// 1. 本项目为纯非盈利项目，严禁任何形式的商用、售卖、付费代刷或盈利活动；
// 2. 未经作者书面授权，严禁原样转载、搬运或二次分发本源码及文档；
// 3. 允许二次开发，但必须显著注释来源于原作者 Qiye-Theideamaker 及原仓库，
//    且二次开发产物同样严禁商用盈利。详见仓库根目录 LICENSE。
//
// [STRICTLY NON-COMMERCIAL · NO REPOSTING · ATTRIBUTION REQUIRED]
// Commercial use and unauthorized reposting are prohibited. Derivative works
// are permitted ONLY with clear attribution to Qiye-Theideamaker & the repo
// above, and derivative outputs MUST remain non-commercial. See LICENSE.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ViperConfig4
{
    // 全局滚轮保护过滤器：阻止鼠标滚轮误改下拉框、数字输入框和滑块
    public class WheelGuardFilter : IMessageFilter
    {
        const int WM_MOUSEWHEEL = 0x020A;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_MOUSEWHEEL) return false;
            Control c = Control.FromHandle(m.HWnd);
            // 也检查当前鼠标光标下的控件（Win10/11 默认支持非聚焦滚轮）
            Control underMouse = FindControlAtCursor();
            if (IsGuarded(c) || IsGuarded(underMouse))
            {
                return true; // 吞掉滚轮消息，防止误修改选项值
            }
            return false;
        }

        static Control FindControlAtCursor()
        {
            Form f = Form.ActiveForm;
            if (f == null) return null;
            Point pt = f.PointToClient(Cursor.Position);
            Control cur = f.GetChildAtPoint(pt, GetChildAtPointSkip.Invisible);
            while (cur != null)
            {
                Control next = cur.GetChildAtPoint(cur.PointToClient(Cursor.Position), GetChildAtPointSkip.Invisible);
                if (next == null) break;
                cur = next;
            }
            return cur;
        }

        static bool IsGuarded(Control c)
        {
            while (c != null)
            {
                if (c is NumericUpDown || c is TrackBar) return true;
                var cb = c as ComboBox;
                if (cb != null) return !cb.DroppedDown; // 未展开下拉列表时彻底禁用滚轮
                c = c.Parent;
            }
            return false;
        }
    }

    // 暗黑自绘下拉框（避免刺眼白底，文字居中清晰）
    public class DarkComboBox : ComboBox
    {
        static readonly Color BG = Color.FromArgb(32, 39, 48);
        static readonly Color BG_DIS = Color.FromArgb(24, 29, 36);
        static readonly Color BG_SEL = Color.FromArgb(20, 68, 48);
        static readonly Color BORDER = Color.FromArgb(58, 69, 84);
        static readonly Color TXT = Color.FromArgb(236, 242, 248);
        static readonly Color TXT_DIS = Color.FromArgb(110, 122, 136);

        public DarkComboBox()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            BackColor = BG;
            ForeColor = TXT;
            ItemHeight = 22;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            Color bg = !Enabled ? BG_DIS : (selected ? BG_SEL : BG);
            Color fg = !Enabled ? TXT_DIS : (selected ? Color.FromArgb(0, 230, 118) : TXT);
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
            string text = GetItemText(Items[e.Index]);
            var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, Font, r, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x020A && !DroppedDown) return; // 双重保险拦截滚轮
            base.WndProc(ref m);
            if (m.Msg == 0x000F) // WM_PAINT 重绘深色边框与下拉箭头，消除原生白框
            {
                using (var g = Graphics.FromHwnd(Handle))
                {
                    var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                    using (var pen = new Pen(BORDER, 1f)) g.DrawRectangle(pen, rect);
                    var btnRect = new Rectangle(Width - 20, 1, 19, Height - 2);
                    using (var br = new SolidBrush(Enabled ? BG : BG_DIS)) g.FillRectangle(br, btnRect);
                    int cx = Width - 11, cy = Height / 2;
                    Point[] tri = new[] { new Point(cx - 4, cy - 2), new Point(cx + 4, cy - 2), new Point(cx, cy + 3) };
                    using (var br = new SolidBrush(Enabled ? Color.FromArgb(165, 178, 194) : TXT_DIS))
                        g.FillPolygon(br, tri);
                }
            }
        }
    }

    // 暗黑圆角卡片容器（标题左对齐，副标题自动右对齐，永不重叠）
    public class CardPanel : Panel
    {
        public string CardTitle { get; set; }
        public string CardSubtitle { get; set; }
        public Color SubtitleColor = Color.FromArgb(136, 150, 166);
        public Color BorderColor = Color.FromArgb(42, 50, 60);
        public Color CardBack = Color.FromArgb(25, 30, 36);

        public CardPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Padding = new Padding(16, 44, 16, 14);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = RoundRect(rect, 10))
            using (var br = new SolidBrush(CardBack))
            using (var pen = new Pen(BorderColor, 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            int titleRight = 16;
            if (!string.IsNullOrEmpty(CardTitle))
            {
                using (var f = new Font("Microsoft YaHei UI", 10.2f, FontStyle.Bold))
                {
                    var sz = TextRenderer.MeasureText(g, CardTitle, f, new Size(Width - 32, 24), TextFormatFlags.NoPrefix);
                    var tr = new Rectangle(16, 10, Math.Min(sz.Width + 8, Width - 32), 24);
                    TextRenderer.DrawText(g, CardTitle, f, tr, Color.FromArgb(236, 242, 248), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    titleRight = tr.Right + 14;
                }
            }

            if (!string.IsNullOrEmpty(CardSubtitle) && Width - 16 > titleRight + 30)
            {
                using (var f = new Font("Microsoft YaHei UI", 8.4f))
                {
                    var sr = new Rectangle(titleRight, 11, Width - 16 - titleRight, 22);
                    TextRenderer.DrawText(g, CardSubtitle, f, sr, SubtitleColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }

            using (var sep = new Pen(Color.FromArgb(38, 46, 56), 1f))
                g.DrawLine(sep, 14, 39, Width - 14, 39);
        }

        public static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            int d = rad * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // 5 控制点抗锯齿动态灵敏度曲线画布
    public class CurveCanvas : Control
    {
        public float[] Nodes = new float[] { 1.0f, 1.0f, 1.0f, 1.0f, 1.0f };
        public bool Interactive = true;
        int _dragIdx = -1;
        public event EventHandler CurveChanged;

        public CurveCanvas()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
        }

        public void LoadFrom250(float[] pts)
        {
            if (pts == null || pts.Length != 250) return;
            int[] idx = new[] { 0, 62, 125, 187, 249 };
            for (int i = 0; i < 5; i++)
                Nodes[i] = Math.Max(0.25f, Math.Min(3.00f, pts[idx[i]]));
            Invalidate();
        }

        public float[] ExportTo250()
        {
            float[] pts = new float[250];
            for (int i = 0; i < 250; i++)
            {
                float t = i / 249.0f * 4.0f;
                int seg = Math.Min(3, (int)t);
                float frac = t - seg;
                pts[i] = Nodes[seg] + (Nodes[seg + 1] - Nodes[seg]) * frac;
            }
            return pts;
        }

        Rectangle PlotRect() { return new Rectangle(52, 18, Width - 74, Height - 44); }

        PointF NodeToScreen(int i)
        {
            var r = PlotRect();
            float x = r.Left + r.Width * (i / 4.0f);
            float normY = (Nodes[i] - 0.25f) / (3.00f - 0.25f);
            float y = r.Bottom - normY * r.Height;
            return new PointF(x, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(18, 22, 27));
            var r = PlotRect();

            using (var gridPen = new Pen(Color.FromArgb(35, 42, 52), 1f))
            using (var refPen = new Pen(Color.FromArgb(65, 80, 95), 1f) { DashStyle = DashStyle.Dash })
            using (var f = new Font("Segoe UI", 8f))
            using (var br = new SolidBrush(Color.FromArgb(130, 145, 160)))
            {
                float[] yMarks = new[] { 0.25f, 1.0f, 2.0f, 3.0f };
                foreach (float ym in yMarks)
                {
                    float y = r.Bottom - ((ym - 0.25f) / 2.75f) * r.Height;
                    g.DrawLine(Math.Abs(ym - 1.0f) < 0.01f ? refPen : gridPen, r.Left, y, r.Right, y);
                    g.DrawString(ym.ToString("0.00x"), f, br, 6, y - 7);
                }
                for (int i = 0; i <= 4; i++)
                {
                    float x = r.Left + r.Width * (i / 4.0f);
                    g.DrawLine(gridPen, x, r.Top, x, r.Bottom);
                    g.DrawString((i * 25) + "%", f, br, x - 12, r.Bottom + 6);
                }
                g.DrawRectangle(new Pen(Color.FromArgb(52, 62, 74)), r);
            }

            var pts = new PointF[5];
            for (int i = 0; i < 5; i++) pts[i] = NodeToScreen(i);
            using (var fillPath = new GraphicsPath())
            {
                fillPath.AddLines(pts);
                fillPath.AddLine(pts[4].X, r.Bottom, pts[0].X, r.Bottom);
                fillPath.CloseFigure();
                using (var lg = new LinearGradientBrush(r, Color.FromArgb(60, 0, 230, 118), Color.FromArgb(5, 0, 230, 118), 90f))
                    g.FillPath(lg, fillPath);
            }
            using (var linePen = new Pen(Interactive ? Color.FromArgb(0, 230, 118) : Color.FromArgb(100, 120, 135), 2.4f))
                g.DrawLines(linePen, pts);

            using (var f = new Font("Segoe UI", 7.8f, FontStyle.Bold))
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = pts[i];
                    float rad = (_dragIdx == i) ? 7.5f : 5.5f;
                    using (var br = new SolidBrush(Interactive ? Color.FromArgb(0, 230, 118) : Color.Gray))
                        g.FillEllipse(br, p.X - rad, p.Y - rad, rad * 2, rad * 2);
                    g.DrawEllipse(Pens.White, p.X - rad, p.Y - rad, rad * 2, rad * 2);
                    g.DrawString(Nodes[i].ToString("0.00"), f, Brushes.LightGray, p.X - 13, p.Y - 21);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!Interactive) return;
            for (int i = 0; i < 5; i++)
            {
                var p = NodeToScreen(i);
                if (Math.Abs(e.X - p.X) <= 14 && Math.Abs(e.Y - p.Y) <= 14) { _dragIdx = i; Invalidate(); return; }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!Interactive || _dragIdx < 0) return;
            var r = PlotRect();
            float norm = (r.Bottom - e.Y) / (float)r.Height;
            float val = 0.25f + norm * 2.75f;
            val = (float)Math.Round(Math.Max(0.25f, Math.Min(3.00f, val)) * 20f) / 20f;
            if (Math.Abs(Nodes[_dragIdx] - val) > 0.001f)
            {
                Nodes[_dragIdx] = val;
                Invalidate();
                if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) { _dragIdx = -1; Invalidate(); }
    }

    // 8000Hz 帧间隔波形与抖动实时图
    public class TimingGraph : Control
    {
        readonly Queue<double> _samplesUs = new Queue<double>();
        public TimingGraph() { DoubleBuffered = true; }

        public void AddSample(double us)
        {
            if (_samplesUs.Count >= 120) _samplesUs.Dequeue();
            _samplesUs.Enqueue(us);
        }

        public void ClearSamples() { _samplesUs.Clear(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(16, 20, 25));
            var r = new Rectangle(52, 12, Width - 66, Height - 28);
            using (var p = new Pen(Color.FromArgb(40, 48, 58))) g.DrawRectangle(p, r);

            double[] marks = new[] { 125.0, 250.0, 500.0, 1000.0 };
            using (var f = new Font("Segoe UI", 7.8f))
            using (var br = new SolidBrush(Color.FromArgb(130, 145, 160)))
            {
                foreach (double m in marks)
                {
                    float y = r.Bottom - (float)(m / 1100.0) * r.Height;
                    Color c = Math.Abs(m - 125.0) < 1 ? Color.FromArgb(0, 180, 95) : Color.FromArgb(38, 46, 56);
                    using (var pen = new Pen(c) { DashStyle = DashStyle.Dot }) g.DrawLine(pen, r.Left, y, r.Right, y);
                    g.DrawString(m.ToString("0") + "us", f, br, 4, y - 6);
                }
            }

            if (_samplesUs.Count < 2) return;
            var arr = _samplesUs.ToArray();
            var pts = new PointF[arr.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                float x = r.Left + (r.Width * i) / (float)Math.Max(1, arr.Length - 1);
                double clamped = Math.Min(1100.0, Math.Max(0.0, arr[i]));
                float y = r.Bottom - (float)(clamped / 1100.0) * r.Height;
                pts[i] = new PointF(x, y);
            }
            using (var pen = new Pen(Color.FromArgb(0, 230, 118), 1.8f))
                g.DrawLines(pen, pts);
        }
    }

    public class MainForm : Form
    {
        static readonly Color C_BG      = Color.FromArgb(17, 20, 24);
        static readonly Color C_SIDE    = Color.FromArgb(21, 25, 31);
        static readonly Color C_CARD    = Color.FromArgb(25, 30, 36);
        static readonly Color C_INPUT   = Color.FromArgb(32, 39, 48);
        static readonly Color C_ACCENT  = Color.FromArgb(0, 230, 118);
        static readonly Color C_ACCENTD = Color.FromArgb(20, 56, 40);
        static readonly Color C_TEXT    = Color.FromArgb(236, 242, 248);
        static readonly Color C_MUTED   = Color.FromArgb(142, 154, 168);
        static readonly Color C_WARN    = Color.FromArgb(255, 183, 77);
        static readonly Color C_ERR     = Color.FromArgb(239, 83, 80);

        readonly ViperTransport _transport = new ViperTransport();
        DeviceSnapshot _snap = new DeviceSnapshot();
        readonly bool _previewMode;
        bool _zh = true;
        int _currentTab = 0;
        bool _loadingUi = false;

        // 顶栏与底栏控件
        DarkComboBox _cmbDevices;
        Label _lblFwBadge, _lblHookBadge, _lblBatBadge, _lblStatus, _lblSideTip;
        Button _btnRefresh, _btnImport, _btnExport, _btnLang, _btnApply, _btnUndo, _btnRedo, _btnSponsor;

        string L(string zh, string en) { return _zh ? zh : en; }

        // 全局 Undo / Redo 历史栈（每条记录保存修改前后完整设备快照）
        class HistoryItem { public string Desc; public DeviceSnapshot Before; public DeviceSnapshot After; }
        readonly Stack<HistoryItem> _undoStack = new Stack<HistoryItem>();
        readonly Stack<HistoryItem> _redoStack = new Stack<HistoryItem>();

        // 左侧导航与页面容器 (5 页)
        readonly Button[] _navBtns = new Button[5];
        readonly Panel[] _pages = new Panel[5];
        bool _hasNewFirmware = false;

        // Page 0: 性能与基础
        readonly int[] _rateVals = new[] { 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
        readonly Button[] _rateBtns = new Button[8];
        int _selectedRate = 8000;
        CheckBox _chkSplitXY;
        readonly RadioButton[] _dpiRadios = new RadioButton[5];
        readonly NumericUpDown[] _dpiX = new NumericUpDown[5];
        readonly NumericUpDown[] _dpiY = new NumericUpDown[5];
        readonly Panel[] _dpiRows = new Panel[5];
        int _stageCount = 1;
        Button _btnAddStage, _btnDelStage;
        RadioButton _radLodSym, _radLodAsym;
        DarkComboBox _cmbLodPreset;
        SmoothSlider _sldLodLift, _sldLodLand;
        Label _lblLodLiftVal, _lblLodLandVal;
        NumericUpDown _numSleep, _numLowBat;
        CardPanel _cardLed;
        readonly DarkComboBox[] _cmbLeds = new DarkComboBox[3];

        // Page 1: 动态灵敏度与角度
        TrackBar _trkAngle;
        Label _lblAngleVal;
        Button _btnAngleZero;
        CheckBox _chkDynEn;
        DarkComboBox _cmbDynMode;
        NumericUpDown _numDynThresh;
        CurveCanvas _curveCanvas;
        Button _btnCurveFlat;

        // Page 2: V4 传感器 & Frame Sync
        CardPanel _cardTel, _cardDbg;
        Label _lblSensorMode, _lblSensorRegs, _lblHookNotice, _lblFsPersist, _lbl16kPersist;
        Label _lblDzVal, _lblLandVal;
        Button _btnToggleDev;
        bool _showDevRegs = false;
        readonly QuickPresetCard[] _presetBtns = new QuickPresetCard[4];
        bool _presetBusy = false;
        ToggleSwitch _tglFrameSync, _tglOc16k;
        readonly Button[] _fpsBtns = new Button[5];
        Label _lblFpsCompare, _lblFpsHint;
        byte _selectedFpsMode = 0;
        SmoothSlider _sldDeadzone, _sldLanding;
        CheckBox _chkDisableRest, _chkAngleSnap, _chkDownshift;
        Button _btnRestoreSensor;
        NumericUpDown _numDbgBank, _numDbgReg, _numDbgVal;
        CheckBox _chkDbgUnlockWrite;
        Button _btnDbgRead, _btnDbgWrite;
        Label _lblDbgOut;

        class SliderMarker
        {
            public int Value;
            public string Label;
            public Color Color;
            public SliderMarker(int value, string label, Color color)
            {
                Value = value; Label = label; Color = color;
            }
        }

        // 自绘双缓冲顺滑滑轨（支持缓动动画、悬停/拖动发光气泡、下方参考刻度点击吸附）
        class SmoothSlider : Control
        {
            int _min = 0, _max = 100, _value = 0;
            float _visualVal = 0f;
            bool _dragging = false, _hover = false;
            Timer _anim;

            public Color Accent = Color.FromArgb(0, 230, 118);
            public Color TrackBg = Color.FromArgb(46, 54, 66);
            public List<SliderMarker> Markers = new List<SliderMarker>();
            public Func<int, string> FormatBubble;
            public bool Compact = false;
            public event EventHandler ValueChanged;

            public int Minimum
            {
                get { return _min; }
                set { _min = value; if (_value < _min) { _value = _min; _visualVal = _min; } Invalidate(); }
            }
            public int Maximum
            {
                get { return _max; }
                set { _max = value; if (_value > _max) { _value = _max; _visualVal = _max; } Invalidate(); }
            }
            public int Value
            {
                get { return _value; }
                set
                {
                    int nv = Math.Max(_min, Math.Min(_max, value));
                    if (nv != _value)
                    {
                        _value = nv;
                        if (_dragging || !IsHandleCreated) _visualVal = _value;
                        else StartAnim();
                        Invalidate();
                        if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                    }
                    else
                    {
                        if (!IsHandleCreated) _visualVal = _value;
                    }
                }
            }

            public void SetValueImmediate(int value)
            {
                _value = Math.Max(_min, Math.Min(_max, value));
                _visualVal = _value;
                Invalidate();
            }

            public SmoothSlider()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                         ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
                _anim = new Timer { Interval = 16 };
                _anim.Tick += (s, e) => {
                    float diff = _value - _visualVal;
                    if (Math.Abs(diff) < 0.08f)
                    {
                        _visualVal = _value;
                        _anim.Stop();
                    }
                    else
                    {
                        _visualVal += diff * 0.34f;
                    }
                    Invalidate();
                };
            }

            void StartAnim()
            {
                if (IsHandleCreated && !_anim.Enabled) _anim.Start();
            }

            int PadX { get { return 14; } }
            int TrackY { get { return Compact ? Height / 2 : (Height / 2 - 4); } }

            int XToValue(int x)
            {
                int w = Math.Max(1, Width - PadX * 2);
                float t = (x - PadX) / (float)w;
                if (t < 0f) t = 0f;
                if (t > 1f) t = 1f;
                return _min + (int)Math.Round(t * (_max - _min));
            }

            float ValToX(float v)
            {
                int span = Math.Max(1, _max - _min);
                float t = (v - _min) / (float)span;
                return PadX + t * (Width - PadX * 2);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (!Enabled || e.Button != MouseButtons.Left) return;
                _dragging = true;
                Capture = true;
                Value = XToValue(e.X);
                Invalidate();
                base.OnMouseDown(e);
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (_dragging && Enabled)
                {
                    Value = XToValue(e.X);
                }
                base.OnMouseMove(e);
            }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                if (_dragging)
                {
                    _dragging = false;
                    Capture = false;
                    Invalidate();
                }
                base.OnMouseUp(e);
            }

            static GraphicsPath PillPath(float x, float y, float w, float h, float r)
            {
                var gp = new GraphicsPath();
                if (w < 2f * r) r = w / 2f;
                if (h < 2f * r) r = h / 2f;
                if (r <= 0.1f) { gp.AddRectangle(new RectangleF(x, y, w, h)); return gp; }
                gp.AddArc(x, y, r * 2, r * 2, 180, 90);
                gp.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
                gp.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
                gp.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
                gp.CloseFigure();
                return gp;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color bg = (Parent is CardPanel) ? ((CardPanel)Parent).CardBack : Color.FromArgb(25, 30, 36);
                g.Clear(bg);

                int ty = TrackY;
                int th = Compact ? 6 : 7;
                int tw = Math.Max(4, Width - PadX * 2);
                Color activeCol = Enabled ? Accent : Color.FromArgb(80, 92, 86);

                // 底轨
                using (var gp = PillPath(PadX, ty - th / 2f, tw, th, th / 2f))
                using (var br = new SolidBrush(TrackBg))
                    g.FillPath(br, gp);

                // 填充高亮轨
                float kx = ValToX(_visualVal);
                float fw = Math.Max(th, kx - PadX);
                using (var gp = PillPath(PadX, ty - th / 2f, Math.Min(tw, fw), th, th / 2f))
                using (var br = new SolidBrush(activeCol))
                    g.FillPath(br, gp);

                // 刻度点与下方文字标注
                if (!Compact && Markers.Count > 0)
                {
                    using (var mf = new Font("Microsoft YaHei UI", 7.4f))
                    {
                        for (int i = 0; i < Markers.Count; i++)
                        {
                            var mk = Markers[i];
                            float mx = ValToX(mk.Value);
                            Color mc = Enabled ? mk.Color : Color.FromArgb(88, 96, 92);
                            using (var pb = new SolidBrush(mc))
                                g.FillEllipse(pb, mx - 2.5f, ty + th / 2f + 2f, 5f, 5f);
                            if (!string.IsNullOrEmpty(mk.Label))
                            {
                                SizeF sz = g.MeasureString(mk.Label, mf);
                                float lx = mx - sz.Width / 2f;
                                if (lx < 0f) lx = 0f;
                                if (lx + sz.Width > Width) lx = Width - sz.Width;
                                using (var tb = new SolidBrush(Color.FromArgb(Enabled ? 195 : 100, mc)))
                                    g.DrawString(mk.Label, mf, tb, lx, ty + th / 2f + 8f);
                            }
                        }
                    }
                }

                // 拖动/悬停微发光外环
                float kr = _dragging ? 8.5f : (_hover ? 7.8f : 7.0f);
                if (Compact) kr -= 1.0f;
                if (Enabled && (_hover || _dragging))
                {
                    using (var gb = new SolidBrush(Color.FromArgb(_dragging ? 75 : 42, activeCol)))
                        g.FillEllipse(gb, kx - kr - 5f, ty - kr - 5f, (kr + 5f) * 2f, (kr + 5f) * 2f);
                }

                // 滑块圆钮
                using (var kb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(145, 152, 148)))
                    g.FillEllipse(kb, kx - kr, ty - kr, kr * 2f, kr * 2f);
                using (var kp = new Pen(activeCol, 2f))
                    g.DrawEllipse(kp, kx - kr, ty - kr, kr * 2f, kr * 2f);

                // 拖动或悬停时上方跟随提示气泡
                if (!Compact && Enabled && (_dragging || _hover) && FormatBubble != null)
                {
                    string tip = FormatBubble(_value);
                    using (var tf = new Font("Microsoft YaHei UI", 7.6f, FontStyle.Bold))
                    {
                        SizeF sz = g.MeasureString(tip, tf);
                        float bw = sz.Width + 12f, bh = sz.Height + 2f;
                        float bx = kx - bw / 2f;
                        if (bx < 1f) bx = 1f;
                        if (bx + bw > Width - 1f) bx = Width - 1f - bw;
                        float by = Math.Max(0f, ty - kr - bh - 4f);
                        using (var gp = PillPath(bx, by, bw, bh, 5f))
                        using (var bb = new SolidBrush(Color.FromArgb(14, 20, 17)))
                        using (var bp = new Pen(activeCol, 1.2f))
                        {
                            g.FillPath(bb, gp);
                            g.DrawPath(bp, gp);
                        }
                        using (var tb = new SolidBrush(Color.White))
                            g.DrawString(tip, tf, tb, bx + 6f, by + 1f);
                    }
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
                base.Dispose(disposing);
            }
        }

        // 自绘双缓冲现代圆角开关（ToggleSwitch）
        class ToggleSwitch : Control
        {
            bool _checked = false, _hover = false;
            float _pos = 0f;
            Timer _anim;
            public Color OnColor = Color.FromArgb(0, 230, 118);
            public Color OffColor = Color.FromArgb(52, 60, 72);
            public event EventHandler CheckedChanged;

            public bool Checked
            {
                get { return _checked; }
                set
                {
                    if (_checked != value)
                    {
                        _checked = value;
                        if (IsHandleCreated && !_anim.Enabled) _anim.Start();
                        else _pos = _checked ? 1f : 0f;
                        Invalidate();
                        if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                    }
                }
            }

            public void SetCheckedSilent(bool value)
            {
                _checked = value;
                _pos = _checked ? 1f : 0f;
                Invalidate();
            }

            public ToggleSwitch()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Size = new Size(46, 24);
                Cursor = Cursors.Hand;
                _anim = new Timer { Interval = 16 };
                _anim.Tick += (s, e) => {
                    float target = _checked ? 1f : 0f;
                    float diff = target - _pos;
                    if (Math.Abs(diff) < 0.03f) { _pos = target; _anim.Stop(); }
                    else _pos += diff * 0.35f;
                    Invalidate();
                };
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnClick(EventArgs e)
            {
                if (!Enabled) return;
                Checked = !Checked;
                base.OnClick(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color bg = (Parent is CardPanel) ? ((CardPanel)Parent).CardBack : Color.FromArgb(25, 30, 36);
                g.Clear(bg);

                int h = Height - 2, w = Width - 2;
                Color cOff = Enabled ? OffColor : Color.FromArgb(40, 44, 42);
                Color cOn = Enabled ? OnColor : Color.FromArgb(56, 86, 52);
                int r = (int)(cOff.R + (cOn.R - cOff.R) * _pos);
                int gr = (int)(cOff.G + (cOn.G - cOff.G) * _pos);
                int b = (int)(cOff.B + (cOn.B - cOff.B) * _pos);

                using (var gp = new GraphicsPath())
                {
                    gp.AddArc(1, 1, h, h, 90, 180);
                    gp.AddArc(1 + w - h, 1, h, h, 270, 180);
                    gp.CloseFigure();
                    using (var br = new SolidBrush(Color.FromArgb(r, gr, b)))
                        g.FillPath(br, gp);
                    if (_hover && Enabled)
                    {
                        using (var pen = new Pen(Color.FromArgb(120, Color.White), 1f))
                            g.DrawPath(pen, gp);
                    }
                }
                float kd = h - 6f;
                float kx = 4f + _pos * (w - h);
                using (var kb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(145, 150, 148)))
                    g.FillEllipse(kb, kx, 4f, kd, kd);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
                base.Dispose(disposing);
            }
        }

        class QuickPresetCard : Control
        {
            public string TitleText, SubText, BadgeText, ActiveTagText;
            public Color Accent = Color.FromArgb(68, 214, 44);
            public bool IsActive;
            bool _hover;

            public QuickPresetCard()
            {
                DoubleBuffered = true;
                Cursor = Cursors.Hand;
                MouseEnter += (s, e) => { _hover = true; Invalidate(); };
                MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(24, 29, 36));

                Color bg = !Enabled ? Color.FromArgb(20, 24, 30) :
                           (IsActive ? Color.FromArgb(24, 39, 44) :
                           (_hover ? Color.FromArgb(30, 37, 46) : Color.FromArgb(19, 24, 31)));
                Color bd = !Enabled ? Color.FromArgb(38, 44, 52) :
                           (IsActive ? Accent : (_hover ? Color.FromArgb(80, 96, 114) : Color.FromArgb(46, 56, 68)));

                var r = new Rectangle(1, 1, Width - 3, Height - 3);
                using (var br = new SolidBrush(bg)) g.FillRectangle(br, r);
                using (var pen = new Pen(bd, IsActive ? 1.8f : 1f)) g.DrawRectangle(pen, r);

                // Top accent bar
                using (var br = new SolidBrush(Enabled ? (IsActive ? Accent : Color.FromArgb(95, Accent)) : Color.FromArgb(52, 60, 70)))
                    g.FillRectangle(br, 2, 2, Width - 4, 3);

                string tag = IsActive ? (ActiveTagText ?? "生效中") : BadgeText;
                using (var fTag = new Font("Microsoft YaHei UI", 7.4f, FontStyle.Bold))
                {
                    Size sz = TextRenderer.MeasureText(tag, fTag);
                    var pr = new Rectangle(Width - sz.Width - 10, 8, sz.Width + 4, 17);
                    using (var br = new SolidBrush(Enabled ? (IsActive ? Accent : Color.FromArgb(36, Accent)) : Color.FromArgb(34, 40, 48)))
                        g.FillRectangle(br, pr);
                    TextRenderer.DrawText(g, tag, fTag, pr,
                        Enabled ? (IsActive ? Color.FromArgb(10, 14, 18) : Accent) : Color.FromArgb(100, 110, 122),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                using (var fTitle = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, TitleText, fTitle, new Rectangle(8, 8, Width - 58, 20),
                        Enabled ? Color.FromArgb(241, 245, 249) : Color.FromArgb(110, 120, 132),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                using (var fSub = new Font("Microsoft YaHei UI", 7.9f))
                {
                    TextRenderer.DrawText(g, SubText, fSub, new Rectangle(8, 31, Width - 14, 30),
                        Enabled ? (IsActive ? Accent : Color.FromArgb(164, 178, 196)) : Color.FromArgb(88, 96, 108),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                }
            }
        }

        // Page 3: 8K 帧率实测与按键
        CheckBox _chkRawMeasure;
        Button _btnRawReset;
        Label _lblRawStats;
        TimingGraph _timingGraph;
        ListView _lvButtons;
        System.Windows.Forms.Timer _rawUiTimer;
        long _lastQpc = 0;
        readonly List<double> _recentIntervalsUs = new List<double>();
        double _peakHz = 0;
        int _totalPackets = 0;

        // Page 4: 固件与更新中心
        Label _lblFwCurBig, _lblFwDongle, _lblFwConnHint, _lblFwCheckResult, _lblFwSha;
        TextBox _txtManifestUrl;
        Button _btnCheckUpdate, _btnOpenOfficial, _btnDoUpdate, _btnDoRollback;
        DarkComboBox _cmbReleases;
        TextBox _txtChangelog;
        FirmwareManifest _manifest;

        // Raw Input Win32 Interop
        const int WM_INPUT = 0x00FF;
        const int RID_INPUT = 0x10000003;

        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUTHEADER { public uint Type, Size; public IntPtr Device, wParam; }
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devs, uint num, uint size);
        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

        public MainForm(bool previewMode, bool startChinese)
        {
            _previewMode = previewMode;
            _zh = startChinese;
            Text = "ViperConfig 4 · Razer Viper V4 Pro";
            try { var ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if (ic != null) Icon = ic; } catch { }
            Size = new Size(1100, 760);
            MinimumSize = new Size(1060, 720);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = C_BG;
            ForeColor = C_TEXT;
            Font = new Font("Microsoft YaHei UI", 9.2f);
            DoubleBuffered = true;
            KeyPreview = true;
            KeyDown += (s, e) => {
                if (e.Control && e.KeyCode == Keys.Z) { PerformUndo(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.Y) { PerformRedo(); e.Handled = true; }
            };

            BuildLayout();
            ApplyLanguage();

            _rawUiTimer = new System.Windows.Forms.Timer { Interval = 120 };
            _rawUiTimer.Tick += (s, e) => RefreshTimingUi();
            _rawUiTimer.Start();

            Shown += (s, e) => {
                if (_previewMode) LoadPreviewData();
                else RefreshDevices(true);
            };
        }

        void BuildLayout()
        {
            // 注意 WinForms Dock 优先级：后添加或 BringToFront 的 Fill 在最后，先停靠的 Top/Bottom 占全宽！
            // 因此先添加 contentHost(Fill) -> sideBar(Left) -> botBar(Bottom) -> topBar(Top)（逆序：最外层最后加）

            // === 1. 主内容区 (Fill) ===
            var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = C_BG, Padding = new Padding(18, 16, 18, 12) };
            for (int i = 0; i < 5; i++)
            {
                _pages[i] = new Panel { Dock = DockStyle.Fill, BackColor = C_BG, AutoScroll = true, Visible = (i == 0) };
                contentHost.Controls.Add(_pages[i]);
            }

            // === 2. 左侧导航栏 (Left, 186px) ===
            var sideBar = new Panel { Dock = DockStyle.Left, Width = 186, BackColor = C_SIDE, Padding = new Padding(10, 14, 10, 12) };
            sideBar.Paint += (s, e) => {
                using (var p = new Pen(Color.FromArgb(36, 44, 54)))
                    e.Graphics.DrawLine(p, sideBar.Width - 1, 0, sideBar.Width - 1, sideBar.Height);
            };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                int visualIdx = (i > 2) ? (i - 1) : i;
                var b = new Button
                {
                    Location = new Point(10, 14 + visualIdx * 48),
                    Size = new Size(164, 40),
                    Visible = (i != 2),
                    FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(12, 0, 0, 0),
                    Font = new Font("Microsoft YaHei UI", 9.4f),
                    UseMnemonic = false,
                    Cursor = Cursors.Hand
                };
                b.FlatAppearance.BorderSize = 0;
                b.Click += (s, e) => SwitchTab(idx);
                _navBtns[i] = b;
                sideBar.Controls.Add(b);
            }
            _btnSponsor = new Button
            {
                Location = new Point(10, 224),
                Size = new Size(164, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(40, 22, 34),
                ForeColor = Color.FromArgb(244, 114, 182),
                Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Text = L("♡  赞助支持", "♡  Sponsor")
            };
            _btnSponsor.FlatAppearance.BorderColor = Color.FromArgb(190, 68, 128);
            _btnSponsor.FlatAppearance.BorderSize = 1;
            _btnSponsor.Click += (s, e) => ShowSponsorDialog();
            sideBar.Controls.Add(_btnSponsor);

            _lblSideTip = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 112,
                ForeColor = Color.FromArgb(106, 120, 136),
                Font = new Font("Microsoft YaHei UI", 8f),
                Text = L("安全原则：\n• 已禁用选项滚轮防误触\n• 仅修改已验证寄存器\n• 写入后自动读回校验\n• 支持一键恢复原厂基线",
                         "Safety Rules:\n• Wheel-guard enabled\n• Verified registers only\n• Auto read-back verify\n• 1-click stock baseline")
            };
            sideBar.Controls.Add(_lblSideTip);

            // === 3. 底部状态栏 (Bottom, 全宽；按钮 Dock=Right 与状态文本 Dock=Fill 物理隔离永不重叠) ===
            var botBar = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = C_SIDE };
            botBar.Paint += (s, e) => {
                using (var p = new Pen(Color.FromArgb(36, 44, 54)))
                    e.Graphics.DrawLine(p, 0, 0, botBar.Width, 0);
            };
            var applyWrap = new Panel { Dock = DockStyle.Right, Width = 382, Padding = new Padding(8, 10, 16, 10), BackColor = Color.Transparent };
            _btnUndo = MakeMiniBtn("↩ 撤销", new Point(6, 11), 84);
            _btnUndo.Height = 34; _btnUndo.Enabled = false;
            _btnUndo.Click += (s, e) => PerformUndo();

            _btnRedo = MakeMiniBtn("↪ 重做", new Point(96, 11), 84);
            _btnRedo.Height = 34; _btnRedo.Enabled = false;
            _btnRedo.Click += (s, e) => PerformRedo();

            _btnApply = new Button
            {
                Text = "应用当前页修改",
                Location = new Point(188, 11),
                Size = new Size(176, 34),
                BackColor = C_ACCENT,
                ForeColor = Color.FromArgb(10, 18, 14),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnApply.FlatAppearance.BorderSize = 0;
            _btnApply.Click += (s, e) => ApplyCurrentPage();
            applyWrap.Controls.AddRange(new Control[] { _btnUndo, _btnRedo, _btnApply });

            _lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 0, 10, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                ForeColor = C_MUTED,
                Font = new Font("Microsoft YaHei UI", 9f)
            };
            botBar.Controls.Add(_lblStatus);
            botBar.Controls.Add(applyWrap);

            // === 4. 全宽顶部栏 (Top, 64px，绝不被侧边栏挤压裁切) ===
            var topBar = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = C_SIDE };
            topBar.Paint += (s, e) => {
                using (var p = new Pen(Color.FromArgb(36, 44, 54)))
                {
                    e.Graphics.DrawLine(p, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
                    e.Graphics.DrawLine(p, 185, 10, 185, topBar.Height - 10);
                }
            };

            Image avatarImg = null;
            try
            {
                using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("ViperConfig4.app_icon.png"))
                    if (s != null) avatarImg = Image.FromStream(s);
            }
            catch { }
            if (avatarImg != null)
            {
                var pbLogo = new PictureBox
                {
                    Image = avatarImg,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Location = new Point(12, 13),
                    Size = new Size(38, 38),
                    BackColor = Color.Transparent
                };
                topBar.Controls.Add(pbLogo);
            }
            var lblBrand = new Label { Text = "VIPER CONFIG 4", Font = new Font("Segoe UI", 10.2f, FontStyle.Bold), ForeColor = C_ACCENT, AutoSize = true, Location = new Point(avatarImg != null ? 56 : 16, 13) };
            var lblSub   = new Label { Text = "Viper V4 Pro · Gen-3", Font = new Font("Segoe UI", 7.8f), ForeColor = C_MUTED, AutoSize = true, Location = new Point(avatarImg != null ? 57 : 18, 36) };

            _cmbDevices = new DarkComboBox { Location = new Point(202, 17), Width = 290 };
            _cmbDevices.SelectedIndexChanged += (s, e) => { if (!_loadingUi && !_previewMode) ConnectSelectedDevice(); };

            // 状态徽章紧跟设备选择框
            _lblFwBadge   = MakeBadge("FW -",   new Point(502, 19), Color.FromArgb(35, 43, 54), C_TEXT);
            _lblHookBadge = MakeBadge("HOOK -", new Point(596, 19), Color.FromArgb(35, 43, 54), C_MUTED);
            _lblBatBadge  = MakeBadge("BAT -",  new Point(734, 19), Color.FromArgb(35, 43, 54), C_TEXT);

            // 右侧操作按钮区（右对齐锚定，绝不溢出）
            var rightTools = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 248,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 16, 14, 0),
                BackColor = Color.Transparent
            };
            _btnRefresh = MakeMiniBtn("刷新", Point.Empty, 56); _btnRefresh.Margin = new Padding(0, 0, 6, 0);
            _btnImport  = MakeMiniBtn("导入", Point.Empty, 56); _btnImport.Margin  = new Padding(0, 0, 6, 0);
            _btnExport  = MakeMiniBtn("导出", Point.Empty, 56); _btnExport.Margin  = new Padding(0, 0, 6, 0);
            _btnLang    = MakeMiniBtn("EN",   Point.Empty, 44); _btnLang.Margin    = new Padding(0, 0, 0, 0);
            _btnRefresh.Click += (s, e) => { if (_previewMode) LoadPreviewData(); else RefreshDevices(false); };
            _btnImport.Click  += (s, e) => ImportProfile();
            _btnExport.Click  += (s, e) => ExportProfile();
            _btnLang.Click    += (s, e) => { _zh = !_zh; RebuildAllPagesForLanguage(); };
            rightTools.Controls.AddRange(new Control[] { _btnRefresh, _btnImport, _btnExport, _btnLang });

            topBar.Controls.AddRange(new Control[] { lblBrand, lblSub, _cmbDevices, _lblFwBadge, _lblHookBadge, _lblBatBadge, rightTools });

            // 按 Dock Z-Order 从内到外添加：Fill 先加，Left 次之，Bottom & Top 最后加（占满全宽）
            Controls.Add(contentHost);
            Controls.Add(sideBar);
            Controls.Add(botBar);
            Controls.Add(topBar);

            BuildPagePerformance(_pages[0]);
            BuildPageDynamic(_pages[1]);
            BuildPageSensor(_pages[0]);
            BuildPageLab(_pages[3]);
            BuildPageFirmware(_pages[4]);
            SwitchTab(0);
        }

        const int CARD_W = 852;

        void BuildPagePerformance(Panel p)
        {
            p.AutoScroll = true;

            // Card 1: 频率与手感中枢（USB 轮询率 + 传感器内部 FPS + 4 档一键预设 紧挨三行，一页调完）
            var cRate = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(CARD_W, 240),
                CardTitle = L("频率与手感中枢（轮询率 · 传感器 FPS · 4 档预设）", "Frequency & Feel Hub (Polling · Sensor FPS · Presets)"),
                CardSubtitle = ""
            };
            _lblFpsCompare = new Label { Location = new Point(CARD_W - 336, 13), Size = new Size(320, 20), ForeColor = Color.FromArgb(56, 189, 248), Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight, Text = "" };
            cRate.Controls.Add(_lblFpsCompare);

            // 第 1 行：USB 轮询率
            cRate.Controls.Add(new Label { Text = L("USB 回报率", "USB Polling"), Location = new Point(16, 46), Size = new Size(86, 20), ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 8.3f, FontStyle.Bold) });
            int rLeft = 104, rGap = 6, rOcW = 94;
            int rNormW = (CARD_W - rLeft - 16 - rOcW - rGap * 7) / 7;
            for (int i = 0; i < _rateVals.Length; i++)
            {
                int hz = _rateVals[i];
                bool isOc = (hz == 16000);
                var b = new Button
                {
                    Text = isOc ? L("超频 16K", "OC 16K") : (hz >= 1000 ? (hz / 1000) + "K Hz" : hz + " Hz"),
                    Location = new Point(rLeft + i * (rNormW + rGap), 39),
                    Size = new Size(isOc ? rOcW : rNormW, 32),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font(isOc ? "Microsoft YaHei UI" : "Segoe UI", 8.8f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                b.Click += (s, e) => { _selectedRate = hz; HighlightRateButtons(); };
                _rateBtns[i] = b;
                cRate.Controls.Add(b);
            }

            // 第 2 行：传感器内部帧率 (FPS) — 始终高亮当前实时具体数值
            cRate.Controls.Add(new Label { Text = L("传感器 FPS", "Sensor FPS"), Location = new Point(16, 86), Size = new Size(86, 20), ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 8.3f, FontStyle.Bold) });
            string[] fpsTitles = {
                L("恢复跟随", "Auto"),
                "2000 FPS (500µs)",
                "4000 FPS (250µs)",
                "8000 FPS (125µs)",
                "16000 FPS (62.5µs)"
            };
            int autoW = 94, gapF = 6;
            int fbW = (CARD_W - rLeft - 16 - autoW - gapF * 4) / 4;
            int[] order = new int[] { 1, 2, 3, 4, 0 };
            for (int pos = 0; pos < 5; pos++)
            {
                byte fm = (byte)order[pos];
                int bw = (fm == 0) ? autoW : fbW;
                int bx = rLeft + pos * (fbW + gapF);
                var b = MakeMiniBtn(fpsTitles[fm], new Point(bx, 79), bw);
                b.Height = 32;
                b.Font = new Font("Microsoft YaHei UI", fm == 0 ? 8.1f : 8.5f, FontStyle.Bold);
                b.Enabled = false;
                b.Click += (s, e) => OnSensorFpsClick(fm);
                _fpsBtns[fm] = b;
                cRate.Controls.Add(b);
            }

            _lblFpsHint = new Label { Location = new Point(104, 115), Size = new Size(CARD_W - 120, 15), ForeColor = Color.FromArgb(132, 148, 168), Font = new Font("Microsoft YaHei UI", 7.6f), Text = L("选好回报率点右下角「应用」；传感器 FPS 与下方预设点完即刻生效并写入板载。", "Click Apply after picking polling rate; Sensor FPS & presets apply immediately.") };
            cRate.Controls.Add(_lblFpsHint);

            // 分隔细线
            cRate.Controls.Add(new Panel { Location = new Point(16, 136), Size = new Size(CARD_W - 32, 1), BackColor = Color.FromArgb(42, 50, 60) });

            // 第 3 行：4 档一键手感预设（点击即刻生效）
            cRate.Controls.Add(new Label { Text = L("手感预设", "Presets"), Location = new Point(16, 144), AutoSize = true, ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold) });
            cRate.Controls.Add(new Label { Text = L("v1.07.00+ 全部 4 档断电重启自动记住 · 支持 Ctrl+Z 撤销", "v1.07.00+ persists all 4 modes · Ctrl+Z Undo"), Location = new Point(82, 145), AutoSize = true, ForeColor = Color.FromArgb(118, 134, 152), Font = new Font("Microsoft YaHei UI", 7.6f) });
            string[] pTitles = {
                L("① 原厂默认", "① Stock 8K"),
                L("② 8K 极脆跟手", "② 8K Crisp"),
                L("③ 16K 高频跟手", "③ 16K Sync"),
                L("④ 自由高响应", "④ Free Async")
            };
            string[] pBadges = { L("默认", "Stock"), L("推荐", "Best"), L("进阶", "Pro"), L("类 V3", "V3 Feel") };
            string[] pSubs   = {
                L("官方出厂手感，较稳偏柔\n适合日常使用或做基准对比", "Factory default smooth feel\nStable baseline comparison"),
                L("保留帧同步，去除粘滞感\n起手干脆稳准 · 竞技首选", "8K Frame Sync, zero lag feel\nSnappy · Competitive pick"),
                L("高频帧同步，微调更敏锐\n适合高刷屏长跟枪与快定位", "High-freq sync, sharp micro-aim\nGreat for high-Hz tracking"),
                L("关闭帧同步，还原 V3 冲劲\n急停甩枪更直接 · 随时切回", "Frame Sync OFF, raw V3 punch\nAuto-retrains on exit (00E6)")
            };
            Color[] pCols = {
                Color.FromArgb(148, 163, 184),
                Color.FromArgb(68, 214, 44),
                Color.FromArgb(56, 189, 248),
                Color.FromArgb(251, 146, 60)
            };
            int btnW = (CARD_W - 32 - 30) / 4, gap = 10;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var card = new QuickPresetCard
                {
                    Location = new Point(16 + i * (btnW + gap), 165),
                    Size = new Size(btnW, 62),
                    TitleText = pTitles[i],
                    BadgeText = pBadges[i],
                    ActiveTagText = L("生效中", "ACTIVE"),
                    SubText = pSubs[i],
                    Accent = pCols[i],
                    Enabled = false
                };
                card.Click += (s, e) => ApplyQuickPresetClick(idx);
                _presetBtns[i] = card;
                cRate.Controls.Add(card);
            }
            p.Controls.Add(cRate);

            // Card 2: DPI 档位（放在传感器精调卡片下方）
            var cDpi = new CardPanel { Location = new Point(0, 614), Size = new Size(482, 260), CardTitle = L("板载 DPI 档位", "Onboard DPI Stages"), CardSubtitle = L("100 – 50,000 DPI (步进 50)", "100 – 50,000 DPI (step 50)") };
            _chkSplitXY = new CheckBox { Text = L("独立设置 X / Y", "Split X / Y DPI"), Location = new Point(16, 44), AutoSize = true, ForeColor = C_MUTED };
            _chkSplitXY.CheckedChanged += (s, e) => UpdateDpiSplitUi();
            _btnAddStage = MakeMiniBtn(L("+ 增加档位", "+ Add Stage"), new Point(272, 40), 96);
            _btnDelStage = MakeMiniBtn(L("- 删除末档", "- Remove"), new Point(374, 40), 92);
            _btnAddStage.Click += (s, e) => { if (_stageCount < 5) { _stageCount++; UpdateDpiRowsVisible(); } };
            _btnDelStage.Click += (s, e) => { if (_stageCount > 1) { _stageCount--; UpdateDpiRowsVisible(); } };
            cDpi.Controls.AddRange(new Control[] { _chkSplitXY, _btnAddStage, _btnDelStage });

            int[] defDpi = new[] { 400, 800, 1600, 3200, 6400 };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var row = new Panel { Location = new Point(14, 74 + i * 35), Size = new Size(452, 31), BackColor = Color.FromArgb(30, 36, 44) };
                var rad = new RadioButton { Text = L("档位 ", "Stage ") + (i + 1), Location = new Point(10, 6), Width = 78, ForeColor = C_TEXT, Checked = (i == 0) };
                rad.CheckedChanged += (s, e) => {
                    if (rad.Checked) for (int j = 0; j < 5; j++) if (j != idx) _dpiRadios[j].Checked = false;
                };
                var lx = new Label { Text = "X:", Location = new Point(102, 7), AutoSize = true, ForeColor = C_MUTED };
                var nx = MakeNum(100, 50000, defDpi[i], 50, new Point(126, 4), 104);
                var ly = new Label { Text = "Y:", Location = new Point(256, 7), AutoSize = true, ForeColor = C_MUTED };
                var ny = MakeNum(100, 50000, defDpi[i], 50, new Point(280, 4), 104);
                nx.ValueChanged += (s, e) => { if (!_loadingUi && !_chkSplitXY.Checked) ny.Value = nx.Value; };
                row.Controls.AddRange(new Control[] { rad, lx, nx, ly, ny });
                _dpiRadios[i] = rad; _dpiX[i] = nx; _dpiY[i] = ny; _dpiRows[i] = row;
                cDpi.Controls.Add(row);
            }
            p.Controls.Add(cDpi);

            // Card 3: 工作高度 LOD（抬起落地顺滑滑轨）
            var cLod = new CardPanel { Location = new Point(494, 614), Size = new Size(CARD_W - 494, 148), CardTitle = L("抬起落地高度 (LOD)", "Lift-Off & Landing (LOD)"), CardSubtitle = L("26 级非对称", "26-level") };
            _radLodSym  = new RadioButton { Text = L("对称预设", "Symmetric"), Location = new Point(16, 48), AutoSize = true, ForeColor = C_TEXT };
            _radLodAsym = new RadioButton { Text = L("非对称精调", "Asymmetric"), Location = new Point(124, 48), AutoSize = true, ForeColor = C_TEXT, Checked = true };
            _cmbLodPreset = new DarkComboBox { Location = new Point(16, 86), Width = 200 };
            _cmbLodPreset.Items.AddRange(new object[] { L("低 (约 1 mm · 极低断开)", "Low (~1 mm)"), L("中 (约 2 mm · 均衡)", "Medium (~2 mm)"), L("高 (约 3 mm · 兼容粗垫)", "High (~3 mm)") });
            _cmbLodPreset.SelectedIndex = 1;
            var lLift = new Label { Text = L("抬升断开", "Lift-Off"), Location = new Point(16, 82), Size = new Size(64, 20), ForeColor = C_MUTED };
            _sldLodLift = new SmoothSlider { Location = new Point(82, 76), Size = new Size(168, 30), Minimum = 2, Maximum = 26, Compact = true, Accent = C_ACCENT };
            _sldLodLift.SetValueImmediate(11);
            _lblLodLiftVal = new Label { Text = "11", Location = new Point(254, 82), Size = new Size(96, 20), ForeColor = C_ACCENT, Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold) };
            var lLand = new Label { Text = L("落回恢复", "Landing"), Location = new Point(16, 118), Size = new Size(64, 20), ForeColor = C_MUTED };
            _sldLodLand = new SmoothSlider { Location = new Point(82, 112), Size = new Size(168, 30), Minimum = 1, Maximum = 25, Compact = true, Accent = Color.FromArgb(56, 189, 248) };
            _sldLodLand.SetValueImmediate(3);
            _lblLodLandVal = new Label { Text = "3", Location = new Point(254, 118), Size = new Size(96, 20), ForeColor = Color.FromArgb(56, 189, 248), Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold) };
            Action updateLodLabels = () => {
                _lblLodLiftVal.Text = string.Format(L("{0} 级 (≈{1:0.0}mm)", "Lv.{0} (~{1:0.0}mm)"), _sldLodLift.Value, 0.8 + (_sldLodLift.Value - 1) * 0.088);
                _lblLodLandVal.Text = string.Format(L("{0} 级 (≈{1:0.0}mm)", "Lv.{0} (~{1:0.0}mm)"), _sldLodLand.Value, 0.8 + (_sldLodLand.Value - 1) * 0.088);
            };
            _sldLodLift.ValueChanged += (s, e) => { if (_sldLodLand.Value >= _sldLodLift.Value) _sldLodLand.Value = _sldLodLift.Value - 1; updateLodLabels(); };
            _sldLodLand.ValueChanged += (s, e) => { if (_sldLodLand.Value >= _sldLodLift.Value) _sldLodLift.Value = Math.Min(26, _sldLodLand.Value + 1); updateLodLabels(); };
            updateLodLabels();
            Action syncLodVis = () => {
                bool a = _radLodAsym.Checked;
                _cmbLodPreset.Visible = !a;
                lLift.Visible = _sldLodLift.Visible = _lblLodLiftVal.Visible = lLand.Visible = _sldLodLand.Visible = _lblLodLandVal.Visible = a;
            };
            _radLodSym.CheckedChanged += (s, e) => syncLodVis();
            _radLodAsym.CheckedChanged += (s, e) => syncLodVis();
            syncLodVis();
            cLod.Controls.AddRange(new Control[] { _radLodSym, _radLodAsym, _cmbLodPreset, lLift, _sldLodLift, _lblLodLiftVal, lLand, _sldLodLand, _lblLodLandVal });
            p.Controls.Add(cLod);

            // Card 4: 休眠与低电量
            var cPwr = new CardPanel { Location = new Point(494, 772), Size = new Size(CARD_W - 494, 102), CardTitle = L("休眠与低电量", "Power"), CardSubtitle = L("板载省电", "Sleep & Bat") };
            cPwr.Controls.Add(new Label { Text = L("自动休眠 (秒):", "Idle Sleep (sec):"), Location = new Point(16, 44), AutoSize = true, ForeColor = C_MUTED });
            _numSleep = MakeNum(0, 65535, 300, 60, new Point(140, 40), 96);
            cPwr.Controls.Add(new Label { Text = L("低电提示 (%):", "Low Battery (%):"), Location = new Point(16, 72), AutoSize = true, ForeColor = C_MUTED });
            _numLowBat = MakeNum(5, 100, 30, 5, new Point(140, 68), 96);
            cPwr.Controls.AddRange(new Control[] { _numSleep, _numLowBat });
            p.Controls.Add(cPwr);

            // Card 5: 无线接收器 3 路独立 LED
            _cardLed = new CardPanel { Location = new Point(0, 884), Size = new Size(CARD_W, 100), CardTitle = L("无线接收器 3 路独立 LED", "Wireless Dongle 3-LED Indicators"), CardSubtitle = L("接无线接收器 (00E6) 时自动激活", "Active on 00E6 dongle"), SubtitleColor = C_WARN };
            string[] ledNames = new[] { L("LED 1（连接状态）", "LED 1 (Connection)"), L("LED 2（电量指示）", "LED 2 (Battery)"), L("LED 3（轮询率指示）", "LED 3 (Polling Rate)") };
            object[] ledOpts = new object[] { L("0 · 关闭", "0 · Off"), L("1 · 连接", "1 · Connection"), L("2 · 电量", "2 · Battery"), L("3 · 轮询率", "3 · Polling Rate"), L("4 · 电量警告", "4 · Low-Bat Alert") };
            for (int i = 0; i < 3; i++)
            {
                _cardLed.Controls.Add(new Label { Text = ledNames[i], Location = new Point(16 + i * 276, 48), AutoSize = true, ForeColor = C_MUTED });
                var cb = new DarkComboBox { Location = new Point(16 + i * 276, 72), Width = 252 };
                cb.Items.AddRange(ledOpts);
                cb.SelectedIndex = 0;
                _cmbLeds[i] = cb;
                _cardLed.Controls.Add(cb);
            }
            p.Controls.Add(_cardLed);
        }

        void BuildPageDynamic(Panel p)
        {
            // Card 1: 角度微调
            var cAng = new CardPanel { Location = new Point(0, 0), Size = new Size(CARD_W, 118), CardTitle = L("传感器角度微调 (Rotation Angle)", "Sensor Rotation Angle"), CardSubtitle = L("原生硬件补偿 · b5:0x77 / 0x78", "Native hardware compensation · b5:0x77 / 0x78") };
            _trkAngle = new TrackBar { Location = new Point(16, 54), Size = new Size(576, 45), Minimum = -44, Maximum = 44, TickFrequency = 4, BackColor = C_CARD };
            _lblAngleVal = new Label { Text = "0°", Location = new Point(608, 56), Size = new Size(80, 34), Font = new Font("Segoe UI", 16f, FontStyle.Bold), ForeColor = C_ACCENT, TextAlign = ContentAlignment.MiddleCenter };
            _btnAngleZero = MakeMiniBtn(L("归零 (0°)", "Reset (0°)"), new Point(706, 58), 126);
            _trkAngle.ValueChanged += (s, e) => _lblAngleVal.Text = (_trkAngle.Value > 0 ? "+" : "") + _trkAngle.Value + "°";
            _btnAngleZero.Click += (s, e) => _trkAngle.Value = 0;
            cAng.Controls.AddRange(new Control[] { _trkAngle, _lblAngleVal, _btnAngleZero });
            p.Controls.Add(cAng);

            // Card 2: 动态灵敏度与自定义曲线
            var cDyn = new CardPanel { Location = new Point(0, 130), Size = new Size(CARD_W, 424), CardTitle = L("动态灵敏度与自定义曲线", "Dynamic Sensitivity & Custom Curve"), CardSubtitle = L("拖拽绿色控制点调整 0.25x – 3.00x 速度倍率", "Drag green nodes to adjust 0.25x – 3.00x multiplier") };
            _chkDynEn = new CheckBox { Text = L("启用动态灵敏度", "Enable Dynamic Sens"), Location = new Point(16, 54), AutoSize = true, ForeColor = C_TEXT, Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold) };
            cDyn.Controls.Add(new Label { Text = L("曲线模式:", "Curve Mode:"), Location = new Point(196, 56), AutoSize = true, ForeColor = C_MUTED });
            _cmbDynMode = new DarkComboBox { Location = new Point(282, 52), Width = 158 };
            _cmbDynMode.Items.AddRange(new object[] { L("0 · 经典 (Classic)", "0 · Classic"), L("1 · 自然 (Natural)", "1 · Natural"), L("2 · 跳跃 (Jump)", "2 · Jump"), L("3 · 自定义 (Custom)", "3 · Custom") });
            _cmbDynMode.SelectedIndex = 3;
            cDyn.Controls.Add(new Label { Text = L("起效阈值 (0-250):", "Threshold (0-250):"), Location = new Point(454, 56), AutoSize = true, ForeColor = C_MUTED });
            _numDynThresh = MakeNum(0, 250, 0, 1, new Point(580, 52), 82);
            _btnCurveFlat = MakeMiniBtn(L("重置 1.00x", "Reset 1.00x"), new Point(718, 50), 116);
            _btnCurveFlat.Click += (s, e) => { for (int i = 0; i < 5; i++) _curveCanvas.Nodes[i] = 1.0f; _curveCanvas.Invalidate(); };

            _curveCanvas = new CurveCanvas { Location = new Point(16, 94), Size = new Size(CARD_W - 32, 312) };
            _cmbDynMode.SelectedIndexChanged += (s, e) => { _curveCanvas.Interactive = (_cmbDynMode.SelectedIndex == 3); _curveCanvas.Invalidate(); };
            cDyn.Controls.AddRange(new Control[] { _chkDynEn, _cmbDynMode, _numDynThresh, _btnCurveFlat, _curveCanvas });
            p.Controls.Add(cDyn);
        }

        void BuildPageSensor(Panel p)
        {
            // 已合并进首页 (_pages[0])：紧贴 Card 1 (频率与手感中枢, y=0..240) 下方
            // Card 2: 帧同步 & 16K 高频独立开关（即切即写 · 重启有效）
            var cSw = new CardPanel { Location = new Point(0, 250), Size = new Size(CARD_W, 88), CardTitle = L("帧同步与 16K 高频开关", "Frame Sync & 16K Switches"), CardSubtitle = "" };
            _lblSensorMode = new Label { Location = new Point(220, 13), Size = new Size(CARD_W - 380, 20), Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold), ForeColor = C_ACCENT, TextAlign = ContentAlignment.MiddleRight, Text = "" };
            _btnToggleDev = MakeMiniBtn(L("高级 / 寄存器 ▾", "Regs ▾"), new Point(CARD_W - 148, 11), 132);
            _btnToggleDev.Height = 24;
            _btnToggleDev.Font = new Font("Microsoft YaHei UI", 7.9f);
            _btnToggleDev.ForeColor = C_MUTED;
            _btnToggleDev.Click += (s, e) => {
                _showDevRegs = !_showDevRegs;
                if (_cardTel != null) _cardTel.Visible = _showDevRegs;
                if (_cardDbg != null) _cardDbg.Visible = _showDevRegs;
                _btnToggleDev.Text = _showDevRegs ? L("收起寄存器 ▴", "Hide Regs ▴") : L("高级 / 寄存器 ▾", "Regs ▾");
            };
            cSw.Controls.AddRange(new Control[] { _lblSensorMode, _btnToggleDev });
            int halfW = (CARD_W - 44) / 2;
            // 左：帧同步开关
            cSw.Controls.Add(new Label { Text = L("帧同步开关 (Frame Sync)", "Frame Sync"), Location = new Point(16, 40), AutoSize = true, ForeColor = C_TEXT, Font = new Font("Microsoft YaHei UI", 9.4f, FontStyle.Bold) });
            cSw.Controls.Add(new Label { Text = L("开 = 稳准锁相 · 关 = 自由异步（类 V3 冲劲，切回自动校准）", "ON = locked & steady · OFF = raw async (auto-retrains)"), Location = new Point(16, 60), Size = new Size(halfW - 60, 16), ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 7.9f) });
            _lblFsPersist = new Label { Text = "", Location = new Point(196, 42), Size = new Size(136, 16), ForeColor = C_ACCENT, Font = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };
            _tglFrameSync = new ToggleSwitch { Location = new Point(halfW - 38, 44), OnColor = C_ACCENT, Enabled = false };
            _tglFrameSync.CheckedChanged += (s, e) => { if (!_loadingUi) OnFrameSyncOr16KToggled(); };
            // 中分隔线
            cSw.Controls.Add(new Panel { Location = new Point(16 + halfW + 6, 40), Size = new Size(1, 34), BackColor = Color.FromArgb(46, 54, 50) });
            // 右：16K 高频开关
            int rx = 16 + halfW + 18;
            cSw.Controls.Add(new Label { Text = L("16K 高频开关 (OC 16K)", "16K High-Freq Sync"), Location = new Point(rx, 40), AutoSize = true, ForeColor = C_TEXT, Font = new Font("Microsoft YaHei UI", 9.4f, FontStyle.Bold) });
            cSw.Controls.Add(new Label { Text = L("8K 下无损开启 16K 分频，微调更敏锐（需开启帧同步）", "Lossless 16K divider at 8K (requires Frame Sync ON)"), Location = new Point(rx, 60), Size = new Size(halfW - 60, 16), ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 7.9f) });
            _lbl16kPersist = new Label { Text = "", Location = new Point(rx + 178, 42), Size = new Size(136, 16), ForeColor = Color.FromArgb(56, 189, 248), Font = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };
            _tglOc16k = new ToggleSwitch { Location = new Point(CARD_W - 62, 44), OnColor = Color.FromArgb(56, 189, 248), Enabled = false };
            _tglOc16k.CheckedChanged += (s, e) => { if (!_loadingUi) OnFrameSyncOr16KToggled(); };
            cSw.Controls.AddRange(new Control[] { _lblFsPersist, _tglFrameSync, _lbl16kPersist, _tglOc16k });
            p.Controls.Add(cSw);

            // Card 3: 死区与落地平滑顺滑滑轨 + 通俗开关（点底部「应用」存入板载）
            var cAdv = new CardPanel { Location = new Point(0, 348), Size = new Size(CARD_W, 256), CardTitle = L("手感精细调校（板载掉电持久化）", "Fine Feel Tuning (Onboard Flash Persistent)"), CardSubtitle = L("拖动滑轨可实时查看手感提示，修改后点击右下角「应用」存入鼠标板载", "Drag sliders for live feel hints — click Apply to save to mouse Flash") };
            _lblHookNotice = new Label { Location = new Point(16, 42), Size = new Size(590, 18), ForeColor = C_WARN, UseMnemonic = false, Font = new Font("Microsoft YaHei UI", 8.3f), Text = "" };
            _btnRestoreSensor = MakeMiniBtn(L("一键恢复 V4 原厂基线", "Restore Stock Baseline"), new Point(CARD_W - 204, 38), 188);
            _btnRestoreSensor.BackColor = Color.FromArgb(46, 36, 26);
            _btnRestoreSensor.ForeColor = C_WARN;
            _btnRestoreSensor.Click += (s, e) => RestoreSensorBaseline();

            // 静止死区滑轨 (0 - 63)
            cAdv.Controls.Add(new Label { Text = L("静止死区", "Rest Deadzone"), Location = new Point(16, 68), AutoSize = true, ForeColor = C_TEXT, Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold) });
            cAdv.Controls.Add(new Label { Text = L("越小越灵敏（微动即响应）；越大越能过滤手抖与鼠标垫底噪", "Lower = instant micro-aim; higher = filters jitter & pad noise"), Location = new Point(92, 70), AutoSize = true, ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 8.0f) });
            _lblDzVal = new Label { Text = "", Location = new Point(CARD_W - 250, 68), Size = new Size(234, 20), ForeColor = C_ACCENT, Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };
            _sldDeadzone = new SmoothSlider
            {
                Location = new Point(16, 88),
                Size = new Size(CARD_W - 32, 46),
                Minimum = 0,
                Maximum = 63,
                Accent = C_ACCENT,
                FormatBubble = (v) => DescribeDeadzone(v, _zh)
            };
            _sldDeadzone.Markers.Add(new SliderMarker(0, L("0 零门槛", "0 Off"), C_ACCENT));
            _sldDeadzone.Markers.Add(new SliderMarker(20, L("20 轻稳", "20"), Color.FromArgb(148, 163, 184)));
            _sldDeadzone.Markers.Add(new SliderMarker(32, L("32 V3", "32 V3"), Color.FromArgb(251, 191, 36)));
            _sldDeadzone.Markers.Add(new SliderMarker(40, L("40 V4", "40 V4"), Color.FromArgb(248, 113, 113)));
            _sldDeadzone.Markers.Add(new SliderMarker(63, L("63 最大", "63"), Color.FromArgb(148, 163, 184)));
            _sldDeadzone.ValueChanged += (s, e) => _lblDzVal.Text = DescribeDeadzone(_sldDeadzone.Value, _zh);

            // 落地平滑滑轨 (0 - 32)
            cAdv.Controls.Add(new Label { Text = L("落地平滑", "Landing Smooth"), Location = new Point(16, 140), AutoSize = true, ForeColor = C_TEXT, Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold) });
            cAdv.Controls.Add(new Label { Text = L("控制抬鼠放回桌面时的阻尼过滤；越小越干脆，越大越柔和稳重", "Controls damping when landing the mouse; lower = crisper"), Location = new Point(92, 142), AutoSize = true, ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 8.0f) });
            _lblLandVal = new Label { Text = "", Location = new Point(CARD_W - 250, 140), Size = new Size(234, 20), ForeColor = Color.FromArgb(56, 189, 248), Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };
            _sldLanding = new SmoothSlider
            {
                Location = new Point(16, 160),
                Size = new Size(CARD_W - 32, 46),
                Minimum = 0,
                Maximum = 32,
                Accent = Color.FromArgb(56, 189, 248),
                FormatBubble = (v) => DescribeLanding(v, _zh)
            };
            _sldLanding.Markers.Add(new SliderMarker(0, L("0 零平滑", "0 Off"), Color.FromArgb(56, 189, 248)));
            _sldLanding.Markers.Add(new SliderMarker(2, "", C_ACCENT)); // 2 极脆推荐：仅显示绿点，避免与 0 重叠（气泡与右侧有完整标注）
            _sldLanding.Markers.Add(new SliderMarker(8, L("8 轻柔", "8 Light"), Color.FromArgb(148, 163, 184)));
            _sldLanding.Markers.Add(new SliderMarker(16, L("16 偏柔", "16 Soft"), Color.FromArgb(251, 191, 36)));
            _sldLanding.Markers.Add(new SliderMarker(32, L("32 V4原厂", "32 V4"), Color.FromArgb(248, 113, 113)));
            _sldLanding.ValueChanged += (s, e) => _lblLandVal.Text = DescribeLanding(_sldLanding.Value, _zh);

            // 3 个通俗复选框（横排紧凑，全部人话解释）
            _chkDisableRest = new CheckBox { Text = L("禁止传感器休眠（零唤醒延迟）", "Disable Rest (Zero Wake Lag)"), Location = new Point(16, 218), AutoSize = true, ForeColor = C_TEXT };
            _chkAngleSnap   = new CheckBox { Text = L("直线修正（拉直抖动 · FPS 建议关）", "Angle Snapping (Keep OFF)"), Location = new Point(268, 218), AutoSize = true, ForeColor = C_TEXT };
            _chkDownshift   = new CheckBox { Text = L("静置降档（关掉起步更干脆）", "Idle Downshift (OFF = Crisper)"), Location = new Point(548, 218), AutoSize = true, ForeColor = C_TEXT };

            cAdv.Controls.AddRange(new Control[] { _lblHookNotice, _btnRestoreSensor, _lblDzVal, _sldDeadzone, _lblLandVal, _sldLanding, _chkDisableRest, _chkAngleSnap, _chkDownshift });
            p.Controls.Add(cAdv);

            // Card 5: 专家寄存器调试条（默认完全隐藏，点右上「高级 / 寄存器」展开）
            // 默认隐藏：十六进制遥测条与 SPI 寄存器调试器（放在首页最底部，点「高级 / 寄存器」展开）
            _cardTel = new CardPanel { Location = new Point(0, 994), Size = new Size(CARD_W, 64), Visible = false, CardTitle = L("寄存器实时遥测（仅开发者）", "Raw Register Telemetry (Dev)"), CardSubtitle = "" };
            _lblSensorRegs = new Label { Location = new Point(16, 36), Size = new Size(CARD_W - 32, 22), Font = new Font("Consolas", 8.5f), ForeColor = C_MUTED, Text = "" };
            _cardTel.Controls.Add(_lblSensorRegs);
            p.Controls.Add(_cardTel);

            _cardDbg = new CardPanel { Location = new Point(0, 1068), Size = new Size(CARD_W, 76), Visible = false, CardTitle = L("寄存器调试器 (SPI Bank/Reg · 仅开发者)", "SPI Register Debugger (Developers Only)"), CardSubtitle = L("普通玩家无需操作 · 默认只读保护，避免误写未知寄存器", "Not needed for daily use · Read-only by default") };
            _cardDbg.Controls.Add(new Label { Text = "Bank:", Location = new Point(16, 44), AutoSize = true, ForeColor = C_MUTED });
            _numDbgBank = MakeNum(0, 31, 0, 1, new Point(62, 40), 60);
            _cardDbg.Controls.Add(new Label { Text = "Reg(Hex):", Location = new Point(136, 44), AutoSize = true, ForeColor = C_MUTED });
            _numDbgReg = MakeNum(0, 0x7E, 0, 1, new Point(208, 40), 68); _numDbgReg.Hexadecimal = true;
            _cardDbg.Controls.Add(new Label { Text = "Val(Hex):", Location = new Point(290, 44), AutoSize = true, ForeColor = C_MUTED });
            _numDbgVal = MakeNum(0, 0xFF, 0, 1, new Point(358, 40), 68); _numDbgVal.Hexadecimal = true;
            _btnDbgRead  = MakeMiniBtn(L("读取", "Read"), new Point(442, 39), 66);
            _chkDbgUnlockWrite = new CheckBox { Text = L("解锁写入", "Unlock"), Location = new Point(522, 43), AutoSize = true, ForeColor = C_WARN };
            _btnDbgWrite = MakeMiniBtn(L("写入", "Write"), new Point(612, 39), 66); _btnDbgWrite.Enabled = false;
            _chkDbgUnlockWrite.CheckedChanged += (s, e) => _btnDbgWrite.Enabled = _chkDbgUnlockWrite.Checked && _snap.HookActive;
            _lblDbgOut = new Label { Location = new Point(692, 44), Size = new Size(148, 22), Font = new Font("Consolas", 9.0f), ForeColor = C_ACCENT };

            _btnDbgRead.Click += (s, e) => {
                byte v;
                if (_transport.SpiRead((byte)_numDbgBank.Value, (byte)_numDbgReg.Value, out v))
                {
                    _numDbgVal.Value = v;
                    _lblDbgOut.ForeColor = C_ACCENT;
                    _lblDbgOut.Text = string.Format("= 0x{0:X2} ({0})", v);
                }
                else { _lblDbgOut.ForeColor = C_ERR; _lblDbgOut.Text = "READ FAIL"; }
            };
            _btnDbgWrite.Click += (s, e) => {
                byte b = (byte)_numDbgBank.Value, r = (byte)_numDbgReg.Value, v = (byte)_numDbgVal.Value;
                if (_transport.SpiWriteVerified(b, r, v))
                {
                    _lblDbgOut.ForeColor = C_ACCENT;
                    _lblDbgOut.Text = string.Format("OK -> 0x{0:X2}", v);
                    ReadSnapshotAndBind();
                }
                else { _lblDbgOut.ForeColor = C_ERR; _lblDbgOut.Text = "WRITE FAIL"; }
            };
            _cardDbg.Controls.AddRange(new Control[] { _numDbgBank, _numDbgReg, _numDbgVal, _btnDbgRead, _chkDbgUnlockWrite, _btnDbgWrite, _lblDbgOut });
            p.Controls.Add(_cardDbg);
        }

        static string DescribeDeadzone(int v, bool zh)
        {
            if (v == 0) return zh ? "0 · 零门槛（极致灵敏 · 推荐）" : "0 · OFF (Instant · Best)";
            if (v < 20) return string.Format(zh ? "{0} · 极敏微调" : "{0} · Ultra-Sensitive", v);
            if (v < 32) return string.Format(zh ? "{0} · 轻度稳手" : "{0} · Light Steady", v);
            if (v == 32) return zh ? "32 · V3 Pro 原厂基准" : "32 · V3 Stock Baseline";
            if (v < 40) return string.Format(zh ? "{0} · 略偏稳重" : "{0} · Slightly Firm", v);
            if (v == 40) return zh ? "40 · V4 Pro 原厂默认" : "40 · V4 Stock Default";
            if (v >= 60) return string.Format(zh ? "{0} · 最大抑制" : "{0} · Max Filter", v);
            return string.Format(zh ? "{0} · 重度死区" : "{0} · Heavy Filter", v);
        }

        static string DescribeLanding(int v, bool zh)
        {
            if (v == 0) return zh ? "0 · 零平滑极限（完全关闭）" : "0 · Zero Smooth (OFF)";
            if (v <= 3) return string.Format(zh ? "{0} · 极脆低阻尼（推荐）" : "{0} · Crisp Low-Damp (Best)", v);
            if (v <= 7) return string.Format(zh ? "{0} · 轻度平滑" : "{0} · Light Smooth", v);
            if (v <= 15) return string.Format(zh ? "{0} · 适中柔滑" : "{0} · Medium Smooth", v);
            if (v < 32) return string.Format(zh ? "{0} · 较强阻尼" : "{0} · Soft / Strong", v);
            return zh ? "32 · V4 Pro 原厂（重阻尼）" : "32 · V4 Stock (Heavy)";
        }

        static void LandingSliderToRegs(int v, out byte landA, out byte landB)
        {
            if (v <= 0) { landA = 0x00; landB = 0x00; return; }
            if (v >= 32) { landA = 0x02; landB = 0x20; return; }
            landB = (byte)v;
            landA = (byte)(v <= 16 ? v : 16);
        }

        static int RegsToLandingSlider(byte landA, byte landB)
        {
            if (landA == 0x02 && landB == 0x20) return 32;
            return Math.Max(0, Math.Min(32, (int)landB));
        }

        void BuildPageLab(Panel p)
        {
            // Card 1: 8000Hz 实时帧间隔与抖动仪
            var cRaw = new CardPanel { Location = new Point(0, 0), Size = new Size(CARD_W, 294), CardTitle = L("8000Hz Raw Input 帧间隔 & 抖动实测仪", "8000 Hz Raw Input Timing Lab"), CardSubtitle = L("微秒级 QPC · 绿虚线为 125 µs (8K) 标准周期", "Microsecond QPC · Green dashed line = 125 µs (8K) target") };
            _chkRawMeasure = new CheckBox { Text = L("开启实时采样（勾选后请画圈移动鼠标）", "Enable Live Sampling (swirl mouse in circles)"), Location = new Point(16, 50), AutoSize = true, ForeColor = C_ACCENT, Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold) };
            _chkRawMeasure.CheckedChanged += (s, e) => ToggleRawInput(_chkRawMeasure.Checked);
            _btnRawReset = MakeMiniBtn(L("清零统计", "Reset Stats"), new Point(CARD_W - 114, 46), 98);
            _btnRawReset.Click += (s, e) => {
                _recentIntervalsUs.Clear(); _peakHz = 0; _totalPackets = 0; _lastQpc = 0;
                _timingGraph.ClearSamples(); RefreshTimingUi();
            };
            _lblRawStats = new Label { Location = new Point(16, 80), Size = new Size(CARD_W - 32, 24), Font = new Font("Consolas", 9.5f, FontStyle.Bold), ForeColor = C_TEXT, Text = L("当前: 0 Hz | 峰值: 0 Hz | 平均间隔: - us | 抖动(StdDev): - us | 样本: 0", "Live: 0 Hz | Peak: 0 Hz | Avg: - us | Jitter(StdDev): - us | Samples: 0") };
            _timingGraph = new TimingGraph { Location = new Point(16, 110), Size = new Size(CARD_W - 32, 168) };
            cRaw.Controls.AddRange(new Control[] { _chkRawMeasure, _btnRawReset, _lblRawStats, _timingGraph });
            p.Controls.Add(cRaw);

            // Card 2: 板载按键映射（暗黑自绘表头与行，拒绝刺眼白条）
            var cBtn = new CardPanel { Location = new Point(0, 306), Size = new Size(CARD_W, 244), CardTitle = L("板载按键双层映射（只读视图）", "Onboard Button Bindings (Read-Only)"), CardSubtitle = L("标准层与 Hypershift 层当前板载动作码", "Current onboard action codes for Layer 0 & Hypershift") };
            _lvButtons = new ListView
            {
                Location = new Point(16, 48), Size = new Size(CARD_W - 32, 180),
                View = View.Details, FullRowSelect = true, GridLines = false, OwnerDraw = true,
                BackColor = Color.FromArgb(20, 24, 30), ForeColor = C_TEXT, BorderStyle = BorderStyle.FixedSingle
            };
            _lvButtons.Columns.Add(L("按键 ID", "Btn ID"), 90);
            _lvButtons.Columns.Add(L("名称", "Name"), 156);
            _lvButtons.Columns.Add(L("标准层 (Layer 0)", "Standard (Layer 0)"), 260);
            _lvButtons.Columns.Add("Hypershift (Layer 1)", 260);
            _lvButtons.DrawColumnHeader += (s, e) => {
                using (var br = new SolidBrush(Color.FromArgb(32, 39, 48))) e.Graphics.FillRectangle(br, e.Bounds);
                using (var pen = new Pen(Color.FromArgb(48, 58, 70))) e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold), r, C_MUTED, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };
            _lvButtons.DrawSubItem += (s, e) => {
                Color bg = e.Item.Selected ? C_ACCENTD : ((e.ItemIndex % 2 == 0) ? Color.FromArgb(22, 27, 33) : Color.FromArgb(26, 32, 39));
                using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
                var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
                var f = e.ColumnIndex >= 2 ? new Font("Consolas", 9f) : Font;
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, f, r, C_TEXT, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };
            cBtn.Controls.Add(_lvButtons);
            p.Controls.Add(cBtn);
        }

        void BuildPageFirmware(Panel p)
        {
            // Card 1: 当前实时固件版本号与状态
            var cCur = new CardPanel { Location = new Point(0, 0), Size = new Size(CARD_W, 126), CardTitle = L("当前设备实时固件版本", "Live Device Firmware Version"), CardSubtitle = L("每次连接与刷新自动读取硬件真实版本", "Auto-queried from hardware on connect / refresh") };
            _lblFwCurBig = new Label { Location = new Point(16, 48), Size = new Size(520, 30), Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = C_ACCENT, Text = L("鼠标固件: 等待检测...", "Mouse FW: Detecting...") };
            _lblFwDongle = new Label { Location = new Point(544, 54), Size = new Size(292, 22), Font = new Font("Microsoft YaHei UI", 9.2f), ForeColor = C_TEXT, TextAlign = ContentAlignment.MiddleRight, Text = L("接收器固件: -", "Dongle FW: -") };
            _lblFwConnHint = new Label { Location = new Point(16, 86), Size = new Size(CARD_W - 32, 24), Font = new Font("Microsoft YaHei UI", 8.8f), ForeColor = C_MUTED, Text = L("连接方式：等待读取...", "Link: Waiting...") };
            cCur.Controls.AddRange(new Control[] { _lblFwCurBig, _lblFwDongle, _lblFwConnHint });
            p.Controls.Add(cCur);

            // Card 2: 检查固件更新 & 推送更新内容 & 用户自主更新/撤销
            var cUpd = new CardPanel { Location = new Point(0, 138), Size = new Size(CARD_W, 412), CardTitle = L("检查固件更新与版本管理", "Firmware Update & Rollback"), CardSubtitle = L("推送完整更新内容，由你自主决定更新或撤销回滚", "Review changelog & verify SHA-256 before flashing or rolling back") };
            cUpd.Controls.Add(new Label { Text = L("更新源 (留空读本地仓库，或填 HTTPS 清单 URL):", "Update Source (leave empty for local patched\\ folder, or enter HTTPS manifest URL):"), Location = new Point(16, 48), AutoSize = true, ForeColor = C_MUTED });
            _txtManifestUrl = new TextBox
            {
                Location = new Point(16, 70), Size = new Size(534, 28),
                BackColor = C_INPUT, ForeColor = C_TEXT, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f)
            };
            _btnCheckUpdate = MakeMiniBtn(L("🔍 检查固件更新", "🔍 Check Updates"), new Point(560, 68), 134);
            _btnCheckUpdate.BackColor = C_ACCENTD; _btnCheckUpdate.ForeColor = C_ACCENT;
            _btnCheckUpdate.FlatAppearance.BorderColor = C_ACCENT;
            _btnCheckUpdate.Click += (s, e) => CheckFirmwareUpdates(false);

            _btnOpenOfficial = MakeMiniBtn(L("🌐 雷蛇官方页", "🌐 Razer Support"), new Point(702, 68), 132);
            _btnOpenOfficial.Click += (s, e) => {
                string url = (_manifest != null && !string.IsNullOrEmpty(_manifest.OfficialSupportUrl))
                    ? _manifest.OfficialSupportUrl
                    : "https://mysupport.razer.com/app/answers/detail/a_id/20803/";
                try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
            };

            _lblFwCheckResult = new Label { Location = new Point(16, 106), Size = new Size(CARD_W - 32, 22), Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold), ForeColor = C_ACCENT, Text = L("正在加载本地固件更新清单...", "Loading local firmware manifest...") };

            cUpd.Controls.Add(new Label { Text = L("可用固件版本:", "Available Releases:"), Location = new Point(16, 140), AutoSize = true, ForeColor = C_MUTED });
            _cmbReleases = new DarkComboBox { Location = new Point(140, 136), Width = 448 };
            _cmbReleases.SelectedIndexChanged += (s, e) => ShowSelectedReleaseDetails();

            _lblFwSha = new Label { Location = new Point(598, 140), Size = new Size(238, 22), Font = new Font("Microsoft YaHei UI", 8.6f), ForeColor = C_MUTED, TextAlign = ContentAlignment.MiddleRight };

            _txtChangelog = new TextBox
            {
                Location = new Point(16, 174), Size = new Size(CARD_W - 32, 168),
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(18, 22, 27), ForeColor = C_TEXT,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Microsoft YaHei UI", 9.1f)
            };

            _btnDoUpdate = new Button
            {
                Text = L("⬇ 立即更新所选固件", "⬇ Flash Selected Firmware"),
                Location = new Point(16, 356), Size = new Size(236, 38),
                BackColor = C_ACCENT, ForeColor = Color.FromArgb(10, 18, 14),
                FlatStyle = FlatStyle.Flat, Font = new Font("Microsoft YaHei UI", 9.6f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnDoUpdate.FlatAppearance.BorderSize = 0;
            _btnDoUpdate.Click += (s, e) => RunSelectedFirmwareUpdate();

            _btnDoRollback = new Button
            {
                Text = L("↩ 撤销更新 · 无损回滚原厂 v1.04.01", "↩ Rollback to Stock v1.04.01"),
                Location = new Point(268, 356), Size = new Size(290, 38),
                BackColor = Color.FromArgb(46, 34, 24), ForeColor = C_WARN,
                FlatStyle = FlatStyle.Flat, Font = new Font("Microsoft YaHei UI", 9.4f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnDoRollback.FlatAppearance.BorderColor = C_WARN;
            _btnDoRollback.FlatAppearance.BorderSize = 1;
            _btnDoRollback.Click += (s, e) => RunRollbackToStock();

            var lblFlashWarn = new Label
            {
                Location = new Point(572, 358), Size = new Size(264, 36),
                ForeColor = C_MUTED, Font = new Font("Microsoft YaHei UI", 8.1f),
                Text = L("提示：刷写前将自动校验 SHA-256，\n请保持 USB 有线直连 (00E5) 勿拔线。", "Note: SHA-256 is verified automatically.\nKeep USB cable (00E5) connected while flashing.")
            };

            cUpd.Controls.AddRange(new Control[] {
                _txtManifestUrl, _btnCheckUpdate, _btnOpenOfficial, _lblFwCheckResult,
                _cmbReleases, _lblFwSha, _txtChangelog, _btnDoUpdate, _btnDoRollback, lblFlashWarn
            });
            p.Controls.Add(cUpd);
        }

        void CheckFirmwareUpdates(bool silent)
        {
            try
            {
                _manifest = FirmwareManager.LoadManifest(_txtManifestUrl != null ? _txtManifestUrl.Text : "");
                _cmbReleases.Items.Clear();
                foreach (var r in _manifest.Releases) _cmbReleases.Items.Add(r);
                if (_cmbReleases.Items.Count > 0) _cmbReleases.SelectedIndex = 0;

                string curVer = _snap.Connected ? _snap.FirmwareVersion : "";
                FirmwareRelease latest = _manifest.Releases.Count > 0 ? _manifest.Releases[0] : null;
                _hasNewFirmware = (latest != null && !string.IsNullOrEmpty(curVer) && FirmwareManager.CompareVersion(latest.Version, curVer) > 0);

                if (latest == null)
                {
                    _lblFwCheckResult.ForeColor = C_WARN;
                    _lblFwCheckResult.Text = L("未在当前更新源中找到固件条目（请检查 patched\\firmware_manifest.json）。", "No firmware manifest found in patched\\ (generate via PatchBuilderV6.exe first).");
                }
                else if (_hasNewFirmware)
                {
                    _lblFwCheckResult.ForeColor = C_ACCENT;
                    _lblFwCheckResult.Text = string.Format(L("🔔 发现新固件 {0}（当前鼠标 {1}）！请查看下方更新内容决定是否更新。", "🔔 New firmware {0} available (current: {1}). Review changelog below."), latest.Version, curVer);
                    if (!silent)
                        SetStatus(string.Format(L("发现可用固件更新 {0}，请在「固件与更新」页查看详情并确认是否更新。", "Firmware update {0} available. Open Firmware tab to review."), latest.Version), C_ACCENT);
                }
                else if (!string.IsNullOrEmpty(curVer))
                {
                    _lblFwCheckResult.ForeColor = C_ACCENT;
                    _lblFwCheckResult.Text = string.Format(L("✓ 当前已是最新版本（鼠标 {0}，通道最新 {1}，官方基准 {2}）", "✓ Up to date (Mouse: {0}, Latest: {1}, Stock: {2})"), curVer, latest.Version, _manifest.OfficialStockVersion);
                    if (!silent) SetStatus(L("固件检查完成：当前已是最新版本 ", "Firmware up to date: ") + curVer, C_ACCENT);
                }
                else
                {
                    _lblFwCheckResult.ForeColor = C_MUTED;
                    _lblFwCheckResult.Text = string.Format(L("已载入更新清单（共 {0} 个版本，最新 {1} · {2}）", "Loaded manifest ({0} release(s), latest {1})"), _manifest.Releases.Count, latest.Version, _manifest.SourceDesc);
                }
                ShowSelectedReleaseDetails();
                ApplyLanguage();
            }
            catch (Exception ex)
            {
                _lblFwCheckResult.ForeColor = C_ERR;
                _lblFwCheckResult.Text = "检查更新失败：" + ex.Message;
            }
        }

        void ShowSelectedReleaseDetails()
        {
            var rel = _cmbReleases.SelectedItem as FirmwareRelease;
            if (rel == null) { _txtChangelog.Text = ""; _lblFwSha.Text = ""; return; }
            var sb = new StringBuilder();
            sb.AppendLine(string.Format("版本：{0}   发布日期：{1}", rel.Title, rel.Date));
            sb.AppendLine(string.Format("安装包：{0}", rel.FileName));
            sb.AppendLine("------------------------------------------------------------");
            sb.AppendLine("本次更新内容：");
            for (int i = 0; i < rel.Notes.Count; i++) sb.AppendLine("  " + (i + 1) + ". " + rel.Notes[i]);
            if (_manifest != null && _manifest.Rollback != null)
            {
                sb.AppendLine();
                sb.AppendLine(string.Format("撤销保障：随时可点击「撤销更新」通过 {0} 无损回滚至原厂 {1}。",
                    _manifest.Rollback.FileName, _manifest.Rollback.Version));
            }
            _txtChangelog.Text = sb.ToString();

            if (!rel.FileExists) { _lblFwSha.ForeColor = C_WARN; _lblFwSha.Text = "⚠ 本地未找到安装包"; }
            else if (rel.Sha256Valid) { _lblFwSha.ForeColor = C_ACCENT; _lblFwSha.Text = "✓ SHA-256 校验通过"; }
            else { _lblFwSha.ForeColor = C_ERR; _lblFwSha.Text = "✗ SHA-256 不匹配"; }
        }

        void RunSelectedFirmwareUpdate()
        {
            if (_previewMode) { SetStatus("离线预览模式下不执行刷写。", C_WARN); return; }
            var rel = _cmbReleases.SelectedItem as FirmwareRelease;
            if (rel == null) return;
            if (_snap.Connected && _snap.Pid == 0x00E6)
            {
                if (MessageBox.Show("当前检测到的是无线接收器 (00E6)。刷写鼠标固件 (Suit2) 需要先用 USB 数据线直连鼠标 (00E5)。\n\n确认你已插上 USB 线后再继续启动更新器吗？",
                    "请先切换 USB 有线连接", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            }
            string cur = _snap.Connected ? _snap.FirmwareVersion : "未知";
            if (_snap.Connected && FirmwareManager.CompareVersion(rel.Version, cur) <= 0)
            {
                if (MessageBox.Show(string.Format("当前鼠标固件已是 {0}，不低于所选版本 {1}。\n（雷蛇更新器仅允许刷入高于当前版本的固件；如需降级请先点「撤销更新」回滚原厂 1.04.01，再升级目标版本。）\n\n仍要启动更新器吗？", cur, rel.Version),
                    "版本提示", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            }
            string notes = string.Join("\n• ", rel.Notes);
            if (MessageBox.Show(string.Format("确认更新至 {0}？\n\n更新内容：\n• {1}\n\n刷写期间请保持 USB 有线连接切勿拔线，完成后点右上角「刷新」即可查看新版本。", rel.Title, notes),
                "确认固件更新", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            string err;
            if (FirmwareManager.LaunchUpdaterElevated(rel, out err))
                SetStatus("✓ 已校验 SHA-256 并启动固件更新器 " + rel.Version + "，请在向导完成后点击「刷新」。", C_ACCENT);
            else
                SetStatus("✗ " + err, C_ERR);
        }

        void RunRollbackToStock()
        {
            if (_previewMode) { SetStatus("离线预览模式下不执行回滚。", C_WARN); return; }
            if (_manifest == null || _manifest.Rollback == null)
            {
                SetStatus("未找到原厂回滚包配置（firmware_manifest.json）。", C_ERR);
                return;
            }
            var rb = _manifest.Rollback;
            if (_snap.Connected && _snap.Pid == 0x00E6)
            {
                if (MessageBox.Show("当前为无线连接 (00E6)。撤销更新/回滚原厂固件请先插上 USB 数据线直连鼠标 (00E5)。\n\n确认已插好 USB 线并继续吗？",
                    "请先切换 USB 有线连接", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            }
            string notes = string.Join("\n• ", rb.Notes);
            if (MessageBox.Show(string.Format("确认「撤销更新」并将鼠标无损回滚至原厂固件 v{0}？\n\n说明：\n• {1}\n\n回滚后将恢复纯原厂固件（不再包含 Livehook 补丁），以后随时可重新升级。", rb.Version, notes),
                "确认撤销更新（回滚原厂）", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            string err;
            if (FirmwareManager.LaunchUpdaterElevated(rb, out err))
                SetStatus("✓ 已校验 SHA-256 并启动原厂回滚更新器，完成后点击「刷新」将显示原厂 v1.04.01。", C_WARN);
            else
                SetStatus("✗ " + err, C_ERR);
        }

        public void SelectTabForCapture(int idx)
        {
            SwitchTab(idx);
        }

        void SwitchTab(int idx)
        {
            if (idx == 2) idx = 0;
            _currentTab = idx;
            for (int i = 0; i < 5; i++)
            {
                _pages[i].Visible = (i == idx);
                bool active = (i == idx);
                _navBtns[i].BackColor = active ? C_ACCENTD : C_SIDE;
                _navBtns[i].ForeColor = active ? C_ACCENT : C_MUTED;
                _navBtns[i].Font = new Font("Microsoft YaHei UI", 9.4f, active ? FontStyle.Bold : FontStyle.Regular);
            }
            _btnApply.Visible = (idx <= 2);
            if (idx == 4 && _manifest == null) CheckFirmwareUpdates(true);
        }

        void ApplyLanguage()
        {
            _navBtns[0].Text = _zh ? "⚡  性能与传感器" : "⚡  Performance";
            _navBtns[1].Text = _zh ? "📈  动态与角度" : "📈  Dynamic & Angle";
            _navBtns[2].Text = _zh ? "🔬  传感器与 8K" : "🔬  Sensor & 8K";
            _navBtns[3].Text = _zh ? "⏱  8K 实测与按键" : "⏱  8K Lab & Keys";
            string dot = _hasNewFirmware ? " ●" : "";
            _navBtns[4].Text = (_zh ? "🔄  固件与更新" : "🔄  Firmware") + dot;
            _btnRefresh.Text = _zh ? "刷新" : "Scan";
            _btnImport.Text  = _zh ? "导入" : "Load";
            _btnExport.Text  = _zh ? "导出" : "Save";
            _btnLang.Text    = _zh ? "EN" : "中";
            _btnApply.Text   = _zh ? "应用当前页修改" : "Apply Page Changes";
            if (_btnSponsor != null) _btnSponsor.Text = L("♡  赞助支持", "♡  Sponsor");
            if (_lblSideTip != null) _lblSideTip.Text = L(
                "安全原则：\n• 已禁用选项滚轮防误触\n• 仅修改已验证寄存器\n• 写入后自动读回校验\n• 支持一键恢复原厂基线",
                "Safety Rules:\n• Wheel-guard enabled\n• Verified registers only\n• Auto read-back verify\n• 1-click stock baseline");
            UpdateHistoryButtons();
        }

        void RebuildAllPagesForLanguage()
        {
            int cur = _currentTab;
            SuspendLayout();
            try
            {
                for (int i = 0; i < 5; i++) _pages[i].Controls.Clear();
                BuildPagePerformance(_pages[0]);
                BuildPageDynamic(_pages[1]);
                BuildPageSensor(_pages[0]);
                BuildPageLab(_pages[3]);
                BuildPageFirmware(_pages[4]);
                ApplyLanguage();
                BindSnapshotToUi();
                UpdateBadges();
                CheckFirmwareUpdates(true);
                SwitchTab(cur);
            }
            finally { ResumeLayout(true); }
        }

        void ShowSponsorDialog()
        {
            // 可在程序同级放 sponsor_links.txt（格式: xianyu=... / afdian=... / kofi=... / github=...）自定义赞助链接
            string xianyuUrl = "https://www.goofish.com/item?id=1107782778955";
            string afdianUrl = "";
            string kofiUrl   = "";
            string ghUrl     = "";
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string cfg = Path.Combine(baseDir, "sponsor_links.txt");
            if (File.Exists(cfg))
            {
                foreach (string raw in File.ReadAllLines(cfg))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = raw.Substring(eq + 1).Trim();
                    if (string.IsNullOrEmpty(v)) continue;
                    if (k == "xianyu" || k == "goofish") xianyuUrl = v;
                    else if (k == "afdian") afdianUrl = v;
                    else if (k == "kofi") kofiUrl = v;
                    else if (k == "github") ghUrl = v;
                }
            }

            string wxImg = File.Exists(Path.Combine(baseDir, "donate_wechat.png")) ? Path.Combine(baseDir, "donate_wechat.png") : null;
            string aliImg = File.Exists(Path.Combine(baseDir, "donate_alipay.png")) ? Path.Combine(baseDir, "donate_alipay.png") : null;
            bool hasQr = (wxImg != null || aliImg != null);

            using (var dlg = new Form())
            {
                dlg.Text = L("赞助支持 · ViperConfig 4", "Sponsor · ViperConfig 4");
                dlg.ClientSize = new Size(460, hasQr ? 488 : 300);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false; dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.BackColor = C_BG; dlg.ForeColor = C_TEXT;
                dlg.Font = new Font("Microsoft YaHei UI", 9.2f);
                if (Icon != null) dlg.Icon = Icon;

                var lblH = new Label
                {
                    Text = L("♡ 感谢你喜欢 ViperConfig 4！", "♡ Thank you for using ViperConfig 4!"),
                    Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(244, 114, 182),
                    Location = new Point(22, 18), AutoSize = true
                };
                var lblDesc = new Label
                {
                    Text = L("本项目完全免费开源。如果它帮你摆脱了繁重驱动、优化了 8K 手感，\n欢迎通过闲鱼或下方渠道支持作者，助力持续逆向与更新！",
                             "This project is 100% free & open-source. If it improved your Viper V4 Pro\nfeel or freed you from bloatware, consider supporting future updates!"),
                    ForeColor = C_MUTED,
                    Location = new Point(22, 52), Size = new Size(416, 44)
                };

                Action<string> openUrl = (u) => { if (string.IsNullOrEmpty(u)) return; try { Process.Start(new ProcessStartInfo { FileName = u, UseShellExecute = true }); } catch { } };

                var bXy = MakeMiniBtn(L("🐟 闲鱼支持 (国内推荐)", "🐟 Xianyu / Goofish (CN)"), new Point(22, 108), 202);
                bXy.Height = 38; bXy.BackColor = Color.FromArgb(52, 42, 18); bXy.ForeColor = Color.FromArgb(250, 204, 21); bXy.FlatAppearance.BorderColor = Color.FromArgb(234, 179, 8);
                bXy.Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold);
                bXy.Click += (s, e) => openUrl(xianyuUrl);

                var bAf = MakeMiniBtn(L("⚡ 爱发电 (Afdian)", "⚡ Afdian (CN)"), new Point(236, 108), 202);
                bAf.Height = 38; bAf.BackColor = Color.FromArgb(38, 28, 52); bAf.ForeColor = Color.FromArgb(192, 132, 252); bAf.FlatAppearance.BorderColor = Color.FromArgb(168, 85, 247);
                bAf.Click += (s, e) => openUrl(afdianUrl);

                var bKofi = MakeMiniBtn("☕ Ko-fi (Global)", new Point(22, 156), 202);
                bKofi.Height = 36; bKofi.BackColor = Color.FromArgb(22, 38, 48); bKofi.ForeColor = Color.FromArgb(56, 189, 248); bKofi.FlatAppearance.BorderColor = Color.FromArgb(56, 189, 248);
                bKofi.Click += (s, e) => openUrl(kofiUrl);

                var bGh = MakeMiniBtn("♡ GitHub Sponsors", new Point(236, 156), 202);
                bGh.Height = 36; bGh.BackColor = Color.FromArgb(44, 24, 38); bGh.ForeColor = Color.FromArgb(244, 114, 182); bGh.FlatAppearance.BorderColor = Color.FromArgb(190, 68, 128);
                bGh.Click += (s, e) => openUrl(ghUrl);

                dlg.Controls.AddRange(new Control[] { lblH, lblDesc, bXy, bAf, bKofi, bGh });

                if (hasQr)
                {
                    int qx = 46;
                    if (wxImg != null)
                    {
                        var pb = new PictureBox { Location = new Point(qx, 208), Size = new Size(168, 168), SizeMode = PictureBoxSizeMode.Zoom, ImageLocation = wxImg, BackColor = Color.White };
                        var lb = new Label { Text = L("微信赞赏", "WeChat Pay"), Location = new Point(qx, 382), Size = new Size(168, 20), TextAlign = ContentAlignment.MiddleCenter, ForeColor = C_ACCENT };
                        dlg.Controls.AddRange(new Control[] { pb, lb });
                        qx += 200;
                    }
                    if (aliImg != null)
                    {
                        var pb = new PictureBox { Location = new Point(qx, 208), Size = new Size(168, 168), SizeMode = PictureBoxSizeMode.Zoom, ImageLocation = aliImg, BackColor = Color.White };
                        var lb = new Label { Text = L("支付宝赞赏", "Alipay"), Location = new Point(qx, 382), Size = new Size(168, 20), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(56, 189, 248) };
                        dlg.Controls.AddRange(new Control[] { pb, lb });
                    }
                }
                else
                {
                    dlg.Controls.Add(new Label
                    {
                        Text = L("提示：在程序同级放入 sponsor_links.txt（含 xianyu=...）或收款码图片，\n即可自动显示你自己的闲鱼链接与赞赏二维码。",
                                 "Tip: Place sponsor_links.txt or donate_wechat.png / donate_alipay.png\nnext to the executable to customize your links & QR codes."),
                        Location = new Point(22, 206), Size = new Size(416, 38),
                        Font = new Font("Microsoft YaHei UI", 8.0f), ForeColor = Color.FromArgb(110, 124, 140)
                    });
                }

                var btnClose = MakeMiniBtn(L("关闭", "Close"), new Point(350, dlg.ClientSize.Height - 44), 88);
                btnClose.Click += (s, e) => dlg.Close();
                dlg.Controls.Add(btnClose);
                dlg.ShowDialog(this);
            }
        }

        void HighlightRateButtons()
        {
            Color ocAccent = Color.FromArgb(56, 189, 248);
            Color ocBg = Color.FromArgb(18, 42, 58);
            for (int i = 0; i < _rateVals.Length; i++)
            {
                bool isOc = (_rateVals[i] == 16000);
                bool sel = (_rateVals[i] == _selectedRate);
                if (isOc)
                {
                    _rateBtns[i].BackColor = sel ? ocBg : Color.FromArgb(24, 34, 44);
                    _rateBtns[i].ForeColor = sel ? ocAccent : Color.FromArgb(125, 211, 252);
                    _rateBtns[i].FlatAppearance.BorderColor = sel ? ocAccent : Color.FromArgb(52, 92, 120);
                    _rateBtns[i].FlatAppearance.BorderSize = sel ? 2 : 1;
                }
                else
                {
                    _rateBtns[i].BackColor = sel ? C_ACCENTD : C_INPUT;
                    _rateBtns[i].ForeColor = sel ? C_ACCENT : C_TEXT;
                    _rateBtns[i].FlatAppearance.BorderColor = sel ? C_ACCENT : Color.FromArgb(52, 62, 74);
                    _rateBtns[i].FlatAppearance.BorderSize = sel ? 2 : 1;
                }
            }
        }

        void UpdateDpiRowsVisible()
        {
            for (int i = 0; i < 5; i++) _dpiRows[i].Visible = (i < _stageCount);
            bool anyActive = false;
            for (int i = 0; i < _stageCount; i++) if (_dpiRadios[i].Checked) anyActive = true;
            if (!anyActive) _dpiRadios[0].Checked = true;
        }

        void UpdateDpiSplitUi()
        {
            for (int i = 0; i < 5; i++)
            {
                _dpiY[i].Enabled = _chkSplitXY.Checked;
                if (!_chkSplitXY.Checked) _dpiY[i].Value = _dpiX[i].Value;
            }
        }

        void SetStatus(string msg, Color color)
        {
            _lblStatus.Text = msg;
            _lblStatus.ForeColor = color;
        }

        void RefreshDevices(bool autoSelect)
        {
            _loadingUi = true;
            _cmbDevices.Items.Clear();
            var devs = ViperTransport.Discover();
            foreach (var d in devs) _cmbDevices.Items.Add(d);
            _loadingUi = false;

            if (devs.Count == 0)
            {
                _snap = new DeviceSnapshot();
                UpdateBadges();
                SetStatus(_zh ? "未检测到 Razer Viper V4 Pro (00E5/00E6)，请检查连接后点「刷新」。" : "No Viper V4 Pro detected. Check USB/dongle and click Scan.", C_WARN);
                return;
            }
            _cmbDevices.SelectedIndex = 0;
            ConnectSelectedDevice();
        }

        void ConnectSelectedDevice()
        {
            var dev = _cmbDevices.SelectedItem as DeviceEntry;
            if (dev == null) return;
            if (!_transport.Open(dev))
            {
                SetStatus("无法打开设备 HID 接口", C_ERR);
                return;
            }
            ReadSnapshotAndBind();
        }

        void ReadSnapshotAndBind()
        {
            SetStatus(_zh ? "正在读取设备板载与传感器状态..." : "Reading device and sensor snapshot...", C_MUTED);
            Application.DoEvents();
            _snap = _transport.ReadFullSnapshot();
            BindSnapshotToUi();
            UpdateBadges();
            CheckFirmwareUpdates(true);
            if (_snap.Connected)
                SetStatus(_zh ? string.Format("已连接 Viper V4 Pro (0x{0:X4}) · FW {1} · {2}", _snap.Pid, _snap.FirmwareVersion, _snap.HookActive ? "Livehook 已就绪" : "原厂模式")
                              : string.Format("Connected Viper V4 Pro (0x{0:X4}) · FW {1}", _snap.Pid, _snap.FirmwareVersion), C_ACCENT);
            else
                SetStatus(_zh ? "当前无线接口鼠标侧未响应（可能处于休眠或已插 USB 线），请唤醒鼠标或切换至 00E5 有线接口。" : "Mouse interface did not respond (sleeping or on USB cable).", C_WARN);
        }

        void LoadPreviewData()
        {
            _snap = new DeviceSnapshot
            {
                Connected = true, Pid = 0x00E5, FirmwareVersion = "1.07.00", HookActive = true,
                BatteryPercent = 100, Charging = 1, PollingRateHz = 8000, ActiveStage = 2,
                LodAsymmetric = true, LodLift = 11, LodLand = 3, SleepSeconds = 300, LowBatteryPercent = 30,
                DynEnabled = false, DynMode = 3, DynThreshold = 0, RotationAngle = 0, CustomCurveValid = true,
                ButtonsValid = true
            };
            _snap.Stages.Add(new DpiStage { Index = 1, X = 800, Y = 800, Extra = 400 });
            _snap.Stages.Add(new DpiStage { Index = 2, X = 1600, Y = 1600, Extra = 800 });
            for (int i = 0; i < 250; i++) _snap.CustomCurve[i] = 1.0f;
            _snap.ButtonIds = new byte[] { 1, 2, 3, 4, 5, 96, 9, 10 };
            for (int i = 0; i < 8; i++)
            {
                _snap.ButtonRecords[0, i] = new byte[] { 0x01, 0x01, (byte)(i + 1), 0, 0, 0, 0 };
                _snap.ButtonRecords[1, i] = new byte[] { 0x01, 0x01, (byte)(i + 1), 0, 0, 0, 0 };
            }
            _snap.Sensor = new SensorTelemetry
            {
                Valid = true, ProductId = 0x5A, Reg0_07 = 0xE7, Reg0_0F = 0x01, Reg0_10 = 0x01,
                Reg0_40 = 0x83, Reg0_56 = 0x00, Reg5_44 = 0x04,
                Reg6_53 = 0x02, Reg6_57 = 0x64, Reg6_6B = 0x00, Reg7_42 = 0x32, Reg7_51 = 0x1C, Reg7_53 = 0x00,
                Reg7_7C = 0x02, Reg7_7D = 0x02, Reg12_4D = 0x02, Reg12_6B = 0x2F,
                Reg24_40 = 0x41, Reg24_41 = 0x11, Reg24_44 = 0x0A, Reg24_46 = 0x80, Reg24_54 = 0x02,
                PersistSupported = true, PersistActive = true
            };
            _cmbDevices.Items.Clear();
            _cmbDevices.Items.Add(L("Viper V4 Pro · 离线预览模式 (Preview)", "Viper V4 Pro · Offline Preview Mode"));
            _cmbDevices.SelectedIndex = 0;
            BindSnapshotToUi();
            UpdateBadges();
            CheckFirmwareUpdates(true);
            SetStatus(L("当前处于离线预览模式 (--preview)，不会向任何真实设备写入。", "Offline preview mode (--preview) — no hardware writes will occur."), C_ACCENT);
        }

        void UpdateBadges()
        {
            bool hasDongle = !string.IsNullOrEmpty(_snap.DongleVersion) && _snap.DongleVersion != "-";
            _lblFwBadge.Text = "FW " + _snap.FirmwareVersion;
            if (_snap.HookActive)
            {
                _lblHookBadge.Text = _snap.Sensor.PersistSupported
                    ? string.Format(L("LIVEHOOK 持久 · 0x{0:X2}", "LIVEHOOK FLASH · 0x{0:X2}"), _snap.Sensor.ProductId)
                    : string.Format("LIVEHOOK · 0x{0:X2}", _snap.Sensor.ProductId);
                _lblHookBadge.BackColor = C_ACCENTD;
                _lblHookBadge.ForeColor = C_ACCENT;
            }
            else
            {
                _lblHookBadge.Text = _zh ? "原厂固件 (无 Hook)" : "Stock FW";
                _lblHookBadge.BackColor = Color.FromArgb(40, 44, 52);
                _lblHookBadge.ForeColor = C_MUTED;
            }
            _lblBatBadge.Text = _snap.BatteryPercent >= 0 ? string.Format("{0}%{1}", _snap.BatteryPercent, _snap.Charging == 1 ? " ⚡" : "") : "BAT -";
            _lblHookBadge.Left = _lblFwBadge.Right + 8;
            _lblBatBadge.Left  = _lblHookBadge.Right + 8;

            // 同步更新第 5 页实时固件状态卡片
            if (_lblFwCurBig != null)
            {
                string kind = !_snap.Connected ? L("未连接", "Offline") :
                    (_snap.Sensor.PersistSupported ? L("Livehook 掉电持久化版", "Livehook Persistent Flash") :
                    (_snap.HookActive ? L("Livehook 实时版", "Livehook Live") : L("原厂固件", "Stock Firmware")));
                _lblFwCurBig.Text = _snap.Connected
                    ? string.Format(L("鼠标当前版本：v{0}  ({1})", "Mouse FW: v{0}  ({1})"), _snap.FirmwareVersion, kind)
                    : L("鼠标当前版本：未检测到在线鼠标", "Mouse FW: No online mouse detected");
                _lblFwDongle.Text = hasDongle ? (L("接收器固件：v", "Dongle FW: v") + _snap.DongleVersion) : L("接收器固件：USB 有线模式", "Dongle FW: USB Wired");
                _lblFwConnHint.Text = _snap.Connected
                    ? string.Format(L("当前通道：PID 0x{0:X4} ({1})  |  传感器芯片：0x{2:X2}  |  轮询率：{3} Hz",
                                      "Link: PID 0x{0:X4} ({1})  |  Sensor ID: 0x{2:X2}  |  Polling: {3} Hz"),
                        _snap.Pid, _snap.Pid == 0x00E5 ? L("USB 有线 · 可直接刷写/回滚", "USB Wired · Ready to flash") : L("无线模式 · 刷写需先插 USB 线", "Wireless · Plug USB to flash"),
                        _snap.Sensor.Valid ? _snap.Sensor.ProductId : (byte)0, _snap.PollingRateHz)
                    : L("请连接 Viper V4 Pro 后点击右上角「刷新」读取实时固件版本。", "Connect Viper V4 Pro and click Scan to read live firmware version.");
            }
        }

        void BindSnapshotToUi()
        {
            _loadingUi = true;
            try
            {
                bool is16kOc = (_snap.PollingRateHz == 8000 && _snap.HookActive && _snap.Sensor.Valid &&
                                _snap.Sensor.Reg24_41 == 0x10 && _snap.Sensor.Reg24_40 == 0x41 && _snap.Sensor.Reg24_46 == 0x80);
                _selectedRate = is16kOc ? 16000 : (_snap.PollingRateHz > 0 ? _snap.PollingRateHz : 1000);
                HighlightRateButtons();

                _stageCount = Math.Max(1, Math.Min(5, _snap.Stages.Count));
                bool split = false;
                for (int i = 0; i < _snap.Stages.Count && i < 5; i++)
                {
                    _dpiX[i].Value = Math.Max(100, Math.Min(50000, _snap.Stages[i].X));
                    _dpiY[i].Value = Math.Max(100, Math.Min(50000, _snap.Stages[i].Y));
                    if (_snap.Stages[i].X != _snap.Stages[i].Y) split = true;
                    _dpiRadios[i].Checked = (_snap.ActiveStage == i + 1);
                }
                _chkSplitXY.Checked = split;
                UpdateDpiRowsVisible();
                UpdateDpiSplitUi();

                _radLodAsym.Checked = _snap.LodAsymmetric;
                _radLodSym.Checked = !_snap.LodAsymmetric;
                _cmbLodPreset.SelectedIndex = Math.Max(0, Math.Min(2, _snap.LodPreset));
                _sldLodLift.SetValueImmediate(Math.Max(2, Math.Min(26, _snap.LodLift)));
                _sldLodLand.SetValueImmediate(Math.Max(1, Math.Min(_sldLodLift.Value - 1, _snap.LodLand)));
                _lblLodLiftVal.Text = string.Format(L("{0} 级 (≈{1:0.0}mm)", "Lv.{0} (~{1:0.0}mm)"), _sldLodLift.Value, 0.8 + (_sldLodLift.Value - 1) * 0.088);
                _lblLodLandVal.Text = string.Format(L("{0} 级 (≈{1:0.0}mm)", "Lv.{0} (~{1:0.0}mm)"), _sldLodLand.Value, 0.8 + (_sldLodLand.Value - 1) * 0.088);

                _numSleep.Value = Math.Max(0, Math.Min(65535, _snap.SleepSeconds));
                _numLowBat.Value = Math.Max(5, Math.Min(100, _snap.LowBatteryPercent));

                for (int i = 0; i < 3; i++)
                {
                    _cmbLeds[i].Enabled = _snap.HasDongleLeds;
                    _cmbLeds[i].SelectedIndex = Math.Min(4, (int)_snap.DongleLeds[i]);
                }
                _cardLed.CardSubtitle = _snap.HasDongleLeds
                    ? L("无线接收器已在线，可分别独立设置 3 颗 LED", "Wireless dongle online — configure all 3 LEDs independently")
                    : L("当前为 USB 有线模式，接无线接收器 (00E6) 时自动激活", "USB wired mode — active when connected via 00E6 wireless dongle");
                _cardLed.SubtitleColor = _snap.HasDongleLeds ? C_ACCENT : C_WARN;
                _cardLed.Invalidate();

                _trkAngle.Value = Math.Max(-44, Math.Min(44, _snap.RotationAngle));
                _chkDynEn.Checked = _snap.DynEnabled;
                _cmbDynMode.SelectedIndex = Math.Max(0, Math.Min(3, _snap.DynMode));
                _numDynThresh.Value = Math.Max(0, Math.Min(250, _snap.DynThreshold));
                _curveCanvas.LoadFrom250(_snap.CustomCurve);
                _curveCanvas.Interactive = (_cmbDynMode.SelectedIndex == 3);

                var t = _snap.Sensor;
                _lblSensorMode.Text = t.ModeSummary(_zh);
                _lblSensorMode.ForeColor = (t.Valid && t.Reg24_40 == 0x00 && t.Reg24_46 == 0x00)
                    ? Color.FromArgb(251, 146, 60)
                    : (t.Valid && t.Reg24_41 == 0x10 ? Color.FromArgb(56, 189, 248) : C_ACCENT);
                _lblSensorRegs.Text = t.Valid
                    ? string.Format(L("PID:0x{0:X2} | 0F/10:{1:X2}/{2:X2} | SQUAL:0x{3:X2} | b24:40/41/46:{4:X2}/{5:X2}/{6:X2} | b6:53:{7:X2} | 平滑:{8:X2}/{9:X2} | b0:40:{10:X2}",
                                      "PID:0x{0:X2} | 0F/10:{1:X2}/{2:X2} | SQUAL:0x{3:X2} | b24:40/41/46:{4:X2}/{5:X2}/{6:X2} | b6:53:{7:X2} | Smooth:{8:X2}/{9:X2} | b0:40:{10:X2}"),
                        t.ProductId, t.Reg0_0F, t.Reg0_10, t.Reg0_07, t.Reg24_40, t.Reg24_41, t.Reg24_46, t.Reg6_53, t.Reg12_4D, t.Reg24_54, t.Reg0_40)
                    : L("需要刷入 Livehook 固件 (v1.05.00+) 才可读取传感器内部寄存器", "Livehook firmware (v1.05.00+) required to read sensor registers");

                bool hookOn = _snap.HookActive && t.Valid;
                int activePreset = hookOn ? t.ActiveQuickPresetIndex() : -1;
                for (int i = 0; i < 4; i++)
                {
                    if (_presetBtns[i] != null)
                    {
                        _presetBtns[i].Enabled = hookOn;
                        _presetBtns[i].IsActive = (i == activePreset);
                        _presetBtns[i].Invalidate();
                    }
                }
                bool isV7 = ViperTransport.IsPersistV7(_snap.FirmwareVersion);
                if (!hookOn)
                {
                    _lblHookNotice.Text = L("未检测到 Livehook，以下高级传感器控制已安全锁定", "Livehook not detected — advanced sensor controls are safely locked");
                    _lblHookNotice.ForeColor = C_WARN;
                }
                else if (isV7)
                {
                    _lblHookNotice.Text = L("✓ v1.07.00+ 全量掉电持久化已就绪（含死区、落地平滑、帧同步与 16K）", "✓ v1.07.00+ full Flash persistence active (incl. Frame Sync & 16K)");
                    _lblHookNotice.ForeColor = C_ACCENT;
                }
                else if (t.PersistSupported)
                {
                    _lblHookNotice.Text = L("✓ v1.06.00 已支持死区/平滑掉电持久化（升级 v1.07.00 可让帧同步与 16K 也重启有效）", "✓ v1.06.00 Flash persistence ready (update to v1.07.00 to persist Sync/16K)");
                    _lblHookNotice.ForeColor = C_ACCENT;
                }
                else
                {
                    _lblHookNotice.Text = L("当前为 v1.05.00 临时模式（刷入 v1.07.00 即可支持全量断电持久化）", "v1.05.00 live RAM mode (update to v1.07.00 for Flash persistence)");
                    _lblHookNotice.ForeColor = C_WARN;
                }
                _chkDisableRest.Enabled = _chkAngleSnap.Enabled = _chkDownshift.Enabled =
                    _sldDeadzone.Enabled = _sldLanding.Enabled = _btnRestoreSensor.Enabled =
                    _tglFrameSync.Enabled = _btnDbgRead.Enabled = _chkDbgUnlockWrite.Enabled = hookOn;
                _btnDbgWrite.Enabled = hookOn && _chkDbgUnlockWrite.Checked;

                if (hookOn)
                {
                    bool fsOn = t.FrameSyncEnabled;
                    bool ocOn = t.Is16KActive && fsOn;
                    _tglFrameSync.SetCheckedSilent(fsOn);
                    _tglOc16k.SetCheckedSilent(ocOn);
                    _tglOc16k.Enabled = fsOn;
                    _lblFsPersist.Text = isV7 ? (t.PersistFrameSyncOff ? L("● 重启保持关闭", "● Reboot: OFF") : L("● 重启保持开启", "● Reboot: ON"))
                                              : (fsOn ? L("8K 锁相中", "Locked") : L("需 v1.07 持久", "v1.07 to save"));
                    _lbl16kPersist.Text = !fsOn ? L("需先开帧同步", "Need Sync ON")
                                                : (isV7 ? (t.PersistOc16K ? L("● 重启保持 16K", "● Reboot: 16K") : L("重启为 8K", "Reboot: 8K"))
                                                        : (ocOn ? L("需 v1.07 持久", "v1.07 to save") : ""));

                    _chkDisableRest.Checked = t.DisableRest;
                    _chkAngleSnap.Checked = (t.AngleSnapping == 1);
                    _chkDownshift.Checked = t.CpiDownshift;
                    int dz = Math.Max(0, Math.Min(63, t.DeadzoneRaw));
                    _sldDeadzone.SetValueImmediate(dz);
                    _lblDzVal.Text = DescribeDeadzone(dz, _zh);
                    int lv = RegsToLandingSlider(t.Reg12_4D, t.Reg24_54);
                    _sldLanding.SetValueImmediate(lv);
                    _lblLandVal.Text = DescribeLanding(lv, _zh);

                    _selectedFpsMode = (isV7 && t.PersistActive) ? t.PersistFpsOverride : (byte)0;
                    int actFps = t.ActualSensorFps();
                    HighlightFpsButtons(hookOn && isV7, actFps);
                    _lblFpsCompare.Text = string.Format(L("实时：USB {0} Hz  →  传感器 {1} FPS", "Live: USB {0} Hz → Sensor {1} FPS"), _snap.PollingRateHz, actFps);
                    _lblFpsHint.Text = _selectedFpsMode == 0
                        ? string.Format(L("当前：跟随轮询率运行（实测 {0} FPS）· 点击上方任意档位可独立锁定并重启保持", "Mode: Following polling rate ({0} FPS live) · Click any rate above to lock independently"), actFps)
                        : string.Format(L("当前：已手动锁定（实测 {0} FPS · 重启保持）· 点右侧「恢复跟随」可回到原厂联动", "Mode: Manually locked ({0} FPS live · reboot persistent) · Click Auto to restore"), actFps);
                }
                else
                {
                    _tglOc16k.Enabled = false;
                    _lblFsPersist.Text = _lbl16kPersist.Text = "";
                    HighlightFpsButtons(false, 0);
                    _lblFpsCompare.Text = "";
                }

                _lvButtons.Items.Clear();
                if (_snap.ButtonsValid)
                {
                    string[] names = _zh
                        ? new[] { "左键", "右键", "中键", "后退侧键", "前进侧键", "DPI 键", "滚轮上", "滚轮下" }
                        : new[] { "Left Click", "Right Click", "Middle Click", "Side Back", "Side Forward", "DPI Button", "Scroll Up", "Scroll Down" };
                    for (int i = 0; i < 8; i++)
                    {
                        var it = new ListViewItem(_snap.ButtonIds[i].ToString());
                        it.SubItems.Add(i < names.Length ? names[i] : "Btn");
                        it.SubItems.Add(BitConverter.ToString(_snap.ButtonRecords[0, i]));
                        it.SubItems.Add(BitConverter.ToString(_snap.ButtonRecords[1, i]));
                        _lvButtons.Items.Add(it);
                    }
                }
            }
            finally { _loadingUi = false; }
        }

        void UpdateHistoryButtons()
        {
            _btnUndo.Enabled = _undoStack.Count > 0;
            _btnRedo.Enabled = _redoStack.Count > 0;
            _btnUndo.Text = _undoStack.Count > 0 ? string.Format("↩ 撤销({0})", _undoStack.Count) : (_zh ? "↩ 撤销" : "↩ Undo");
            _btnRedo.Text = _redoStack.Count > 0 ? string.Format("↪ 重做({0})", _redoStack.Count) : (_zh ? "↪ 重做" : "↪ Redo");
        }

        void PushHistory(string desc, DeviceSnapshot before, DeviceSnapshot after)
        {
            _undoStack.Push(new HistoryItem { Desc = desc, Before = before, After = after });
            _redoStack.Clear();
            UpdateHistoryButtons();
        }

        void PerformUndo()
        {
            if (_undoStack.Count == 0 || _previewMode || !_snap.Connected) return;
            var item = _undoStack.Pop();
            string sum;
            bool ok = _transport.ApplySnapshotDiff(_snap, item.Before, out sum);
            _redoStack.Push(item);
            ReadSnapshotAndBind();
            UpdateHistoryButtons();
            SetStatus((ok ? "↩ 已撤销：" : "⚠ 撤销部分失败：") + item.Desc + " (" + sum + ")", ok ? C_ACCENT : C_WARN);
        }

        void PerformRedo()
        {
            if (_redoStack.Count == 0 || _previewMode || !_snap.Connected) return;
            var item = _redoStack.Pop();
            string sum;
            bool ok = _transport.ApplySnapshotDiff(_snap, item.After, out sum);
            _undoStack.Push(item);
            ReadSnapshotAndBind();
            UpdateHistoryButtons();
            SetStatus((ok ? "↪ 已重做：" : "⚠ 重做部分失败：") + item.Desc + " (" + sum + ")", ok ? C_ACCENT : C_WARN);
        }

        void ApplyCurrentPage()
        {
            if (_previewMode) { SetStatus("离线预览模式下不会写入设备。", C_WARN); return; }
            if (!_snap.Connected) { SetStatus("设备未就绪，请先刷新连接。", C_ERR); return; }

            var beforeSnap = _snap.Clone();
            var log = new List<string>();
            bool allOk = true;

            if (_currentTab == 0)
            {
                if (_selectedRate == 16000)
                {
                    if (!_snap.HookActive)
                    {
                        allOk = false;
                        log.Add(L("超频16K:需刷入Livehook固件", "OC16K:Livehook required"));
                    }
                    else
                    {
                        bool rok = (_snap.PollingRateHz == 8000) || _transport.SetPollingRate(8000);
                        string ocDetail;
                        bool ocOk = rok && _transport.ApplyQuickPreset(2, _snap.Sensor.PersistSupported, out ocDetail);
                        allOk &= ocOk;
                        log.Add(L("超频16K(8K+传感器16K锁相):", "OC16K(8K+Sensor16K):") + (ocOk ? "OK" : "FAIL"));
                    }
                }
                else
                {
                    if (_selectedRate != _snap.PollingRateHz)
                    {
                        bool ok = _transport.SetPollingRate(_selectedRate);
                        allOk &= ok; log.Add(L("轮询率:", "Polling:") + (ok ? "OK" : "FAIL"));
                    }
                    // 若之前处于传感器 16K 锁相超频，切回普通 8K 时无损退回 b24:41=0x11 并清除 16K 持久化位
                    if (_selectedRate == 8000 && _snap.HookActive && _snap.Sensor.Valid && _snap.Sensor.Reg24_41 == 0x10)
                    {
                        if (_snap.Sensor.PersistSupported && _snap.Sensor.PersistOc16K)
                        {
                            var st = _snap.Sensor;
                            _transport.WritePersistentSensor(st.DisableRest, st.AngleSnapping == 1, st.CpiDownshift,
                                (byte)st.DeadzoneRaw, st.Reg12_4D, st.Reg24_54, false, !st.FrameSyncEnabled);
                        }
                        bool unOc = _transport.SpiWriteVerified(24, 0x41, 0x11);
                        allOk &= unOc; log.Add(L("退回标准8K锁相:", "8K Lock:") + (unOc ? "OK" : "FAIL"));
                    }
                }
                var stages = new List<DpiStage>();
                int act = 1;
                for (int i = 0; i < _stageCount; i++)
                {
                    if (_dpiRadios[i].Checked) act = i + 1;
                    ushort ex = (i < _snap.Stages.Count) ? _snap.Stages[i].Extra : (ushort)0;
                    stages.Add(new DpiStage { Index = i + 1, X = (int)_dpiX[i].Value, Y = (int)_dpiY[i].Value, Extra = ex });
                }
                bool dok = _transport.SetDpiStages(stages, act);
                allOk &= dok; log.Add("DPI:" + (dok ? "OK" : "FAIL"));

                bool lok = _transport.SetLod(_radLodAsym.Checked, _cmbLodPreset.SelectedIndex, _sldLodLift.Value, _sldLodLand.Value);
                allOk &= lok; log.Add("LOD:" + (lok ? "OK" : "FAIL"));

                if ((int)_numSleep.Value != _snap.SleepSeconds)
                {
                    bool sok = _transport.SetSleep((int)_numSleep.Value);
                    allOk &= sok; log.Add("休眠:" + (sok ? "OK" : "FAIL"));
                }
                if ((int)_numLowBat.Value != _snap.LowBatteryPercent)
                {
                    bool bok = _transport.SetLowBattery((int)_numLowBat.Value);
                    allOk &= bok; log.Add("低电:" + (bok ? "OK" : "FAIL"));
                }
                if (_snap.HasDongleLeds)
                {
                    bool ledOk = _transport.SetDongleLeds((byte)_cmbLeds[0].SelectedIndex, (byte)_cmbLeds[1].SelectedIndex, (byte)_cmbLeds[2].SelectedIndex);
                    allOk &= ledOk; log.Add("LED:" + (ledOk ? "OK" : "FAIL"));
                }
                if (_snap.HookActive)
                {
                    byte dz = (byte)Math.Max(0, Math.Min(63, _sldDeadzone.Value));
                    byte landA, landB;
                    LandingSliderToRegs(_sldLanding.Value, out landA, out landB);
                    bool fsOn = _tglFrameSync.Checked;
                    bool oc16k = fsOn && _tglOc16k.Checked;
                    if (_snap.Sensor.PersistSupported)
                    {
                        bool ok = _transport.WritePersistentSensor(_chkDisableRest.Checked, _chkAngleSnap.Checked, _chkDownshift.Checked, dz, landA, landB, oc16k, !fsOn, _snap.Sensor.PersistFpsOverride);
                        allOk &= ok;
                        log.Add(ok ? "传感器持久化:OK" : "传感器持久化:FAIL");
                    }
                    else
                    {
                        bool ok1 = _transport.SpiModifyBits(0, 0x40, 0x80, _chkDisableRest.Checked ? (byte)0x80 : (byte)0x00);
                        bool ok2 = _transport.SpiWriteVerified(0, 0x56, _chkAngleSnap.Checked ? (byte)0x0D : (byte)0x00);
                        bool ok3 = _transport.SpiModifyBits(5, 0x44, 0x40, _chkDownshift.Checked ? (byte)0x40 : (byte)0x00);
                        bool ok4 = _transport.SpiModifyBits(6, 0x6B, 0x3F, dz);
                        bool ok5 = _transport.WriteLandingSmoothing(landA, landB);
                        allOk &= ok1 && ok2 && ok3 && ok4 && ok5;
                        log.Add("传感器:" + ((ok1 && ok2 && ok3 && ok4 && ok5) ? "OK" : "PARTIAL"));
                    }
                }
            }
            else if (_currentTab == 1)
            {
                bool aok = _transport.SetRotationAngle(_trkAngle.Value);
                allOk &= aok; log.Add("角度:" + (aok ? "OK" : "FAIL"));

                bool dok = _transport.SetDynSensitivity(_chkDynEn.Checked, _cmbDynMode.SelectedIndex, (int)_numDynThresh.Value);
                allOk &= dok; log.Add("动态灵敏度:" + (dok ? "OK" : "FAIL"));

                if (_cmbDynMode.SelectedIndex == 3)
                {
                    bool cok = _transport.WriteCustomCurve(_curveCanvas.ExportTo250());
                    allOk &= cok; log.Add("自定义曲线:" + (cok ? "OK" : "FAIL"));
                }
            }
            else if (_currentTab == 2)
            {
                if (!_snap.HookActive) { SetStatus("未检测到 Livehook，无法写入传感器寄存器。", C_WARN); return; }
                byte dz = (byte)Math.Max(0, Math.Min(63, _sldDeadzone.Value));
                byte landA, landB;
                LandingSliderToRegs(_sldLanding.Value, out landA, out landB);
                bool fsOn = _tglFrameSync.Checked;
                bool oc16k = fsOn && _tglOc16k.Checked;

                if (_snap.Sensor.PersistSupported)
                {
                    // 保留当前的 16K、帧同步与独立传感器 FPS 状态一起写入板载 Flash（断电不丢失）
                    bool ok = _transport.WritePersistentSensor(_chkDisableRest.Checked, _chkAngleSnap.Checked, _chkDownshift.Checked, dz, landA, landB, oc16k, !fsOn, _snap.Sensor.PersistFpsOverride);
                    allOk &= ok;
                    log.Add(ok ? "板载Flash持久化+传感器生效:OK" : "持久化写入:FAIL");
                }
                else
                {
                    bool ok1 = _transport.SpiModifyBits(0, 0x40, 0x80, _chkDisableRest.Checked ? (byte)0x80 : (byte)0x00);
                    bool ok2 = _transport.SpiWriteVerified(0, 0x56, _chkAngleSnap.Checked ? (byte)0x0D : (byte)0x00);
                    bool ok3 = _transport.SpiModifyBits(5, 0x44, 0x40, _chkDownshift.Checked ? (byte)0x40 : (byte)0x00);
                    bool ok4 = _transport.SpiModifyBits(6, 0x6B, 0x3F, dz);
                    bool ok5 = _transport.WriteLandingSmoothing(landA, landB);
                    allOk &= ok1 && ok2 && ok3 && ok4 && ok5;
                    log.Add(string.Format("临时寄存器:{0}", allOk ? "OK" : "PARTIAL"));
                }
            }

            ReadSnapshotAndBind();
            if (allOk) PushHistory(string.Join(" ", log), beforeSnap, _snap.Clone());
            SetStatus((allOk ? "✓ 已应用并读回校验（可 Ctrl+Z 撤销）：" : "⚠ 部分项目未通过：") + string.Join("  ", log), allOk ? C_ACCENT : C_WARN);
        }

        void HighlightFpsButtons(bool enabled, int actualFps)
        {
            int[] fpsMap = new int[] { 0, 2000, 4000, 8000, 16000 };
            for (int i = 1; i <= 4; i++)
            {
                if (_fpsBtns[i] == null) continue;
                bool isLive = (actualFps == fpsMap[i]);
                _fpsBtns[i].Enabled = enabled;
                if (isLive)
                {
                    _fpsBtns[i].BackColor = (i == 4) ? Color.FromArgb(18, 52, 74) : Color.FromArgb(18, 56, 36);
                    _fpsBtns[i].ForeColor = (i == 4) ? Color.FromArgb(56, 189, 248) : C_ACCENT;
                }
                else
                {
                    _fpsBtns[i].BackColor = C_INPUT;
                    _fpsBtns[i].ForeColor = enabled ? C_TEXT : Color.FromArgb(95, 104, 114);
                }
            }
            if (_fpsBtns[0] != null)
            {
                bool isLocked = enabled && (_selectedFpsMode != 0);
                _fpsBtns[0].Enabled = isLocked;
                _fpsBtns[0].BackColor = isLocked ? Color.FromArgb(46, 38, 28) : Color.FromArgb(28, 33, 40);
                _fpsBtns[0].ForeColor = isLocked ? C_WARN : Color.FromArgb(90, 100, 112);
            }
        }

        void OnSensorFpsClick(byte fpsMode)
        {
            if (_presetBusy) return;
            if (_previewMode)
            {
                _selectedFpsMode = fpsMode;
                int[] map = { 8000, 2000, 4000, 8000, 16000 };
                HighlightFpsButtons(true, map[fpsMode]);
                _lblFpsCompare.Text = string.Format(L("实时：USB {0} Hz  →  传感器 {1} FPS", "Live: USB {0} Hz → Sensor {1} FPS"), _snap.PollingRateHz, map[fpsMode]);
                return;
            }
            if (!_snap.Connected || !_snap.HookActive) return;
            _presetBusy = true;
            Cursor = Cursors.WaitCursor;
            var beforeSnap = _snap.Clone();
            SetStatus(L("正在写入独立传感器内部 FPS 并重新校准模式...", "Applying independent sensor FPS..."), C_WARN);
            Application.DoEvents();
            try
            {
                // 如果用户刚在首页点了新的 USB 回报率（如 1K Hz）还没点应用，先顺手切过去再应用独立 FPS
                if (_currentTab == 0 && _selectedRate > 0 && _selectedRate <= 8000 && _selectedRate != _snap.PollingRateHz)
                {
                    _transport.SetPollingRate(_selectedRate);
                    System.Threading.Thread.Sleep(160);
                    _snap.PollingRateHz = _selectedRate;
                }
                string detail;
                bool ok = _transport.ApplySensorFpsOverride(_snap, fpsMode, _zh, out detail);
                ReadSnapshotAndBind();
                if (ok) PushHistory("传感器 FPS", beforeSnap, _snap.Clone());
                SetStatus((ok ? "✓ " : "⚠ ") + detail, ok ? C_ACCENT : C_ERR);
            }
            finally
            {
                Cursor = Cursors.Default;
                _presetBusy = false;
            }
        }

        void OnFrameSyncOr16KToggled()
        {
            if (_presetBusy) return;
            bool fsOn = _tglFrameSync.Checked;
            if (!fsOn)
            {
                _tglOc16k.SetCheckedSilent(false);
                _tglOc16k.Enabled = false;
            }
            if (_previewMode)
            {
                _tglOc16k.Enabled = fsOn;
                SetStatus(L("离线预览模式下不会写入设备。", "Preview mode — no device writes."), C_WARN);
                return;
            }
            if (!_snap.Connected || !_snap.HookActive) return;

            _presetBusy = true;
            Cursor = Cursors.WaitCursor;
            var beforeSnap = _snap.Clone();
            bool oc16k = fsOn && _tglOc16k.Checked;
            bool isV7 = ViperTransport.IsPersistV7(_snap.FirmwareVersion);
            SetStatus(L("正在切换帧同步 / 16K 状态...", "Applying Frame Sync / 16K..."), C_WARN);
            Application.DoEvents();
            try
            {
                string detail;
                bool ok = _transport.ApplyFrameSyncAnd16K(_snap.Sensor, fsOn, oc16k, isV7, _zh, out detail);
                ReadSnapshotAndBind();
                if (ok) PushHistory(fsOn ? (oc16k ? "开启 16K" : "开启帧同步") : "关闭帧同步", beforeSnap, _snap.Clone());
                SetStatus((ok ? "✓ " : "⚠ ") + detail, ok ? C_ACCENT : C_ERR);
            }
            finally
            {
                Cursor = Cursors.Default;
                _presetBusy = false;
            }
        }

        void ApplyQuickPresetClick(int presetIdx)
        {
            if (_presetBusy) return;
            if (_previewMode) { SetStatus("离线预览模式下不会写入设备。", C_WARN); return; }
            if (!_snap.Connected || !_snap.HookActive) { SetStatus("未检测到 Livehook，无法切换传感器档位。", C_WARN); return; }

            _presetBusy = true;
            Cursor = Cursors.WaitCursor;
            var beforeSnap = _snap.Clone();
            string[] names = { "① 原厂默认", "② 8K 极脆跟手", "③ 16K 高频跟手", "④ 自由高响应" };
            SetStatus("正在切换至 " + names[presetIdx] + " ...", C_WARN);
            Application.DoEvents();
            try
            {
                string detail;
                bool ok = _transport.ApplyQuickPreset(presetIdx, _snap.Sensor.PersistSupported, out detail);
                ReadSnapshotAndBind();
                if (ok) PushHistory("切至 " + names[presetIdx], beforeSnap, _snap.Clone());
                SetStatus((ok ? "✓ " : "⚠ ") + detail, ok ? C_ACCENT : C_ERR);
            }
            finally
            {
                Cursor = Cursors.Default;
                _presetBusy = false;
            }
        }

        void RestoreSensorBaseline()
        {
            if (_previewMode || !_snap.HookActive) return;
            var beforeSnap = _snap.Clone();
            bool ok = _transport.RestoreStock8kSensorBaseline();
            ReadSnapshotAndBind();
            if (ok) PushHistory("恢复 V4 原厂 8K 传感器基线", beforeSnap, _snap.Clone());
            SetStatus(ok ? "✓ 已一键恢复 V4 原厂 8K 传感器基线并清除持久覆盖（可 Ctrl+Z 撤销）！" : "⚠ 恢复基线时发生读写错误，请重试。", ok ? C_ACCENT : C_ERR);
        }

        void ExportProfile()
        {
            using (var sfd = new SaveFileDialog { Filter = "Viper V4 Profile (*.v4p)|*.v4p", FileName = "viper_v4_pro.v4p" })
            {
                if (sfd.ShowDialog() != DialogResult.OK) return;
                string txt = ViperTransport.SerializeProfile(_snap);
                string tmp = sfd.FileName + ".tmp";
                File.WriteAllText(tmp, txt, Encoding.UTF8);
                ViperTransport.ParseProfile(File.ReadAllText(tmp, Encoding.UTF8));
                if (File.Exists(sfd.FileName)) File.Delete(sfd.FileName);
                File.Move(tmp, sfd.FileName);
                SetStatus("✓ 已安全导出配置至 " + Path.GetFileName(sfd.FileName), C_ACCENT);
            }
        }

        void ImportProfile()
        {
            using (var ofd = new OpenFileDialog { Filter = "Viper V4 Profile (*.v4p)|*.v4p" })
            {
                if (ofd.ShowDialog() != DialogResult.OK) return;
                try
                {
                    var loaded = ViperTransport.ParseProfile(File.ReadAllText(ofd.FileName, Encoding.UTF8));
                    loaded.Connected = _snap.Connected;
                    loaded.Pid = _snap.Pid;
                    loaded.FirmwareVersion = _snap.FirmwareVersion;
                    loaded.HookActive = _snap.HookActive;
                    loaded.Sensor = _snap.Sensor;
                    loaded.ButtonsValid = _snap.ButtonsValid;
                    loaded.ButtonIds = _snap.ButtonIds;
                    loaded.ButtonRecords = _snap.ButtonRecords;
                    _snap = loaded;
                    BindSnapshotToUi();
                    SetStatus("✓ 已载入配置草稿（请核对后点击「应用当前页修改」写入设备）。", C_ACCENT);
                }
                catch (Exception ex) { SetStatus("导入失败：" + ex.Message, C_ERR); }
            }
        }

        void ToggleRawInput(bool enable)
        {
            var rid = new RAWINPUTDEVICE[] {
                new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x02, Flags = enable ? 0u : 1u, Target = enable ? Handle : IntPtr.Zero }
            };
            RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
            _lastQpc = 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_INPUT && _chkRawMeasure != null && _chkRawMeasure.Checked)
            {
                uint sz = 0;
                uint hdrSize = (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER));
                GetRawInputData(m.LParam, RID_INPUT, IntPtr.Zero, ref sz, hdrSize);
                if (sz > 0)
                {
                    long now = Stopwatch.GetTimestamp();
                    if (_lastQpc != 0)
                    {
                        double us = (now - _lastQpc) * 1000000.0 / Stopwatch.Frequency;
                        if (us >= 25.0 && us <= 2500.0)
                        {
                            _recentIntervalsUs.Add(us);
                            if (_recentIntervalsUs.Count > 400) _recentIntervalsUs.RemoveAt(0);
                            _timingGraph.AddSample(us);
                            _totalPackets++;
                        }
                    }
                    _lastQpc = now;
                }
            }
            base.WndProc(ref m);
        }

        void RefreshTimingUi()
        {
            if (_currentTab != 3 || _recentIntervalsUs.Count < 4) return;
            double sum = 0;
            int n = _recentIntervalsUs.Count;
            for (int i = 0; i < n; i++) sum += _recentIntervalsUs[i];
            double avg = sum / n;
            double varSum = 0;
            for (int i = 0; i < n; i++) { double d = _recentIntervalsUs[i] - avg; varSum += d * d; }
            double std = Math.Sqrt(varSum / n);
            double hz = avg > 0 ? 1000000.0 / avg : 0;
            if (hz > _peakHz && hz <= 9000) _peakHz = hz;
            _lblRawStats.Text = string.Format(
                L("当前: {0:F0} Hz | 峰值: {1:F0} Hz | 平均间隔: {2:F1} µs | 抖动(StdDev): {3:F1} µs | 样本: {4}",
                  "Live: {0:F0} Hz | Peak: {1:F0} Hz | Avg: {2:F1} µs | Jitter(StdDev): {3:F1} µs | Samples: {4}"),
                hz, _peakHz, avg, std, _totalPackets);
            _timingGraph.Invalidate();
        }

        Label MakeBadge(string txt, Point loc, Color bg, Color fg)
        {
            return new Label
            {
                Text = txt, Location = loc, AutoSize = true, BackColor = bg, ForeColor = fg,
                Padding = new Padding(8, 4, 8, 4), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
        }

        Button MakeMiniBtn(string txt, Point loc, int w)
        {
            var b = new Button
            {
                Text = txt, Location = loc, Size = new Size(w, 30),
                BackColor = C_INPUT, ForeColor = C_TEXT, FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 8.6f), Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(56, 66, 80);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        NumericUpDown MakeNum(int min, int max, int val, int inc, Point loc, int w)
        {
            return new NumericUpDown
            {
                Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, val)), Increment = inc,
                Location = loc, Width = w, BackColor = C_INPUT, ForeColor = C_TEXT, BorderStyle = BorderStyle.FixedSingle
            };
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _transport.Dispose();
            base.OnFormClosed(e);
        }
    }
}
