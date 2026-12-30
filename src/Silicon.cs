// Copyright (c) 2026 Satya Tej Enumula. See LICENSE-WALLPAPER.md: the credit shown on screen must stay.
// The Silicon wallpaper: your processor as a glowing 3D city, drawn live by the graphics card.
// Every block is one core. It rises, brightens and turns orange with load. Uses Direct3D 11, which is part of Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SysPulse
{
    /// One display. The words are drawn once a second; the scene is drawn 30 times a second on a thread of its own.
    class SiliconView : IDisposable
    {
        const int MaxCores = 64, FloatCount = 32 + MaxCores + 32;
        readonly int w, h;
        readonly bool main;
        readonly SiliconText words;
        readonly IntPtr window, pixels;
        readonly WindowProc proc; // held here so it is not garbage collected while Windows uses it
        readonly RenderTargetBitmap paper;
        readonly byte[] digits;
        readonly object gate = new object();
        readonly AutoResetEvent wake = new AutoResetEvent(true);
        readonly Thread thread;
        readonly float[] want = new float[MaxCores], load = new float[MaxCores];
        int cores = Math.Min(MaxCores, Environment.ProcessorCount);
        float wantGpu, wantNet, wantMemory;
        bool newWords;
        volatile bool moving = true, quit;

        /// True after the graphics card was reset or the scene could not start.
        public volatile bool Failed;
        public volatile string Error = "";
        public volatile int Frames;

        /// Both sizes in pixels. WorkHeight is the part above the taskbar.
        public SiliconView(IntPtr parent, int w, int h, int workHeight, bool main, string note = null)
        {
            this.w = w; this.h = h; this.main = main;
            window = CreateWindowEx(0x08000000, "Static", "SysPulse picture", 0x50000000, 0, 0, w, h, parent, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (window == IntPtr.Zero) throw new InvalidOperationException("No window for the picture.");
            proc = Proc;
            SetWindowLongPtr(window, -4, Marshal.GetFunctionPointerForDelegate(proc));
            digits = SiliconText.Digits();
            words = new SiliconText(w / (h / 1000.0), workHeight / (h / 1000.0)) { Note = note };
            pixels = Marshal.AllocHGlobal(w * h * 4);
            if (main) { paper = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); Write(); }
            thread = new Thread(Work) { IsBackground = true, Name = "silicon", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        static IntPtr Proc(IntPtr hwnd, uint message, IntPtr wp, IntPtr lp)
        {
            if (message == 0x14) return new IntPtr(1); // nothing to erase: the graphics card fills it all
            if (message == 0x84) return new IntPtr(-1); // the mouse belongs to the window around it
            if (message == 0x0F) { ValidateRect(hwnd, IntPtr.Zero); return IntPtr.Zero; }
            return DefWindowProc(hwnd, message, wp, lp);
        }

        public bool Moving { set { if (moving != value) { moving = value; wake.Set(); } } }

        /// A new theme or choice of readings, straight away.
        public void Restyle() { Write(); wake.Set(); }

        public void Show(ClaudeUse use) { words.Claude = use; Write(); wake.Set(); }

        public void Push(Sample s, Details d)
        {
            lock (gate)
            {
                if (d.Cores.Length > 0) cores = Math.Min(MaxCores, d.Cores.Length);
                for (int i = 0; i < cores && i < d.Cores.Length; i++) want[i] = (float)Math.Max(0, Math.Min(1, d.Cores[i] / 100));
                wantGpu = (float)((s.Gpu ?? 0) / 100);
                wantMemory = (float)((s.Ram ?? 0) / 100);
                wantNet = (float)Math.Min(1, Math.Sqrt(((s.Down ?? 0) + (s.Up ?? 0)) / 20e6));
            }
            words.Now = s; words.More = d;
            Write();
            wake.Set();
        }

        void Write()
        {
            if (!main) return;
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) words.Draw(dc, h / 1000.0);
            paper.Clear();
            paper.Render(v);
            lock (gate)
            {
                paper.CopyPixels(new Int32Rect(0, 0, w, h), pixels, w * h * 4, w * 4);
                newWords = true;
            }
        }

        // ------------------------------------------------------------ the drawing thread

        void Work()
        {
            var d3d = new Direct3D();
            try
            {
                d3d.Start(window, w, h, digits);
                var values = new float[FloatCount];
                var clock = Stopwatch.StartNew();
                double last = 0, time = 0, column = 0, netPhase = 0, gpuPhase = 0;
                float gpu = 0, net = 0, memory = 0;
                while (!quit)
                {
                    bool still = !moving;
                    if (still) { wake.WaitOne(); if (quit) break; still = !moving; } // a still picture is drawn again only for new readings
                    else while (clock.Elapsed.TotalSeconds - last < 0.027) if (DwmFlush() != 0) Thread.Sleep(15);
                    double now = clock.Elapsed.TotalSeconds, dt = still ? 0 : Math.Min(0.1, now - last);
                    last = now;
                    time += dt;
                    float ease = still ? 1 : (float)(1 - Math.Exp(-dt * 2.4));
                    int n;
                    lock (gate)
                    {
                        n = cores;
                        for (int i = 0; i < n; i++) load[i] += (want[i] - load[i]) * ease;
                        gpu += (wantGpu - gpu) * ease; net += (wantNet - net) * ease; memory += (wantMemory - memory) * ease;
                        column = words.Column * h / 1000 / w;
                        if (newWords) { d3d.SetWords(pixels, w * 4); newWords = false; }
                    }
                    netPhase += dt * (0.05 + 0.45 * net); gpuPhase += dt * (0.04 + 0.28 * gpu);

                    int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(n * 1.5))), rows = (n + cols - 1) / cols;
                    // The camera drifts slowly around the chip, so depth and reflections are always alive.
                    double fit = Math.Max(cols / 6.0, rows / 4.0), turn = 0.13 * Math.Sin(time * 0.11), lift = 1 + 0.05 * Math.Sin(time * 0.083 + 1);
                    double ex = -4.9 * fit, ez = -8.4 * fit, ey = 0.2 + 9.4 * fit * lift;
                    double px = ex * Math.Cos(turn) - ez * Math.Sin(turn), pz = ex * Math.Sin(turn) + ez * Math.Cos(turn);
                    var eye = new Vector3(px, ey, pz);
                    var f = Vector3.Unit(new Vector3(-px, 0.2 - ey, -pz));
                    var r = Vector3.Unit(new Vector3(f.Z, 0, -f.X));
                    var u = Vector3.Cross(f, r);
                    Put(values, 0, w, h, time, n);
                    Put(values, 4, cols, rows, netPhase % 64, gpuPhase % 64);
                    Put(values, 8, eye.X, eye.Y, eye.Z, 1.86);
                    Put(values, 12, f.X, f.Y, f.Z, gpu);
                    Put(values, 16, r.X, r.Y, r.Z, net);
                    Put(values, 20, u.X, u.Y, u.Z, memory);
                    Put(values, 24, main ? 1 : 0, column, 0, 0);
                    Array.Copy(load, 0, values, 32, MaxCores);
                    var tint = Tint.Now;
                    int place = 32 + MaxCores;
                    foreach (var c in new[] { tint.Low, tint.High, tint.Hot, tint.Wire, tint.Edge, tint.Air, tint.Shine, tint.Deep }) { Put(values, place, c[0], c[1], c[2], 0); place += 4; }
                    d3d.Draw(values);
                    Frames++;
                }
            }
            catch (Exception ex) { Error = ex.Message; Failed = true; } // the wallpaper host starts afresh
            finally { d3d.Dispose(); }
        }

        static void Put(float[] v, int at, double a, double b, double c, double d)
        {
            v[at] = (float)a; v[at + 1] = (float)b; v[at + 2] = (float)c; v[at + 3] = (float)d;
        }

        public void Dispose()
        {
            quit = true;
            wake.Set();
            if (thread.Join(4000)) Marshal.FreeHGlobal(pixels); // never freed under a thread that still reads it
            DestroyWindow(window);
        }

        struct Vector3
        {
            public double X, Y, Z;
            public Vector3(double x, double y, double z) { X = x; Y = y; Z = z; }
            public static Vector3 Unit(Vector3 v) { double l = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z); return new Vector3(v.X / l, v.Y / l, v.Z / l); }
            public static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        }

        delegate IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wp, IntPtr lp);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr p);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] static extern IntPtr DefWindowProc(IntPtr h, uint message, IntPtr wp, IntPtr lp);
        [DllImport("user32.dll")] static extern bool ValidateRect(IntPtr h, IntPtr rect);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
    }

    /// The clock and the readings, on a page 1000 units high.
    class SiliconText
    {
        const double Side = 190, Edge = 48;
        static readonly FontFamily Family = new FontFamily("Bahnschrift, Segoe UI");
        static readonly Typeface Thin = new Typeface(Family, FontStyles.Normal, FontWeights.Light, FontStretches.Normal);
        static readonly Typeface Plain = new Typeface(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Strong = new Typeface(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static readonly Brush White = Theme.Solid(Colors.White), Soft = Theme.Solid(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF));
        Brush label = Theme.Solid(Tint.Now.Label);
        readonly double wide, tall;
        public Sample Now;
        public Details More;
        public ClaudeUse Claude;
        public string Note; // only as a screen saver
        public double Column; // where the Claude limits begin, 0 without them

        public SiliconText(double wide, double tall) { this.wide = wide; this.tall = tall; }

        static string F(string format, params object[] a) { return string.Format(CultureInfo.InvariantCulture, format, a); }

        static FormattedText Text(string s, Typeface face, double size, Brush brush, double max)
        {
            var t = new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, 1.0);
            if (max > 0) { t.MaxTextWidth = max; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; }
            return t;
        }

        /// Draws on a baseline and returns the width used.
        static double Put(DrawingContext dc, string s, Typeface face, double size, Brush brush, double x, double y, bool right = false, double max = 0)
        {
            var t = Text(s, face, size, brush, max);
            dc.DrawText(t, new Point(right ? x - t.Width : x, y - t.Baseline));
            return t.Width;
        }

        static string Percent(double? v) { return v.HasValue ? F("{0:0}%", v) : "\u2013"; }
        static string Size(double gb) { return gb >= 1000 ? F("{0:0.0} TB", gb / 1024) : gb >= 0.95 && gb < 100 ? F("{0:0.0} GB", gb) : gb < 0.95 ? F("{0:0} MB", gb * 1024) : F("{0:0} GB", gb); }

        public void Draw(DrawingContext dc, double scale)
        {
            dc.PushTransform(new ScaleTransform(scale, scale));
            label = Theme.Solid(Tint.Now.Label);
            if (Note != null)
            {
                var by = SaverPicture.Drift;
                dc.PushTransform(new TranslateTransform(by.X, by.Y));
                Put(dc, Note, Plain, 14.5, label, Side, 220);
            }
            var time = DateTime.Now;
            double clock = Put(dc, time.ToString("t"), Thin, 108, White, Side - 4, 150);
            Put(dc, time.ToString("dddd, d MMMM"), Plain, 20, Soft, Side, 188);
            if (Now != null && More != null) Readings(dc, Side + clock);
            if (Note != null) dc.Pop();
            dc.Pop();
        }

        void Readings(DrawingContext dc, double after)
        {
            var facts = new List<string[]>
            {
                new[] { "Processor", Percent(Now.Cpu), More.Ghz.HasValue ? F("{0:0.0} GHz", More.Ghz) : "" },
                new[] { "Graphics", Percent(Now.Gpu), Now.GpuTemp.HasValue ? F("{0:0} \u00B0C", Now.GpuTemp) : "" },
                new[] { "Memory", Percent(Now.Ram), F("{0:0} of {1:0} GB", Now.RamUsedGb, Now.RamTotalGb) }
            };
            if (Now.GpuMemUsedGb.HasValue) facts.Add(new[] { "Video memory", F("{0:0.0} GB", Now.GpuMemUsedGb), F("of {0:0} GB", Now.GpuMemTotalGb) });
            facts.Add(new[] { "Network", WidgetView.Rate(Now.Down ?? 0), WidgetView.Rate(Now.Up ?? 0) + " up" });
            double start = Math.Max(after + 70, wide * 0.35), step = (wide - Edge - start) / facts.Count;
            for (int i = 0; i < facts.Count; i++)
            {
                double x = start + i * step;
                Put(dc, facts[i][0], Plain, 14.5, label, x, 74, false, step - 8);
                Put(dc, facts[i][1], Plain, 33, White, x, 112, false, step - 4);
                Put(dc, facts[i][2], Plain, 14.5, Soft, x, 137, false, step - 8);
            }

            double side = start + (facts.Count - 1) * step, below = 196;
            Column = 0;
            if (Claude != null && Tint.Shows(Tint.Claude)) below = Limits(dc, Column = side, below);
            Put(dc, Look.CreditTitle, Plain, 14.5, label, side, below + 24);
            double full = Text(Look.Copyright, Plain, 21, White, 0).Width;
            Put(dc, Look.Copyright, Plain, 21 * Math.Min(1, (wide - Edge / 2 - side) / full), White, side, below + 50); // always whole, also on a narrow display

            double y = tall - 34;
            for (int i = 0; Tint.Shows(Tint.Apps) && i < Math.Min(4, More.Apps.Count); i++)
            {
                var a = More.Apps[i];
                double x = Side + i * 176;
                Put(dc, a.Name, Plain, 15, label, x, y - 28, false, 164);
                double used = Put(dc, F("{0:0.0}%", a.Cpu), Plain, 22, White, x, y);
                Put(dc, Size(a.MemoryGb), Plain, 14.5, Soft, x + used + 8, y);
            }
            var last = new List<string[]>();
            for (int i = 0; Tint.Shows(Tint.Drives) && i < Math.Min(2, More.Drives.Count); i++) last.Add(new[] { More.Drives[i].Name + " free", Size(More.Drives[i].FreeGb) });
            if (More.Battery >= 0) last.Add(new[] { More.PluggedIn ? "Battery, plugged in" : "Battery", More.Battery + "%" });
            last.Add(new[] { "Up for", More.Up.TotalDays >= 1 ? F("{0} d {1} h", (int)More.Up.TotalDays, More.Up.Hours) : F("{0} h {1} min", More.Up.Hours, More.Up.Minutes) });
            double right = wide - Edge;
            for (int i = last.Count - 1; i >= 0; i--)
            {
                double one = Put(dc, last[i][0], Plain, 15, label, right, y - 28, true), two = Put(dc, last[i][1], Plain, 20, White, right, y, true);
                right -= Math.Max(one, two) + 30;
            }
        }

        static readonly Color Coral = Color.FromRgb(0xFF, 0xA2, 0x7A), Hot = Color.FromRgb(0xFF, 0x5A, 0x4D);
        static readonly Brush Unlit = Theme.Solid(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));

        /// Claude's plan limits, under the last reading and in the same style. The chip never reaches this far right.
        double Limits(DrawingContext dc, double x, double y)
        {
            double room = wide - Edge - x;
            foreach (var c in Claude.Limits)
            {
                var color = Theme.Solid(c.Used >= 90 ? Hot : Coral);
                Put(dc, "Claude " + char.ToLower(c.Name[0]) + c.Name.Substring(1), Plain, 14.5, Theme.Solid(Coral), x, y, false, room);
                double used = Put(dc, c.Used + "%", Plain, 33, c.Used >= 90 ? color : White, x, y + 38);
                Put(dc, "used", Plain, 14.5, Soft, x + used + 8, y + 38);
                // The same small lights as on the sides of the blocks.
                const int Lights = 24;
                double step = room / Lights;
                int lit = c.Used <= 0 ? 0 : Math.Max(1, (int)Math.Round(c.Used / 100.0 * Lights));
                for (int i = 0; i < Lights; i++) dc.DrawRectangle(i < lit ? color : Unlit, null, new Rect(x + i * step, y + 50, step * 0.62, 5));
                if (c.Resets != "") Put(dc, "resets " + When(c.Resets), Plain, 14.5, Soft, x, y + 76, false, room);
                y += 112;
            }
            return y;
        }

        /// "Dec 31, 5:30am" is only "5:30am" on that day.
        static string When(string resets)
        {
            string today = DateTime.Now.ToString("MMM d, ", CultureInfo.InvariantCulture);
            return resets.StartsWith(today, StringComparison.OrdinalIgnoreCase) ? "today, " + resets.Substring(today.Length) : resets;
        }

        /// The numbers 0 to 100 as one picture, 11 across, for the tops of the blocks.
        public static byte[] Digits()
        {
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
                for (int i = 0; i <= 100; i++)
                {
                    var t = Text(i.ToString(CultureInfo.InvariantCulture), Strong, 72, White, 0);
                    dc.DrawText(t, new Point(i % 11 * 128 + 64 - t.Width / 2, i / 11 * 96 + 48 - t.Height / 2));
                }
            var b = new RenderTargetBitmap(1408, 960, 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            var data = new byte[1408 * 960 * 4];
            b.CopyPixels(data, 1408 * 4, 0);
            return data;
        }
    }

    /// Just enough of Direct3D 11 to fill a window from two small programs. Used from one thread only.
    class Direct3D : IDisposable
    {
        IntPtr device, context, swap, back, scene, sceneTarget, sceneView, words, wordsView, digitsView, constants, sampler, vertex, scenePixels, finishPixels;
        int width, height;
        SetPointers setViews, setSamplers, setConstants;
        SetTargets setTargets;
        SetShader setVertex, setPixel;
        DrawCall draw;
        Update update;
        One generate;
        Present present;

        public void Start(IntPtr window, int w, int h, byte[] digits)
        {
            width = w; height = h;
            var d = new SwapDesc { Width = w, Height = h, Format = 87, Samples = 1, Usage = 0x20, Buffers = 1, Window = window, Windowed = 1 };
            int level;
            Check(D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref d, out swap, out device, out level, out context), "Direct3D 11");
            if (level < 0xB000) throw new InvalidOperationException("This graphics card is too old for Silicon.");
            StepAside();

            IntPtr buffer;
            var texture = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            Check(Slot<GetBuffer>(swap, 9)(swap, 0, ref texture, out buffer), "GetBuffer");
            back = Target(buffer);
            Marshal.Release(buffer);
            scene = Texture(w, h, 0, 26, 0x28, 1, IntPtr.Zero); // small float colours, with every smaller size for the glow
            sceneTarget = Target(scene);
            sceneView = View(scene);
            words = Texture(w, h, 1, 87, 8, 0, IntPtr.Zero);
            wordsView = View(words);
            var pin = GCHandle.Alloc(digits, GCHandleType.Pinned);
            try
            {
                var t = Texture(1408, 960, 1, 87, 8, 0, pin.AddrOfPinnedObject());
                digitsView = View(t);
                Marshal.Release(t);
            }
            finally { pin.Free(); }

            var b = new BufferDesc { Bytes = 4 * 128, Bind = 4 };
            Check(Slot<CreateBuffer>(device, 3)(device, ref b, IntPtr.Zero, out constants), "CreateBuffer");
            var s = new SamplerDesc { Filter = 0x15, U = 3, V = 3, W = 3, Compare = 1, MaxLod = float.MaxValue };
            Check(Slot<CreateSampler>(device, 23)(device, ref s, out sampler), "CreateSamplerState");
            vertex = Shader("Corner", "vs_5_0", 12);
            scenePixels = Shader("Scene", "ps_5_0", 15);
            finishPixels = Shader("Finish", "ps_5_0", 15);

            setViews = Slot<SetPointers>(context, 8); setPixel = Slot<SetShader>(context, 9); setSamplers = Slot<SetPointers>(context, 10);
            setVertex = Slot<SetShader>(context, 11); draw = Slot<DrawCall>(context, 13); setConstants = Slot<SetPointers>(context, 16);
            setTargets = Slot<SetTargets>(context, 33); update = Slot<Update>(context, 48); generate = Slot<One>(context, 54); present = Slot<Present>(swap, 8);
            Slot<SetInt>(context, 24)(context, 4); // triangles
            var v = new[] { 0f, 0f, (float)w, h, 0f, 1f };
            Slot<SetViewports>(context, 44)(context, 1, v);
            setVertex(context, vertex, IntPtr.Zero, 0);
            setConstants(context, 0, 1, new[] { constants });
            setSamplers(context, 0, 1, new[] { sampler });
        }

        /// Other programs that use the graphics card go first.
        void StepAside()
        {
            var id = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            IntPtr dxgi;
            if (Marshal.QueryInterface(device, ref id, out dxgi) != 0) return;
            Slot<SetPriority>(dxgi, 10)(dxgi, -7);
            Marshal.Release(dxgi);
        }

        public void SetWords(IntPtr pixels, int pitch) { update(context, words, 0, IntPtr.Zero, pixels, pitch, 0); }

        readonly IntPtr[] none = { IntPtr.Zero, IntPtr.Zero, IntPtr.Zero };

        public void Draw(float[] values)
        {
            var pin = GCHandle.Alloc(values, GCHandleType.Pinned);
            update(context, constants, 0, IntPtr.Zero, pin.AddrOfPinnedObject(), 0, 0);
            pin.Free();
            setViews(context, 0, 3, none);
            setTargets(context, 1, new[] { sceneTarget }, IntPtr.Zero);
            setViews(context, 0, 3, new[] { IntPtr.Zero, IntPtr.Zero, digitsView });
            setPixel(context, scenePixels, IntPtr.Zero, 0);
            draw(context, 3, 0);
            setTargets(context, 1, new[] { back }, IntPtr.Zero);
            setViews(context, 0, 3, new[] { sceneView, wordsView, digitsView });
            generate(context, sceneView);
            setPixel(context, finishPixels, IntPtr.Zero, 0);
            draw(context, 3, 0);
            int hr = present(swap, 0, 0);
            if (hr < 0) throw new InvalidOperationException("The graphics card was reset (0x" + hr.ToString("X8") + ").");
        }

        IntPtr Texture(int w, int h, int mips, int format, int bind, int misc, IntPtr data)
        {
            var d = new TextureDesc { Width = w, Height = h, Mips = mips, Count = 1, Format = format, Samples = 1, Bind = bind, Misc = misc };
            IntPtr t, first = IntPtr.Zero;
            var start = new[] { data, new IntPtr(w * 4) };
            var pin = GCHandle.Alloc(start, GCHandleType.Pinned);
            try
            {
                if (data != IntPtr.Zero) first = pin.AddrOfPinnedObject();
                Check(Slot<CreateTexture>(device, 5)(device, ref d, first, out t), "CreateTexture2D");
            }
            finally { pin.Free(); }
            return t;
        }

        IntPtr Target(IntPtr t) { IntPtr v; Check(Slot<CreateView>(device, 9)(device, t, IntPtr.Zero, out v), "CreateRenderTargetView"); return v; }
        IntPtr View(IntPtr t) { IntPtr v; Check(Slot<CreateView>(device, 7)(device, t, IntPtr.Zero, out v), "CreateShaderResourceView"); return v; }

        IntPtr Shader(string entry, string target, int slot)
        {
            var text = Encoding.ASCII.GetBytes(Program);
            IntPtr code, errors, shader;
            int hr = D3DCompile(text, new IntPtr(text.Length), "Silicon", IntPtr.Zero, IntPtr.Zero, entry, target, 1 << 15, 0, out code, out errors);
            string why = "";
            if (errors != IntPtr.Zero) { why = Marshal.PtrToStringAnsi(Slot<GetPointer>(errors, 3)(errors)); Marshal.Release(errors); }
            if (hr < 0) throw new InvalidOperationException(entry + ": " + why);
            try { Check(Slot<CreateShader>(device, slot)(device, Slot<GetPointer>(code, 3)(code), Slot<GetPointer>(code, 4)(code), IntPtr.Zero, out shader), entry); }
            finally { Marshal.Release(code); }
            return shader;
        }

        static void Check(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " failed (0x" + hr.ToString("X8") + ")."); }

        static T Slot<T>(IntPtr o, int slot) where T : class
        {
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size), typeof(T));
        }

        public void Dispose()
        {
            if (context != IntPtr.Zero) Slot<Zero>(context, 110)(context); // lets go of everything it holds
            foreach (var p in new[] { finishPixels, scenePixels, vertex, sampler, constants, digitsView, wordsView, words, sceneView, sceneTarget, scene, back, swap, context, device })
                if (p != IntPtr.Zero) Marshal.Release(p);
            context = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SwapDesc { public int Width, Height, RateTop, RateBottom, Format, Order, Scaling, Samples, Quality, Usage, Buffers; public IntPtr Window; public int Windowed, Effect, Flags; }
        [StructLayout(LayoutKind.Sequential)]
        struct TextureDesc { public int Width, Height, Mips, Count, Format, Samples, Quality, Usage, Bind, Access, Misc; }
        [StructLayout(LayoutKind.Sequential)]
        struct BufferDesc { public int Bytes, Usage, Bind, Access, Misc, Stride; }
        [StructLayout(LayoutKind.Sequential)]
        struct SamplerDesc { public int Filter, U, V, W; public float Bias; public int Aniso, Compare; public float R, G, B, A, MinLod, MaxLod; }

        delegate int GetBuffer(IntPtr self, int index, ref Guid id, out IntPtr o);
        delegate int CreateBuffer(IntPtr self, ref BufferDesc d, IntPtr data, out IntPtr o);
        delegate int CreateTexture(IntPtr self, ref TextureDesc d, IntPtr data, out IntPtr o);
        delegate int CreateView(IntPtr self, IntPtr resource, IntPtr d, out IntPtr o);
        delegate int CreateSampler(IntPtr self, ref SamplerDesc d, out IntPtr o);
        delegate int CreateShader(IntPtr self, IntPtr code, IntPtr size, IntPtr linkage, out IntPtr o);
        delegate IntPtr GetPointer(IntPtr self);
        delegate int SetPriority(IntPtr self, int priority);
        delegate int Present(IntPtr self, int interval, int flags);
        delegate void SetPointers(IntPtr self, int a, int b, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] list);
        delegate void SetTargets(IntPtr self, int count, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] list, IntPtr depth);
        delegate void SetShader(IntPtr self, IntPtr shader, IntPtr instances, int count);
        delegate void DrawCall(IntPtr self, int count, int first);
        delegate void Update(IntPtr self, IntPtr resource, int part, IntPtr box, IntPtr data, int pitch, int depth);
        delegate void One(IntPtr self, IntPtr a);
        delegate void Zero(IntPtr self);
        delegate void SetInt(IntPtr self, int a);
        delegate void SetViewports(IntPtr self, int count, [MarshalAs(UnmanagedType.LPArray)] float[] list);

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDeviceAndSwapChain(IntPtr adapter, int type, IntPtr module, int flags, IntPtr levels, int count, int sdk, ref SwapDesc d, out IntPtr swap, out IntPtr device, out int level, out IntPtr context);
        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        static extern int D3DCompile(byte[] text, IntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, int flags, int more, out IntPtr code, out IntPtr errors);

        /// Rays are followed exactly through the grid of blocks, which is far cheaper than searching for the surface step by step.
        const string Program = @"
cbuffer C : register(b0) { float4 size; float4 grid; float4 eye; float4 front; float4 side; float4 over; float4 more; float4 spare; float4 loads[16]; float4 low; float4 high; float4 hot; float4 wires; float4 strips; float4 air; float4 shine; float4 deep; };
Texture2D<float4> sceneTex : register(t0); Texture2D<float4> wordsTex : register(t1); Texture2D<float4> digitsTex : register(t2); SamplerState linearly : register(s0);
static const float Cell = 1.08;
float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float loadOf(int i) { return i < (int)size.w ? loads[i >> 2][i & 3] : 0; }
float tall(float l) { return .12 + 1.25 * l; }
float3 glow(float l) { return lerp(lerp(low.rgb, high.rgb, smoothstep(.1, .8, l)), hot.rgb, smoothstep(.82, .92, l)); }
float2 centre(int2 c) { return (float2(c) - (grid.xy - 1) * .5) * Cell; }

bool box(float3 o, float3 inv, float3 c, float3 b, out float near, out float far, out float3 n)
{
    float3 m = inv * (o - c), k = abs(inv) * b, a = -m - k, z = -m + k;
    near = max(max(a.x, a.y), a.z); far = min(min(z.x, z.y), z.z);
    n = -sign(inv) * step(a.yzx, a.xyz) * step(a.zxy, a.xyz);
    return near <= far && far > 0;
}

// What a ray meets: -1 nothing, -2 the board, -3 the plate, else the number of a block.
int trace(float3 o, float3 d, out float t, out float3 n)
{
    d += float3(1e-5, 1e-5, 1e-5) * (abs(d) < 1e-5);
    float3 inv = 1 / d, m; float a, z; int id = -1;
    t = 1e9; n = float3(0, 1, 0);
    if (d.y < 0) { t = -o.y * inv.y; id = -2; }
    float2 reach = grid.xy * Cell * .5;
    if (box(o, inv, float3(0, .05, 0), float3(reach.x + .36, .1, reach.y + .36), a, z, m) && a > 0 && a < t) { t = a; n = m; id = -3; }
    if (!box(o, inv, float3(0, .85, 0), float3(reach.x, .7, reach.y), a, z, m) || max(a, 0) > t) return id;
    float at = max(a, 0) + 1e-4;
    float2 p = (o.xz + d.xz * at) / Cell + grid.xy * .5;
    int2 c = clamp(int2(floor(p)), int2(0, 0), int2(grid.xy) - 1), way = int2(sign(d.xz));
    float2 edge = (float2(c) + (way > 0) - grid.xy * .5) * Cell, next = (edge - o.xz) * inv.xz, stride = Cell * abs(inv.xz);
    [loop] for (int i = 0; i < 24; i++)
    {
        int k = c.y * (int)grid.x + c.x; float tl = tall(loadOf(k)); float2 q = centre(c);
        if (box(o, inv, float3(q.x, .15 + tl * .5, q.y), float3(.44, tl * .5, .44), a, z, m) && a > 0) { if (a < t) { t = a; n = m; id = k; } break; }
        if (min(next.x, next.y) > z + 9 || min(next.x, next.y) > t) break;
        if (next.x < next.y) { c.x += way.x; next.x += stride.x; } else { c.y += way.y; next.y += stride.y; }
        if (any(c < 0) || any(c >= int2(grid.xy))) break;
    }
    return id;
}

float3 lights(float3 p, float3 n)
{
    float3 s = 0;
    [loop] for (int i = 0; i < (int)size.w; i++)
    {
        float l = loadOf(i); int2 c = int2(i % (int)grid.x, i / (int)grid.x); float2 q = centre(c);
        float3 v = float3(q.x, .15 + tall(l) * .6, q.y) - p; float r2 = dot(v, v);
        s += glow(l) * l * l * .55 * max(.25 + .75 * dot(n, v * rsqrt(r2)), 0) / (.35 + r2 * 1.6);
    }
    return s;
}

float3 sky(float3 d)
{
    float a = smoothstep(.55, .95, d.y) * smoothstep(.75, .1, abs(d.x + .25));
    return float3(.012, .02, .045) + shine.rgb * a + float3(.2, .1, .4) * pow(max(dot(d, normalize(float3(.9, .25, .5))), 0), 10);
}

// Px is how wide one pixel is at this distance, so fine detail softens instead of sparkling.
float3 shade(int id, float3 p, float3 n, float px, bool full, out float mirror)
{
    float3 e = 0; float base = .02; mirror = .25;
    if (id >= 0)
    {
        float l = loadOf(id), h = tall(l), t = size.z; float3 g = glow(l); bool real = id < (int)size.w;
        int2 c = int2(id % (int)grid.x, id / (int)grid.x); float2 q = p.xz - centre(c); float m = max(abs(q.x), abs(q.y));
        float rim = smoothstep(.40, .44, m);
        if (n.y > .7)
        {
            float line1 = smoothstep(.014 + px, .004, abs(m - .36)); float2 k = floor((q + .5) * 22);
            float blink = .75 + .25 * sin(t * (.5 + 2 * hash(k + 3)) + 6.28 * hash(k + 7));
            float die = step(.5, hash(k + float(id * 7))) * smoothstep(.34, .33, m) * blink;
            e = g * (line1 * (.35 + 2.2 * l) + die * .20 * l * l + .05 * l);
            if (real && full)
            {
                float2 across = normalize(side.xz), away = normalize(front.xz);
                float2 uv = float2(dot(q, across) / .46 + .5, .5 - dot(q, away) / .345);
                if (all(uv > .02) && all(uv < .98))
                {
                    int number = clamp((int)round(l * 100), 0, 100);
                    float ink = digitsTex.SampleLevel(linearly, (float2(number % 11, number / 11) + uv) / float2(11, 10), 0).a;
                    e = lerp(e, float3(1.5, 1.6, 1.7), ink);
                }
            }
            mirror = .35;
        }
        else
        {
            float y = (p.y - .15) / h, z = abs(n.x) > .5 ? q.y : q.x;
            float2 f = float2((z + .5) * 17, p.y * 13 - t * (.25 + .7 * hash(float2(id, 4)))), k = floor(f), r = abs(frac(f) - .5);
            float soft = px * 15, lit = smoothstep(.47 + soft, .33 - soft * .5, r.x) * smoothstep(.47 + soft, .33 - soft * .5, r.y);
            float on = step(.45, hash(k + float2(id * 9, id * 3)));
            e = g * (lit * on * .55 * (.15 + y * y) * (.12 + l * 1.3) + pow(saturate(y), 9) * .55 * l);
            mirror = .45;
        }
        e += g * rim * .10 * l;
        if (!real) { e = float3(.004, .008, .02) * (n.y > .7); }
    }
    else if (id == -3)
    {
        if (n.y < .5) // the front edges of the plate show how full the memory is
        {
            float2 wide = grid.xy * Cell * .5 + .36; float along = abs(n.x) > .5 ? 1 - (p.z / wide.y * .5 + .5) : p.x / wide.x * .5 + .5;
            float strip = smoothstep(.022 + px, .010, abs(p.y - .075));
            e = strips.rgb * strip * (along < over.w ? 1.5 : .05);
        }
        base = .03;
    }
    else
    {
        float2 a = abs(p.xz) - (grid.xy * Cell * .5 + .36); bool x = a.x > a.y;
        float s = x ? p.z : p.x, o = x ? a.x : a.y, bend = floor(s * 1.4);
        float ss = s - sign(s) * clamp(o - .9 - hash(float2(bend, 3)) * 1.4, 0, 1.1), id2 = floor(ss * 7), w = abs(frac(ss * 7) - .5);
        float r = hash(float2(id2, x ? 2 : 5) + (x ? sign(p.x) : sign(p.z))), end = 1 + r * 13;
        float wire = smoothstep(.09 + px * 7, .03, w) * step(.28, r) * step(o, end) / (1 + px * 30);
        bool amber = r > .80; // amber carries the network, blue the graphics card
        float pulse = pow(frac(r * 7 - o * .16 + (amber ? grid.z : grid.w) * (.7 + .6 * r)), 14), strength = amber ? .6 + 3.4 * side.w : .6 + 2.6 * front.w;
        float pad = smoothstep(.2, .12, length(float2((o - end) * 7, w))) * step(.28, r);
        if (o > 0) e = (amber ? float3(1, .42, .1) : wires.rgb) * (wire * (.05 + pulse * strength) + pad * .4) * exp(-o * .2);
        base = .03 + wire * .05; mirror = .22;
    }
    float3 near = full ? lights(p, n) : float3(.02, .06, .12);
    return e + near * (base + .10) * float3(.7, .8, 1) + base * max(n.y, 0) * air.rgb;
}

float3 look(float2 u)
{
    u -= float2(-.005, -.012);
    float3 d = normalize(front.xyz * eye.w + u.x * side.xyz + u.y * over.xyz), n, m; float t, t2, unused, k, far = length(eye.xyz);
    int id = trace(eye.xyz, d, t, n);
    if (id == -1) return float3(.004, .006, .014);
    float3 p = eye.xyz + d * t; float px = t / (eye.w * size.y);
    float3 c = shade(id, p, n, px, true, k), r = reflect(d, n);
    r = normalize(r + .006 * (float3(hash(p.xz * 91), hash(p.xy * 77), hash(p.yz * 63)) - .5));
    int id2 = trace(p + n * .002, r, t2, m); float3 s = sky(r);
    if (id2 != -1) { float3 q = p + n * .002 + r * t2; s = shade(id2, q, m, px * 1.5, false, unused) * exp(-t2 * .10); }
    c += s * k * (.25 + .75 * pow(1 - max(dot(n, -d), 0), 4)) * 1.5;
    return lerp(float3(.003, .005, .013), c, exp(-max(t - far * .8, 0) * .12)) * 1.25;
}

float3 film(float3 x) { return saturate((x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14)); }

float4 Corner(uint i : SV_VertexID) : SV_Position { return float4(float2((i << 1) & 2, i & 2) * float2(2, -2) + float2(-1, 1), 0, 1); }

float4 Scene(float4 at : SV_Position) : SV_Target
{
    static const float2 spot[4] = { float2(-.125, -.375), float2(.375, -.125), float2(-.375, .125), float2(.125, .375) };
    float3 c = 0;
    [loop] for (int i = 0; i < 4; i++) { float2 p = at.xy + spot[i]; c += film(look(float2(p.x - .5 * size.x, .5 * size.y - p.y) / size.y)); }
    return float4(c * .25, 1);
}

float3 halo(float2 uv, float level)
{
    float2 o = exp2(level) / size.xy; float3 c = 0;
    [unroll] for (int x = -1; x <= 1; x++) [unroll] for (int y = -1; y <= 1; y++) c += sceneTex.SampleLevel(linearly, uv + float2(x, y) * o, level).rgb * (x ? 1 : 2) * (y ? 1 : 2);
    return c / 16;
}

float4 Finish(float4 at : SV_Position) : SV_Target
{
    float2 uv = at.xy / size.xy; float detail = log2(size.y / 1600);
    float3 c = sceneTex.SampleLevel(linearly, uv, 0).rgb;
    float3 b = halo(uv, 3 + detail) * .35 + halo(uv, 4.6 + detail) * .40 + halo(uv, 6.2 + detail) * .45;
    c = pow(saturate(c), 1 / 2.2) + b * 1.1;
    float2 v = uv - float2(.5, .48); c *= 1 - .5 * smoothstep(.25, .8, length(v));
    if (more.x > 0)
    {
        c = lerp(c, deep.rgb, .93 * smoothstep(.25, 0, uv.y) * .9 + .0); c = lerp(c, deep.rgb, .9 * smoothstep(.82, .97, uv.y));
        if (more.y > 0) c = lerp(c, deep.rgb, .82 * smoothstep(more.y - .05, more.y + .01, uv.x) * smoothstep(.62, .50, uv.y)); // quiet behind the Claude limits
        float4 w = wordsTex.SampleLevel(linearly, uv, 0); c = c * (1 - w.a) + w.rgb;
    }
    return float4(c + (hash(at.xy + frac(size.z)) - .5) / 200, 1);
}
";
    }
}
