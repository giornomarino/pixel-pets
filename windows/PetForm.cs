using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace PixelPets
{
    [DataContract]
    internal sealed class UserSettings
    {
        [DataMember(Name = "x")] public double? X { get; set; }
        [DataMember(Name = "y")] public double? Y { get; set; }
        [DataMember(Name = "walking")] public bool? Walking { get; set; }
        [DataMember(Name = "alwaysOnTop")] public bool? AlwaysOnTop { get; set; }
        [DataMember(Name = "opacity")] public double? Opacity { get; set; }
        [DataMember(Name = "nextStyle")] public string NextStyle { get; set; }
    }

    internal static class NativeMethods
    {
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TRANSPARENT = 0x00000020;

        public const int GWL_EXSTYLE = -20;
        public const int ULW_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        public const int WM_POWERBROADCAST = 0x0218;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;
        public const int DEVICE_NOTIFY_WINDOW_HANDLE = 0;

        public static readonly Guid GUID_CONSOLE_DISPLAY_STATE =
            new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOACTIVATE = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int Width;
            public int Height;
            public SIZE(int w, int h) { Width = w; Height = h; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr RegisterPowerSettingNotification(
            IntPtr hRecipient, ref Guid powerSettingGuid, int flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterPowerSettingNotification(IntPtr handle);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SwitchDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseDesktop(IntPtr hDesktop);

        public static bool IsSessionUnlocked()
        {
            const uint DESKTOP_SWITCHDESKTOP = 0x0100;
            IntPtr desktop = OpenInputDesktop(0, false, DESKTOP_SWITCHDESKTOP);
            if (desktop == IntPtr.Zero) return false;
            try
            {
                return SwitchDesktop(desktop);
            }
            finally
            {
                CloseDesktop(desktop);
            }
        }
    }

    public sealed class PetForm : Form
    {
        private const int ExpandedStageSize = 620;

        private enum MotionKind { Jump, Center, Change }

        private sealed class Motion
        {
            public MotionKind Kind;
            public DateTime Start;
            public PointD Origin;
            public PointD Target;
            public double Duration;
        }

        private readonly SpriteCatalog _catalog;
        private readonly PetModel _model;
        private readonly bool _selfTest;
        private readonly Timer _timer;
        private readonly NotifyIcon _trayIcon;
        private readonly Icon _appIcon;
        private readonly string _settingsPath;

        private bool _walking = true;
        private bool _alwaysOnTop = true;
        private double _petOpacity = 1.0;
        private double _direction = 1.0;

        private bool _dragging;
        private Point _dragMouseStart;
        private PointD _dragOrigin;

        private int _tick;
        private double _scale = 1.0;
        private double _angleRad;
        private double _heart;
        private double _magic;

        private DateTime _lastTick = DateTime.UtcNow;
        private bool _displayAwake = true;
        private IntPtr _powerNotifyHandle = IntPtr.Zero;

        private HourlySchedule _schedule;
        private bool _hourlyVisible;
        private bool _hasAppearedHourly;

        private Motion _animation;
        private bool _changedDuringMotion;
        private bool _ignoringMouse;

        private static readonly RectangleF[] HeartRects =
        {
            new RectangleF(3, 0, 4, 3),
            new RectangleF(10, 0, 4, 3),
            new RectangleF(1, 2, 15, 4),
            new RectangleF(3, 6, 11, 2),
            new RectangleF(5, 8, 7, 2),
            new RectangleF(7, 10, 3, 2)
        };

        private static readonly string[] MagicColors = { "#A855F7", "#67E8F9", "#FDE047", "#F472B6" };

        public PetForm(SpriteCatalog catalog, bool hourly, bool selfTest)
        {
            _catalog = catalog;
            _selfTest = selfTest;

            string appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PixelPets");
            _settingsPath = Path.Combine(appData, "settings.json");

            _appIcon = LoadEmbeddedIcon();

            RectD primaryWork = GetPrimaryWorkArea();
            var startPos = new PointD(primaryWork.Right - PetModel.PetWidth - 28.0, primaryWork.Bottom - PetModel.PetHeight - 8.0);
            _model = new PetModel(startPos, PetStyle.GrayCat);

            if (!selfTest)
            {
                LoadSettings();
            }

            if (hourly)
            {
                _schedule = new HourlySchedule(DateTime.UtcNow);
            }

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = _alwaysOnTop;
            Text = "Pixel Pets";
            Icon = _appIcon;
            Size = new Size((int)PetModel.PetWidth, (int)PetModel.PetHeight);

            if (!selfTest)
            {
                _trayIcon = new NotifyIcon
                {
                    Icon = _appIcon ?? SystemIcons.Application,
                    Text = "Pixel Pets",
                    Visible = true,
                    ContextMenuStrip = BuildMenu()
                };
            }

            _timer = new Timer { Interval = 33 }; // ~30 FPS
            _timer.Tick += OnTick;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW;
                if (_alwaysOnTop)
                {
                    cp.ExStyle |= NativeMethods.WS_EX_TOPMOST;
                }
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Guid displayGuid = NativeMethods.GUID_CONSOLE_DISPLAY_STATE;
            _powerNotifyHandle = NativeMethods.RegisterPowerSettingNotification(
                Handle, ref displayGuid, NativeMethods.DEVICE_NOTIFY_WINDOW_HANDLE);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SyncWindow();
            if (_schedule != null)
            {
                Hide();
            }
            if (!_selfTest)
            {
                _lastTick = DateTime.UtcNow;
                _timer.Start();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_POWERBROADCAST &&
                m.WParam.ToInt64() == NativeMethods.PBT_POWERSETTINGCHANGE &&
                m.LParam != IntPtr.Zero)
            {
                // POWERBROADCAST_SETTING: Guid (16 bytes) + DWORD DataLength (4 bytes) + Data (4 bytes)
                int state = Marshal.ReadInt32(m.LParam, 20);
                _displayAwake = state != 0;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_animation != null) return;

            if (e.Button == MouseButtons.Right)
            {
                var menu = BuildMenu();
                menu.Show(Cursor.Position);
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                if (e.Clicks >= 2)
                {
                    StartJump();
                    return;
                }

                _dragging = true;
                _dragMouseStart = Cursor.Position;
                _dragOrigin = _model.Position;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;

            Point mouse = Cursor.Position;
            var point = new PointD(
                _dragOrigin.X + (mouse.X - _dragMouseStart.X),
                _dragOrigin.Y + (mouse.Y - _dragMouseStart.Y));
            _model.Drag(point, GetWorkAreaFor(point));
            SyncWindow();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging || e.Button != MouseButtons.Left) return;

            _dragging = false;
            Capture = false;

            RectD area = GetWorkAreaFor(_model.Position);
            switch (_model.Drop(area))
            {
                case DropAction.Settled:
                    SyncWindow();
                    SaveSettings();
                    break;
                case DropAction.SwitchPet:
                    StartMotion(MotionKind.Change, _model.Position, 0.8);
                    break;
                case DropAction.ReturnToCenter:
                    StartMotion(MotionKind.Center, PetModel.Center(area), 0.9);
                    break;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            if (_animation != null)
            {
                _model.Position = _animation.Target;
            }
            SaveSettings();
            if (_powerNotifyHandle != IntPtr.Zero)
            {
                NativeMethods.UnregisterPowerSettingNotification(_powerNotifyHandle);
                _powerNotifyHandle = IntPtr.Zero;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            _appIcon?.Dispose();
            base.OnFormClosing(e);
        }

        private void StartJump()
        {
            _model.ResetPose();
            StartMotion(MotionKind.Jump, _model.Position, 2.4);
        }

        private void StartMotion(MotionKind kind, PointD target, double duration)
        {
            if (_animation != null) return;
            _dragging = false;
            Capture = false;
            _animation = new Motion
            {
                Kind = kind,
                Start = DateTime.UtcNow,
                Origin = _model.Position,
                Target = target,
                Duration = duration
            };
            SetMouseIgnore(true);
            SyncWindow();
        }

        private void StopMotion()
        {
            if (_animation != null)
            {
                _model.Position = _animation.Target;
            }
            _animation = null;
            _changedDuringMotion = false;
            _scale = 1.0;
            _angleRad = 0.0;
            _heart = 0.0;
            _magic = 0.0;
            SetMouseIgnore(false);
            SyncWindow();
        }

        private void SetMouseIgnore(bool ignore)
        {
            if (_ignoringMouse == ignore || !IsHandleCreated) return;
            _ignoringMouse = ignore;
            int exStyle = NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE);
            if (ignore)
                exStyle |= NativeMethods.WS_EX_TRANSPARENT;
            else
                exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
            NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE, exStyle);
        }

        private void OnTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = Math.Max(0.0, Math.Min(0.1, (now - _lastTick).TotalSeconds));
            _lastTick = now;

            bool interactive = _displayAwake && NativeMethods.IsSessionUnlocked();

            if (_schedule != null)
            {
                bool visible = _schedule.Update(now, interactive);
                if (visible != _hourlyVisible)
                {
                    _hourlyVisible = visible;
                    if (visible)
                    {
                        if (_hasAppearedHourly)
                        {
                            _model.Style = _model.Style.Next();
                        }
                        _hasAppearedHourly = true;
                        SaveSettings();
                        RefreshTrayMenu();
                        Show();
                        SyncWindow();
                    }
                    else
                    {
                        _dragging = false;
                        StopMotion();
                        Hide();
                    }
                }
                if (!visible) return;
            }

            if (!interactive) return;

            _tick++;

            if (_animation != null)
            {
                double t = Math.Min(1.0, (now - _animation.Start).TotalSeconds / _animation.Duration);
                double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
                RectD area = GetWorkAreaFor(_animation.Origin);

                switch (_animation.Kind)
                {
                    case MotionKind.Jump:
                        if (t < 0.2)
                        {
                            _heart = Math.Min(1.2, t * 6.0);
                        }
                        else
                        {
                            _heart = 0.0;
                            double phase = (t - 0.2) / 0.8;
                            double height = Math.Max(0.0, _animation.Origin.Y - area.Top - PetModel.PetHeight * 0.5);
                            _model.Position.Y = _animation.Origin.Y - Math.Sin(Math.PI * phase) * height;
                            _scale = 1.0 + Math.Sin(Math.PI * phase);
                            _angleRad = phase < 0.5 ? 0.0 : (phase - 0.5) * 4.0 * Math.PI;
                        }
                        break;

                    case MotionKind.Center:
                        _model.Position.X = _animation.Origin.X + (_animation.Target.X - _animation.Origin.X) * eased;
                        _model.Position.Y = _animation.Origin.Y + (_animation.Target.Y - _animation.Origin.Y) * eased - Math.Sin(Math.PI * t) * 60.0;
                        _angleRad = t * 2.0 * Math.PI;
                        break;

                    case MotionKind.Change:
                        _magic = Math.Sin(Math.PI * t);
                        _scale = Math.Max(0.05, Math.Abs(2.0 * t - 1.0));
                        if (t >= 0.5 && !_changedDuringMotion)
                        {
                            _model.Style = _model.Style.Next();
                            _changedDuringMotion = true;
                            RefreshTrayMenu();
                            SaveSettings();
                        }
                        break;
                }

                if (t >= 1.0)
                {
                    _model.Position = _animation.Target;
                    StopMotion();
                    SaveSettings();
                }
            }
            else if (_walking && !_dragging && _model.Pose == BottomPose.None)
            {
                if (_tick % 270 < 210)
                {
                    _model.Position.X += _direction * dt * 24.0;
                    RectD area = GetWorkAreaFor(_model.Position);
                    if (_model.Position.X <= area.Left) _direction = 1.0;
                    if (_model.Position.X + PetModel.PetWidth >= area.Right) _direction = -1.0;
                    _model.ClampTo(area);
                }
            }

            SyncWindow();
        }

        private void SyncWindow()
        {
            if (!IsHandleCreated) return;

            int stageW = _animation == null ? (int)PetModel.PetWidth : ExpandedStageSize;
            int stageH = _animation == null ? (int)PetModel.PetHeight : ExpandedStageSize;
            int offsetX = (stageW - (int)PetModel.PetWidth) / 2;
            int offsetY = (stageH - (int)PetModel.PetHeight) / 2;

            int winX = (int)Math.Round(_model.Position.X) - offsetX;
            int winY = (int)Math.Round(_model.Position.Y) - offsetY;

            using (Bitmap bmp = RenderFrame(stageW, stageH, _model.Style, _model.Pose))
            {
                ApplyLayeredBitmap(bmp, winX, winY, _petOpacity);
            }
        }

        internal Bitmap RenderFrame(int width, int height, PetStyle style, BottomPose pose)
        {
            var bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.None;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                GraphicsState state = g.Save();
                g.TranslateTransform(width / 2f, height / 2f);
                if (Math.Abs(_angleRad) > 1e-6)
                {
                    g.RotateTransform((float)(_angleRad * 180.0 / Math.PI));
                }
                if (Math.Abs(_scale - 1.0) > 1e-6)
                {
                    g.ScaleTransform((float)_scale, (float)_scale);
                }
                g.TranslateTransform((float)(-PetModel.PetWidth / 2.0), (float)(-PetModel.PetHeight / 2.0));

                bool blink = (_tick % 150) >= 145;
                int tail = (_tick / 15) % 2;
                bool lookRight = (_tick % 100) >= 50;

                List<PixelRect> rects = _catalog.GetRectangles(style, tail, blink, pose, lookRight);
                foreach (var r in rects)
                {
                    using (var brush = new SolidBrush(ResolveColor(r.Color)))
                    {
                        g.FillRectangle(brush, (float)r.X, (float)r.Y, (float)r.Width, (float)r.Height);
                    }
                }
                g.Restore(state);

                float offsetY = (float)((height - PetModel.PetHeight) / 2.0);
                if (_heart > 0.0)
                {
                    using (var brush = new SolidBrush(ResolveColor("Red")))
                    {
                        foreach (var r in HeartRects)
                        {
                            float hx = (float)(width / 2.0 + (r.X - 8.5) * 6.0 * _heart);
                            float hy = (float)(offsetY - 60.0 + r.Y * 6.0 * _heart);
                            g.FillRectangle(brush, hx, hy, (float)(r.Width * 6.0 * _heart), (float)(r.Height * 6.0 * _heart));
                        }
                    }
                }

                if (_magic > 0.0)
                {
                    int alpha = (int)Math.Round(PetModel.Clamp(_magic, 0.0, 1.0) * 255.0);
                    for (int i = 0; i < 12; i++)
                    {
                        double rad = i * Math.PI / 6.0 + _tick * 0.08;
                        Color baseColor = ResolveColor(MagicColors[i % MagicColors.Length]);
                        using (var brush = new SolidBrush(Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B)))
                        {
                            float mx = (float)(width / 2.0 + Math.Cos(rad) * 115.0 * _magic);
                            float my = (float)(height / 2.0 + Math.Sin(rad) * 115.0 * _magic);
                            g.FillRectangle(brush, mx - 9f, my - 3f, 18f, 6f);
                            g.FillRectangle(brush, mx - 3f, my - 9f, 6f, 18f);
                        }
                    }
                }
            }
            return bmp;
        }

        private Color ResolveColor(string key)
        {
            if (string.IsNullOrEmpty(key)) return Color.Transparent;
            if (key.StartsWith("#", StringComparison.Ordinal) && key.Length == 7 &&
                int.TryParse(key.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
            {
                return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            }
            if (_catalog.Palette.TryGetValue(key, out int[] c) && c != null && c.Length == 4)
            {
                return Color.FromArgb(c[0], c[1], c[2], c[3]);
            }
            return Color.Transparent;
        }

        private void ApplyLayeredBitmap(Bitmap bitmap, int x, int y, double opacity)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;
            try
            {
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                var size = new NativeMethods.SIZE(bitmap.Width, bitmap.Height);
                var pointSource = new NativeMethods.POINT(0, 0);
                var topPos = new NativeMethods.POINT(x, y);
                var blend = new NativeMethods.BLENDFUNCTION
                {
                    BlendOp = NativeMethods.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = (byte)Math.Round(PetModel.Clamp(opacity, 0.2, 1.0) * 255.0),
                    AlphaFormat = NativeMethods.AC_SRC_ALPHA
                };

                NativeMethods.UpdateLayeredWindow(
                    Handle, screenDc, ref topPos, ref size, memDc, ref pointSource,
                    0, ref blend, NativeMethods.ULW_ALPHA);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
                NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip();

            var header = new ToolStripMenuItem("Pixel Pet · " + _model.Style.Title()) { Enabled = false };
            menu.Items.Add(header);
            menu.Items.Add(new ToolStripSeparator());

            var walkItem = new ToolStripMenuItem("散步") { Checked = _walking };
            walkItem.Click += (s, e) => { _walking = !_walking; RefreshTrayMenu(); SaveSettings(); };
            menu.Items.Add(walkItem);

            var topItem = new ToolStripMenuItem("保持置顶") { Checked = _alwaysOnTop };
            topItem.Click += (s, e) =>
            {
                _alwaysOnTop = !_alwaysOnTop;
                TopMost = _alwaysOnTop;
                if (IsHandleCreated)
                {
                    NativeMethods.SetWindowPos(
                        Handle,
                        _alwaysOnTop ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
                RefreshTrayMenu();
                SaveSettings();
            };
            menu.Items.Add(topItem);

            var styleMenu = new ToolStripMenuItem("切换宠物");
            foreach (PetStyle st in PetStyleInfo.All)
            {
                PetStyle captured = st;
                var item = new ToolStripMenuItem(st.Title()) { Checked = (st == _model.Style) };
                item.Click += (s, e) =>
                {
                    StopMotion();
                    _model.Style = captured;
                    RefreshTrayMenu();
                    SyncWindow();
                    SaveSettings();
                };
                styleMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(styleMenu);

            var opacityMenu = new ToolStripMenuItem("透明度");
            foreach (int pct in new[] { 100, 80, 60, 40, 20 })
            {
                int capturedPct = pct;
                var item = new ToolStripMenuItem(pct + "%")
                {
                    Checked = Math.Abs(_petOpacity * 100.0 - pct) < 1.0
                };
                item.Click += (s, e) =>
                {
                    _petOpacity = capturedPct / 100.0;
                    RefreshTrayMenu();
                    SyncWindow();
                    SaveSettings();
                };
                opacityMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(opacityMenu);

            var homeItem = new ToolStripMenuItem("回到右下角");
            homeItem.Click += (s, e) =>
            {
                StopMotion();
                _model.ResetPose();
                RectD area = GetWorkAreaFor(_model.Position);
                _model.Position = new PointD(area.Right - PetModel.PetWidth - 28.0, area.Bottom - PetModel.PetHeight - 8.0);
                _model.ClampTo(area);
                SyncWindow();
                SaveSettings();
            };
            menu.Items.Add(homeItem);

            var hourlyItem = new ToolStripMenuItem("每小时出现 30 秒") { Checked = (_schedule != null) };
            hourlyItem.Click += (s, e) =>
            {
                StopMotion();
                _dragging = false;
                if (_schedule == null)
                {
                    SaveSettings();
                    _schedule = new HourlySchedule(DateTime.UtcNow);
                    _hourlyVisible = false;
                    _hasAppearedHourly = false;
                    Hide();
                }
                else
                {
                    _schedule = null;
                    _hourlyVisible = false;
                    Show();
                    SyncWindow();
                }
                RefreshTrayMenu();
            };
            menu.Items.Add(hourlyItem);

            menu.Items.Add(new ToolStripSeparator());

            var quitItem = new ToolStripMenuItem("退出");
            quitItem.Click += (s, e) => Close();
            menu.Items.Add(quitItem);

            return menu;
        }

        private void RefreshTrayMenu()
        {
            if (_trayIcon != null)
            {
                _trayIcon.ContextMenuStrip = BuildMenu();
                _trayIcon.Text = "Pixel Pet · " + _model.Style.Title();
            }
        }

        private static RectD GetPrimaryWorkArea()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            return new RectD(wa.X, wa.Y, wa.Width, wa.Height);
        }

        private static RectD GetWorkAreaFor(PointD pos)
        {
            var center = new Point(
                (int)Math.Round(pos.X + PetModel.PetWidth / 2.0),
                (int)Math.Round(pos.Y + PetModel.PetHeight / 2.0));
            Rectangle wa = Screen.FromPoint(center).WorkingArea;
            return new RectD(wa.X, wa.Y, wa.Width, wa.Height);
        }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    using (FileStream stream = File.OpenRead(_settingsPath))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(UserSettings));
                        var s = (UserSettings)serializer.ReadObject(stream);
                        if (s != null)
                        {
                            if (s.Walking.HasValue) _walking = s.Walking.Value;
                            if (s.AlwaysOnTop.HasValue) _alwaysOnTop = s.AlwaysOnTop.Value;
                            if (s.Opacity.HasValue) _petOpacity = PetModel.Clamp(s.Opacity.Value, 0.2, 1.0);
                            if (!string.IsNullOrEmpty(s.NextStyle) && PetStyleInfo.TryParse(s.NextStyle, out PetStyle parsed))
                            {
                                _model.Style = parsed;
                            }
                            if (s.X.HasValue && s.Y.HasValue && !double.IsNaN(s.X.Value) && !double.IsNaN(s.Y.Value))
                            {
                                _model.Position = new PointD(s.X.Value, s.Y.Value);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore corrupt settings and use defaults.
            }

            _model.ClampTo(GetWorkAreaFor(_model.Position));
            SaveSettings();
        }

        private void SaveSettings()
        {
            if (_selfTest) return;
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var data = new UserSettings
                {
                    X = Math.Round(_model.Position.X, 1),
                    Y = Math.Round(_model.Position.Y, 1),
                    Walking = _walking,
                    AlwaysOnTop = _alwaysOnTop,
                    Opacity = Math.Round(_petOpacity, 2),
                    NextStyle = _model.Style.Next().Key()
                };
                using (FileStream stream = File.Create(_settingsPath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(UserSettings));
                    serializer.WriteObject(stream, data);
                }
            }
            catch
            {
                // Settings persistence is best-effort.
            }
        }

        private static Icon LoadEmbeddedIcon()
        {
            try
            {
                Assembly asm = typeof(PetForm).Assembly;
                using (Stream stream = asm.GetManifestResourceStream("PixelPet.ico"))
                {
                    if (stream != null) return new Icon(stream);
                }
            }
            catch
            {
                // Fall back to default icon.
            }
            return null;
        }

        public static int RunSelfTest(SpriteCatalog catalog)
        {
            using (var form = new PetForm(catalog, hourly: false, selfTest: true))
            {
                form.Show();
                foreach (PetStyle style in PetStyleInfo.All)
                {
                    foreach (BottomPose pose in new[] { BottomPose.None, BottomPose.Rest, BottomPose.Peek })
                    {
                        using (Bitmap bmp = form.RenderFrame((int)PetModel.PetWidth, (int)PetModel.PetHeight, style, pose))
                        {
                            bool hasPixel = false;
                            for (int y = 0; y < bmp.Height && !hasPixel; y += 3)
                            {
                                for (int x = 0; x < bmp.Width; x += 3)
                                {
                                    if (bmp.GetPixel(x, y).A > 0)
                                    {
                                        hasPixel = true;
                                        break;
                                    }
                                }
                            }
                            if (!hasPixel)
                            {
                                Console.Error.WriteLine("Self-test failed: empty bitmap for " + style + " / " + pose);
                                return 1;
                            }
                        }
                    }
                }
                form.Hide();
                form.Show();
                form.Close();
            }
            Console.WriteLine("PASS: 18 WinForms sprite renders and window show/hide/close");
            return 0;
        }
    }
}
