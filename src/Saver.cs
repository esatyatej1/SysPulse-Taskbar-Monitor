// Copyright (c) 2026 Satya Tej Enumula. See LICENSE-WALLPAPER.md: the credit shown on screen must stay.
// The SysPulse screen saver: the same picture as the live wallpaper, filling the screen.
// Windows starts it, and Windows locks the PC when it closes. SysPulse never handles sign-in itself.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SysPulse
{
    // ---------------------------------------------------------------- the Windows screen saver setting

    static class Saver
    {
        const string DesktopKey = @"Control Panel\Desktop", OwnKey = @"Software\SysPulse", Before = "PreviousScreenSaver";
        static readonly string[] Names = { "SCRNSAVE.EXE", "ScreenSaveActive", "ScreenSaverIsSecure", "ScreenSaveTimeOut" };

        // Windows lists only .scr files as screen savers, so this is a copy of the app under that name.
        static string ScrFile { get { return Path.Combine(Path.GetDirectoryName(Installer.SelfPath), "SysPulse.scr"); } }
        static string Shortcut
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Lock with SysPulse.lnk"); }
        }

        static string Read(string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(DesktopKey))
                return k == null ? "" : Convert.ToString(k.GetValue(name, ""), CultureInfo.InvariantCulture);
        }

        /// True while SysPulse is the chosen screen saver. By file name only, as Windows may store a shortened path.
        static bool Chosen { get { return Read(Names[0]).EndsWith("SysPulse.scr", StringComparison.OrdinalIgnoreCase); } }

        /// Minutes without input before it starts; 0 while SysPulse is not the screen saver.
        public static int Minutes
        {
            get
            {
                int seconds;
                if (!Chosen || Read(Names[1]) == "0") return 0;
                return int.TryParse(Read(Names[3]), out seconds) ? Math.Max(1, seconds / 60) : 0;
            }
        }

        public static void TurnOn(int minutes)
        {
            File.Copy(Installer.SelfPath, ScrFile, true);
            string path = ShortPath(ScrFile);
            if (!Chosen)
                using (var own = Registry.CurrentUser.CreateSubKey(OwnKey))
                    own.SetValue(Before, Array.ConvertAll(Names, Read), RegistryValueKind.MultiString);
            Apply(path, "1", "1", (minutes * 60).ToString(CultureInfo.InvariantCulture));
            Installer.MakeShortcut(Shortcut, Installer.SelfPath, "--lock", "Lock this PC and show the SysPulse screen saver");
        }

        /// Puts back the screen saver settings from before SysPulse, unless another one has been chosen since.
        public static void TurnOff()
        {
            using (var own = Registry.CurrentUser.OpenSubKey(OwnKey))
            {
                var old = own == null ? null : own.GetValue(Before) as string[];
                if (Chosen)
                {
                    if (old != null && old.Length == Names.Length) Apply(old[0], old[1], old[2], old[3]);
                    else Apply("", "1", "", "");
                }
            }
            using (var own = Registry.CurrentUser.OpenSubKey(OwnKey, true)) if (own != null) own.DeleteValue(Before, false); // the other choices stay
            File.Delete(Shortcut);
            File.Delete(ScrFile);
        }

        /// Windows runs the screen saver without quotes around its path. For "C:\Users\First Last\..." it then tries a file named
        /// C:\Users\First, if there is one, and gives up (Application event 4006). The short form has no space.
        static string ShortPath(string path)
        {
            if (path.IndexOf(' ') < 0) return path;
            var s = new StringBuilder(300);
            return GetShortPathName(path, s, s.Capacity) > 0 ? s.ToString() : path;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetShortPathName(string path, StringBuilder s, int size);

        /// After an update, brings the copy up to date.
        public static void Refresh(string exe)
        {
            string scr = Path.ChangeExtension(exe, ".scr");
            if (!File.Exists(scr)) return;
            string old = scr + ".old";
            try { File.Delete(old); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            try { File.Copy(exe, scr, true); }
            catch (IOException)
            {
                // The screen saver is showing right now. A running file cannot be replaced, but it can be moved aside.
                File.Move(scr, old);
                File.Copy(exe, scr);
            }
        }

        static void Apply(string file, string active, string secure, string timeout)
        {
            var values = new[] { file, active, secure, timeout };
            // Tells Windows straight away, then writes the exact values, including "not set".
            int seconds;
            SystemParametersInfo(0x0F, int.TryParse(timeout, out seconds) ? seconds : 0, IntPtr.Zero, 3);
            SystemParametersInfo(0x77, secure == "1" ? 1 : 0, IntPtr.Zero, 3);
            SystemParametersInfo(0x11, active == "0" ? 0 : 1, IntPtr.Zero, 3);
            using (var k = Registry.CurrentUser.CreateSubKey(DesktopKey))
                for (int i = 0; i < Names.Length; i++)
                    if (values[i].Length > 0) k.SetValue(Names[i], values[i]);
                    else k.DeleteValue(Names[i], false);
        }

        /// Asks Windows to start its screen saver now. Windows, not SysPulse, then locks the PC.
        public static void Lock() { SendMessage(GetDesktopWindow(), 0x112, new IntPtr(0xF140), IntPtr.Zero); }

        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int value, IntPtr p, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);

        // ---- running as the screen saver

        /// Windows passes /s to run, /p and a window to draw the small preview in, and /c or nothing for settings.
        public static int Run(string[] args)
        {
            string first = args.Length > 0 ? args[0].ToLowerInvariant() : "/c";
            string mode = first.Length > 1 ? first.Substring(1, 1) : "";
            if (mode == "s") return RunFullScreen();
            if (mode == "p")
            {
                string handle = first.Length > 3 ? first.Substring(3) : args.Length > 1 ? args[1] : "";
                long h;
                return long.TryParse(handle, out h) ? RunPreview(new IntPtr(h)) : 1;
            }
            FluentDialog.Tell("SysPulse screen saver", "To change when it starts, right-click SysPulse and choose Screen saver.");
            return 0;
        }

        static int RunFullScreen()
        {
            bool isNew;
            using (var mutex = new Mutex(true, @"Local\SysPulse.Saver", out isNew))
            {
                if (!isNew) return 0;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var screens = new List<Native.RECT>();
                Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, ref Native.RECT r, IntPtr p) { screens.Add(r); return true; }, IntPtr.Zero);
                var windows = new List<SaverWindow>();
                foreach (var r in screens)
                {
                    bool primary = r.Left == 0 && r.Top == 0; // Windows puts the main display at 0,0
                    var w = new SaverWindow(r, primary);
                    windows.Add(w);
                    w.Show();
                    if (primary) w.Activate();
                }
                using (Feed(app.Dispatcher, windows.ConvertAll(w => w.Picture))) app.Run();
                foreach (var w in windows) w.Picture.Dispose();
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        static int RunPreview(IntPtr parent)
        {
            Native.RECT r;
            if (!GetClientRect(parent, out r)) return 1;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var source = new HwndSource(new HwndSourceParameters("SysPulse preview", r.Right, r.Bottom)
            {
                ParentWindow = parent, WindowStyle = 0x50000000 // child, visible
            });
            var picture = new SaverPicture(source.Handle, r.Right, r.Bottom, 1080.0 / Math.Max(1, r.Bottom), true,
                scene => source.RootVisual = new Viewbox { Child = scene, Stretch = Stretch.Fill });
            // Ends with the settings window, which does not always tell its previews that it has closed.
            var watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            watch.Tick += delegate { if (!IsWindow(parent) || source.IsDisposed) app.Shutdown(); };
            watch.Start();
            using (picture) using (Feed(app.Dispatcher, new List<SaverPicture> { picture })) app.Run();
            return 0;
        }

        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Native.RECT r);

        /// Reads usage once a second in the background until disposed.
        static IDisposable Feed(Dispatcher ui, List<SaverPicture> pictures)
        {
            var stop = new ManualResetEvent(false);
            new Thread(() =>
            {
                using (var sampler = new Sampler { SelectedGpu = Settings.Load().Gpu })
                using (var details = new DetailSampler())
                    for (int delay = 400; !stop.WaitOne(delay); delay = 1000)
                    {
                        var s = sampler.Read();
                        var d = details.Read();
                        ui.BeginInvoke(new Action(() => { foreach (var p in pictures) p.Push(s, d); }));
                    }
            }) { IsBackground = true, Name = "sampler" }.Start();
            new Thread(() =>
            {
                bool again = Tint.Shows(Tint.Claude);
                for (int delay = 1500; again && !stop.WaitOne(delay); delay = 300000)
                {
                    var use = ClaudeUse.Read(out again);
                    if (use != null) ui.BeginInvoke(new Action(() => { foreach (var p in pictures) p.Show(use); }));
                }
            }) { IsBackground = true, Name = "claude" }.Start();
            return new Stopper { Signal = stop };
        }

        /// True when Windows asks for the sign-in afterwards.
        public static bool Secure { get { return Read(Names[2]) == "1"; } }

        class Stopper : IDisposable
        {
            public ManualResetEvent Signal;
            public void Dispose() { Signal.Set(); }
        }
    }

    class SaverWindow : Window
    {
        public readonly SaverPicture Picture;
        readonly Stopwatch open = Stopwatch.StartNew();
        Point? start;

        public SaverWindow(Native.RECT r, bool main)
        {
            Title = "SysPulse screen saver";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = main;
            Topmost = true;
            Background = Brushes.Black;
            Cursor = Cursors.None;
            WindowStartupLocation = WindowStartupLocation.Manual;
            var hwnd = new WindowInteropHelper(this).EnsureHandle();
            Native.SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, 1, 1, 0x4 | 0x10); // take on that display's scaling first
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            Native.SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, 0x4 | 0x10);
            Picture = new SaverPicture(hwnd, r.Right - r.Left, r.Bottom - r.Top, 1 / dpi, main, scene => Content = scene);

            PreviewKeyDown += delegate { End(); };
            PreviewMouseDown += delegate { End(); };
            PreviewMouseWheel += delegate { End(); };
            PreviewTouchDown += delegate { End(); };
            PreviewMouseMove += OnMove;
            if (main) Deactivated += delegate { End(); };
        }

        void OnMove(object sender, MouseEventArgs e)
        {
            // Windows reports a move when a window appears, and a desk can shake a mouse: only a real move counts.
            var p = e.GetPosition(this);
            if (!start.HasValue || open.ElapsedMilliseconds < 700) { start = p; return; }
            if (Math.Abs(p.X - start.Value.X) + Math.Abs(p.Y - start.Value.Y) > 12) End();
        }

        void End()
        {
            // The key or click that started it may still be on its way.
            if (open.ElapsedMilliseconds > 700) Application.Current.Shutdown();
        }
    }

    // ---------------------------------------------------------------- what it shows

    /// One display of the screen saver: the same picture as the live wallpaper. Silicon, unless Ribbons is the chosen one.
    class SaverPicture : IDisposable
    {
        readonly int w, h;
        readonly double scale;
        readonly bool main;
        readonly Action<WallScene> place;
        SiliconView view;
        WallScene scene;
        ClaudeUse claude;

        /// Size in pixels. Scale turns them into the units of WPF, and place puts a WPF picture in the window.
        public SaverPicture(IntPtr window, int w, int h, double scale, bool main, Action<WallScene> place)
        {
            this.w = w; this.h = h; this.scale = scale; this.main = main; this.place = place;
            if (Look.Current != Look.Ribbons)
                try { view = new SiliconView(window, w, h, h, main, Note); return; }
                catch (InvalidOperationException) { }
            UseRibbons();
        }

        static string Note { get { return Saver.Secure ? "Lock screen  \u00B7  press any key to sign in" : "Screen saver  \u00B7  press any key to return"; } }

        void UseRibbons()
        {
            scene = new WallScene(w * scale, h * scale, h * scale, main, Note);
            if (claude != null && main) scene.Show(claude);
            place(scene);
        }

        public void Push(Sample s, Details d)
        {
            if (view != null && view.Failed) { view.Dispose(); view = null; UseRibbons(); } // the ribbons work on any PC
            DetailSampler.PowerStatus p;
            bool moving = (!DetailSampler.GetSystemPowerStatus(out p) || p.Ac != 0) && SystemParameters.ClientAreaAnimation;
            if (view != null) { view.Moving = moving; view.Push(s, d); return; }
            scene.Moving = moving;
            if (main) scene.Push(s, d);
        }

        public void Show(ClaudeUse use)
        {
            claude = use;
            if (!main) return;
            if (view != null) view.Show(use); else scene.Show(use);
        }

        public void Dispose() { if (view != null) view.Dispose(); view = null; }

        /// Moves the words a little every minute, so nothing burns in on an OLED screen left on all day.
        public static Vector Drift { get { double m = DateTime.Now.Minute; return new Vector(14 * Math.Sin(m * 1.3), 9 * Math.Cos(m * 0.9)); } }
    }

    /// The time and date, written the way this PC's region writes them.
    class ClockFace : StackPanel
    {
        readonly TextBlock time, date;
        int minute = -1;

        public ClockFace(double k)
        {
            time = new TextBlock
            {
                FontFamily = Theme.DisplayFont, FontWeight = FontWeights.SemiBold, FontSize = 210 * k,
                Foreground = new LinearGradientBrush(Colors.White, Color.FromRgb(0xB9, 0xCC, 0xFF), 90),
                HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 220 * k, LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
            date = new TextBlock
            {
                FontFamily = Theme.DisplayFont, FontWeight = FontWeights.Normal, FontSize = 34 * k,
                Foreground = Theme.Solid(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF)),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 92 * k)
            };
            Children.Add(time);
            Children.Add(date);
            Tick(DateTime.Now);
        }

        public void Tick(DateTime now)
        {
            if (now.Minute == minute) return;
            minute = now.Minute;
            var f = CultureInfo.CurrentCulture.DateTimeFormat;
            time.Text = now.ToString(f.ShortTimePattern.Replace("tt", "").Trim(), f); // no AM or PM, like the Windows lock screen
            date.Text = now.ToString("dddd, " + f.MonthDayPattern, f);
        }
    }

    /// Endless movements that can be held still together.
    class Motion
    {
        readonly List<AnimationClock> clocks = new List<AnimationClock>();

        public void Run(IAnimatable target, DependencyProperty property, AnimationTimeline a, int framesPerSecond)
        {
            if (!SystemParameters.ClientAreaAnimation) return; // the "Animation effects" switch in Windows settings
            Timeline.SetDesiredFrameRate(a, framesPerSecond);
            var clock = a.CreateClock();
            target.ApplyAnimationClock(property, clock);
            clocks.Add(clock);
        }

        public void Pause() { foreach (var c in clocks) c.Controller.Pause(); }
        public void Resume() { foreach (var c in clocks) c.Controller.Resume(); }
    }

    /// Soft coloured light on near-black. Each light is one small picture, stretched and moved by the graphics card.
    class Aurora : Canvas
    {
        readonly Motion motion;

        public Aurora(double w, double h, Motion motion, Color[] sky = null)
        {
            if (sky == null) sky = Tint.All[0].Sky;
            this.motion = motion;
            Width = w; Height = h;
            var back = new LinearGradientBrush(Color.FromRgb(0x04, 0x06, 0x0D), Color.FromRgb(0x0A, 0x0F, 0x1E), 90);
            Background = back;
            //                 colour                              strength   centre        size        sway          seconds
            Light(w, h, sky[0], 0.52, 0.16, 0.92, 0.95, 1.15, 0.10, 0.10, 47);
            Light(w, h, sky[1], 0.46, 0.80, 0.98, 1.00, 1.20, 0.12, 0.08, 61);
            Light(w, h, sky[2], 0.30, 0.50, 1.10, 0.90, 0.95, 0.16, 0.10, 53);
            Light(w, h, sky[3], 0.24, 0.62, 0.02, 0.90, 0.80, 0.14, 0.06, 71);
            // Fine grain hides the steps a dark gradient shows on most displays.
            var grain = new ImageBrush(Grain()) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 256, 256) };
            grain.Freeze();
            Children.Add(new System.Windows.Shapes.Rectangle { Width = w, Height = h, Fill = grain });
        }

        void Light(double w, double h, Color c, double strength, double x, double y, double sizeX, double sizeY, double swayX, double swayY, int seconds)
        {
            var move = new TranslateTransform();
            var image = new Image { Source = Glow(c, strength), Width = w * sizeX, Height = h * sizeY, Stretch = Stretch.Fill, RenderTransform = move };
            SetLeft(image, w * x - image.Width / 2);
            SetTop(image, h * y - image.Height / 2);
            Children.Add(image);
            Sway(move, TranslateTransform.XProperty, w * swayX, seconds);
            Sway(move, TranslateTransform.YProperty, h * swayY, seconds * 0.7);
        }

        void Sway(TranslateTransform t, DependencyProperty p, double by, double seconds)
        {
            var a = new DoubleAnimation(-by, by, TimeSpan.FromSeconds(seconds / 2))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                BeginTime = TimeSpan.FromSeconds(-seconds / 4) // start in the middle of the sway
            };
            motion.Run(t, p, a, 20);
        }

        static BitmapSource Glow(Color c, double strength)
        {
            const int n = 256;
            var px = new byte[n * n * 4];
            var random = new Random(c.G);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    double dx = (x - 127.5) / 127.5, dy = (y - 127.5) / 127.5, d = Math.Min(1, Math.Sqrt(dx * dx + dy * dy));
                    double a = strength * Math.Pow(0.5 + 0.5 * Math.Cos(d * Math.PI), 1.35);
                    int i = (y * n + x) * 4;
                    px[i] = Dither(c.B * a, random); px[i + 1] = Dither(c.G * a, random); px[i + 2] = Dither(c.R * a, random); px[i + 3] = Dither(255 * a, random);
                    byte top = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2]));
                    if (px[i + 3] < top) px[i + 3] = top; // colour may not exceed alpha
                }
            return Picture(n, px);
        }

        static byte Dither(double v, Random random) { return (byte)Math.Min(255, v + random.NextDouble()); }

        static BitmapSource Grain()
        {
            const int n = 256;
            var px = new byte[n * n * 4];
            var random = new Random(7);
            for (int i = 0; i < px.Length; i += 4)
            {
                int v = random.Next(-5, 6); // light or dark by up to 2%
                px[i + 3] = (byte)Math.Abs(v);
                px[i] = px[i + 1] = px[i + 2] = (byte)Math.Max(0, v);
            }
            return Picture(n, px);
        }

        static BitmapSource Picture(int n, byte[] px)
        {
            var b = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, px, n * 4);
            b.Freeze();
            return b;
        }
    }

    /// Four glass dials. The first three fill like gauges; the network one is a ring of the last minute's traffic.
    class DialsView : FrameworkElement
    {
        const double Disc = 168, Gap = 36, Edge = 26, Below = 40;
        const double DesignWidth = 4 * Disc + 3 * Gap + 2 * Edge, DesignHeight = Disc + Below + 2 * Edge;

        class Dial
        {
            public string Label, Detail = "";
            public Color From, To;
            public double? Value;
            public double Old;
        }

        readonly Dial cpu = new Dial { Label = "CPU", From = Color.FromRgb(0x2E, 0x7B, 0xFF), To = Color.FromRgb(0x5C, 0xE1, 0xFF) };
        readonly Dial gpu = new Dial { Label = "GPU", From = Color.FromRgb(0x12, 0xB8, 0x86), To = Color.FromRgb(0x8D, 0xF7, 0xB5) };
        readonly Dial ram = new Dial { Label = "MEMORY", From = Color.FromRgb(0x7C, 0x5C, 0xFF), To = Color.FromRgb(0xE3, 0xA6, 0xFF) };
        readonly List<double> traffic = new List<double>();
        double down, up;
        readonly double scale;

        static readonly DependencyProperty PhaseProperty = DependencyProperty.Register("Phase", typeof(double), typeof(DialsView),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Typeface Light = Face(Theme.DisplayFont, FontWeight.FromOpenTypeWeight(350));
        static readonly Typeface Strong = Face(Theme.TextFont, FontWeights.SemiBold);
        static readonly Brush Soft = Theme.Solid(Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF));

        public DialsView(double scale)
        {
            this.scale = scale;
            Width = DesignWidth * scale; Height = DesignHeight * scale;
        }

        static Typeface Face(FontFamily f, FontWeight w) { return new Typeface(f, FontStyles.Normal, w, FontStretches.Normal); }

        public void Push(Sample s)
        {
            Set(cpu, s.Cpu, Environment.ProcessorCount + " threads");
            Set(gpu, s.Gpu, s.GpuTemp.HasValue ? Math.Round(s.GpuTemp.Value).ToString(CultureInfo.InvariantCulture) + " \u00B0C"
                : s.GpuMemUsedGb.HasValue ? string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0} GB", s.GpuMemUsedGb, s.GpuMemTotalGb) : "");
            Set(ram, s.Ram, string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0} GB", s.RamUsedGb, s.RamTotalGb));
            down = s.Down ?? 0; up = s.Up ?? 0;
            traffic.Add(down + up);
            if (traffic.Count > 60) traffic.RemoveAt(0);
            if (!SystemParameters.ClientAreaAnimation) { InvalidateVisual(); return; }
            var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(600)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Timeline.SetDesiredFrameRate(a, 30);
            BeginAnimation(PhaseProperty, a);
        }

        static void Set(Dial d, double? value, string detail) { d.Old = d.Value ?? 0; d.Value = value; d.Detail = detail; }

        FormattedText Txt(string s, Typeface face, double size, Brush brush)
        {
            return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip * scale);
        }

        static void Centre(DrawingContext dc, FormattedText t, double x, double y) { dc.DrawText(t, new Point(x - t.Width / 2, y)); }

        protected override void OnRender(DrawingContext dc)
        {
            double phase = (double)GetValue(PhaseProperty);
            dc.PushTransform(new ScaleTransform(scale, scale));
            double x = Edge + Disc / 2, y = Edge + Disc / 2;
            foreach (var d in new[] { cpu, gpu, ram })
            {
                DrawGauge(dc, d, d.Old + ((d.Value ?? 0) - d.Old) * phase, new Point(x, y));
                x += Disc + Gap;
            }
            DrawNetwork(dc, new Point(x, y));
            dc.Pop();
        }

        static void DrawGlass(DrawingContext dc, Point c, Color glow)
        {
            const double r = Disc / 2;
            var body = new RadialGradientBrush { GradientOrigin = new Point(0.5, 0.15), Center = new Point(0.5, 0.45), RadiusX = 0.6, RadiusY = 0.6 };
            body.GradientStops.Add(new GradientStop(Color.FromArgb(0x9C, 0x20, 0x27, 0x38), 0));
            body.GradientStops.Add(new GradientStop(Color.FromArgb(0xB8, 0x0A, 0x0D, 0x16), 1));
            dc.DrawEllipse(body, null, c, r, r);
            // A hint of the dial's own colour rising from the bottom, and light catching the top edge.
            var tint = new RadialGradientBrush(Theme.Alpha(glow, 0x34), Theme.Alpha(glow, 0)) { Center = new Point(0.5, 1), GradientOrigin = new Point(0.5, 1), RadiusX = 0.7, RadiusY = 0.6 };
            dc.DrawEllipse(tint, null, c, r, r);
            var rim = new LinearGradientBrush(Color.FromArgb(0x78, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF), 90);
            dc.DrawEllipse(null, new Pen(rim, 1), c, r - 0.5, r - 0.5);
        }

        static Point On(Point c, double r, double turn)
        {
            double a = turn * 2 * Math.PI;
            return new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a));
        }

        static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        static void Arc(DrawingContext dc, Point c, double r, double from, double to, Brush brush, double width, PenLineCap cap)
        {
            var g = new StreamGeometry();
            using (var gc = g.Open())
            {
                gc.BeginFigure(On(c, r, from), false, false);
                gc.ArcTo(On(c, r, to), new Size(r, r), 0, to - from > 0.5, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, new Pen(brush, width) { StartLineCap = cap, EndLineCap = cap }, g);
        }

        void DrawGauge(DrawingContext dc, Dial d, double shown, Point c)
        {
            const double r = Disc / 2 - 13;
            bool hot = d.Value >= 90;
            Color a = hot ? Color.FromRgb(0xFF, 0x4D, 0x5E) : d.From, b = hot ? Color.FromRgb(0xFF, 0xB0, 0x7A) : d.To;
            DrawGlass(dc, c, a);
            dc.DrawEllipse(null, new Pen(Theme.Solid(Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF)), 7), c, r, r);
            double end = Math.Min(shown, 99.9) / 100;
            if (end >= 0.005)
            {
                Arc(dc, c, r, 0, end, Theme.Solid(Theme.Alpha(a, 0x1C)), 19, PenLineCap.Round);
                Arc(dc, c, r, 0, end, Theme.Solid(Theme.Alpha(a, 0x34)), 12, PenLineCap.Round);
                // WPF has no gradient along a curve, so the arc is many short pieces from one colour to the other.
                int n = Math.Max(1, (int)(end * 90));
                Arc(dc, c, r, 0, Math.Min(end, 0.002), Theme.Solid(a), 7, PenLineCap.Round);
                for (int i = 0; i < n; i++)
                    Arc(dc, c, r, end * i / n, Math.Min(end, end * (i + 1) / n + 0.008), Theme.Solid(Mix(a, b, (i + 1.0) / n)), 7, PenLineCap.Flat);
                var tip = On(c, r, end);
                dc.DrawEllipse(Theme.Solid(b), null, tip, 3.5, 3.5);
                dc.DrawEllipse(Theme.Solid(Colors.White), null, tip, 1.8, 1.8);
            }
            var number = Txt(d.Value.HasValue ? Math.Round(shown).ToString(CultureInfo.InvariantCulture) : "\u2013", Light, 52, Theme.Text);
            var pct = Txt(d.Value.HasValue ? "%" : "", Light, 22, Soft);
            double left = c.X - (number.Width + pct.Width + 2) / 2, top = c.Y - 45;
            dc.DrawText(number, new Point(left, top));
            dc.DrawText(pct, new Point(left + number.Width + 2, top + number.Baseline - pct.Baseline));
            Centre(dc, Txt(d.Label, Strong, 13, Theme.Solid(b)), c.X, c.Y + 22);
            DrawDetail(dc, d.Detail, c);
        }

        /// On its own small dark pill, so it stays readable on a white picture too.
        void DrawDetail(DrawingContext dc, string text, Point c)
        {
            if (text.Length == 0) return;
            var t = Txt(text, Strong, 15, Theme.Text);
            var r = new Rect(c.X - t.Width / 2 - 13, c.Y + Disc / 2 + 12, t.Width + 26, 28);
            dc.DrawRoundedRectangle(Theme.Solid(Color.FromArgb(0x8C, 0x0E, 0x12, 0x1C)), new Pen(Theme.Solid(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)), 1), r, 14, 14);
            Centre(dc, t, c.X, r.Y + (r.Height - t.Height) / 2);
        }

        void DrawNetwork(DrawingContext dc, Point c)
        {
            Color a = Color.FromRgb(0xFF, 0x8A, 0x3D), b = Color.FromRgb(0xFF, 0xD9, 0x7A);
            DrawGlass(dc, c, a);
            double peak = 100000; // bytes per second, so an idle connection stays calm
            foreach (double v in traffic) peak = Math.Max(peak, v);
            const double inner = Disc / 2 - 22;
            for (int i = 0; i < 60; i++)
            {
                int k = traffic.Count - 60 + i; // the newest is just before twelve o'clock
                double v = k >= 0 ? Math.Sqrt(traffic[k] / peak) : 0;
                var brush = v < 0.05 ? Theme.Solid(Color.FromArgb(0x2C, 0xFF, 0xFF, 0xFF)) : Theme.Solid(Mix(a, b, v));
                double turn = (i + 0.5) / 60;
                dc.DrawLine(new Pen(brush, 2.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    On(c, inner, turn), On(c, inner + 1.5 + 11 * v, turn));
            }
            string[] rate = WidgetView.Rate(down).Split(' ');
            var number = Txt(rate[0], Light, 40, Theme.Text);
            Centre(dc, number, c.X, c.Y - 41);
            Centre(dc, Txt(rate[1], Strong, 13, Soft), c.X, c.Y + 6);
            Centre(dc, Txt("NETWORK", Strong, 12, Theme.Solid(b)), c.X, c.Y + 25);
            DrawDetail(dc, "\u2191 " + WidgetView.Rate(up), c);
        }

        /// Sample values, for pictures.
        public void Demo()
        {
            var random = new Random(4);
            for (int i = 0; i < 59; i++) traffic.Add(9e6 * (0.12 + 0.88 * Math.Pow(Math.Sin(i / 8.0), 2)) * (0.55 + 0.45 * random.NextDouble()));
            Push(new Sample { Cpu = 38, Gpu = 72, GpuTemp = 61, Ram = 54, RamUsedGb = 17.2, RamTotalGb = 32, Down = 8.4e6, Up = 640e3 });
            BeginAnimation(PhaseProperty, null);
        }
    }
}
