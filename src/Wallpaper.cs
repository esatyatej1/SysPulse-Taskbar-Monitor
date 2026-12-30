// Copyright (c) 2026 Satya Tej Enumula. See LICENSE-WALLPAPER.md: the credit shown on screen must stay.
// The SysPulse live wallpaper: moving light, a clock, the dials and more readings, drawn behind the desktop icons.
// Your own wallpaper is never changed. It is underneath, and is back as soon as this closes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SysPulse
{
    static class Wallpaper
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "SysPulse Wallpaper";
        const string MutexName = @"Local\SysPulse.Wallpaper", ExitName = @"Local\SysPulse.WallpaperExit", MenuName = @"Local\SysPulse.WallpaperMenu";

        /// Early builds started the wallpaper next to the widget, with an entry of its own. Keeps that choice, without the entry.
        public static void Upgrade()
        {
            using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
            using (var own = Registry.CurrentUser.CreateSubKey(@"Software\SysPulse"))
            {
                if (run.GetValue(RunName) != null) Look.Current = (own.GetValue("WallpaperStyle") as string) == Look.Silicon ? Look.Silicon : Look.Ribbons;
                run.DeleteValue(RunName, false);
                own.DeleteValue("WallpaperStyle", false);
            }
        }

        public static void Stop()
        {
            EventWaitHandle ev;
            if (!EventWaitHandle.TryOpenExisting(ExitName, out ev)) return;
            using (ev) ev.Set();
            for (int i = 0; i < 50; i++)
            {
                Mutex m;
                if (!Mutex.TryOpenExisting(MutexName, out m)) return;
                m.Dispose();
                Thread.Sleep(100);
            }
        }

        public static int Run()
        {
            bool isNew;
            using (var mutex = new Mutex(true, MutexName, out isNew))
            {
                if (!isNew)
                {
                    // Started again, from the Start menu for example: offer the choices.
                    EventWaitHandle ev;
                    if (EventWaitHandle.TryOpenExisting(MenuName, out ev)) using (ev) ev.Set();
                    return 0;
                }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                using (new WallpaperHost(app, ExitName, MenuName)) app.Run();
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }

    /// Keeps one picture on each display, and stops all work while nobody can see it.
    class WallpaperHost : IDisposable
    {
        readonly Application app;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly EventWaitHandle exit, menu;
        readonly TrayIcon tray;
        readonly DispatcherTimer watch;
        readonly List<HwndSource> sources = new List<HwndSource>();
        readonly List<IntPtr> frames = new List<IntPtr>();
        readonly List<WallScene> scenes = new List<WallScene>();
        readonly List<SiliconView> views = new List<SiliconView>();
        WallScene main;
        SiliconView mainView;
        int failures;
        Lights lights;
        ClaudeUse claude;
        Native.RECT mainScreen;
        IntPtr desktop;
        volatile bool seen = true;
        volatile bool displayOn = true;
        readonly PowerCallback onDisplayPower; // held here so it is not garbage collected while Windows uses it
        IntPtr displayPower;
        bool locked;

        public WallpaperHost(Application app, string exitName, string menuName)
        {
            this.app = app;
            exit = new EventWaitHandle(false, EventResetMode.AutoReset, exitName);
            menu = new EventWaitHandle(false, EventResetMode.AutoReset, menuName);
            tray = new TrayIcon(app.Shutdown);
            Tint.Changed += Restyle;
            Build();
            onDisplayPower = delegate(IntPtr context, uint type, IntPtr setting)
            {
                if (setting != IntPtr.Zero) displayOn = Marshal.ReadInt32(setting, 20) != 0; // after a GUID and a length: 0 is off
                return 0;
            };
            var subscribe = new Subscription { Callback = onDisplayPower };
            var consoleDisplay = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
            PowerSettingRegisterNotification(ref consoleDisplay, 2, ref subscribe, out displayPower);
            watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            watch.Tick += delegate { Check(); };
            watch.Start();
            SystemEvents.DisplaySettingsChanged += OnDisplays;
            SystemEvents.SessionSwitch += OnSession;
            new Thread(Work) { IsBackground = true, Name = "sampler" }.Start();
            new Thread(WatchClaude) { IsBackground = true, Name = "claude" }.Start();
        }

        void Work()
        {
            var waits = new WaitHandle[] { stop, exit, menu };
            using (var sampler = new Sampler { SelectedGpu = Settings.Load().Gpu })
            using (var details = new DetailSampler())
                for (int delay = 400, rest = 0; ; delay = 1000)
                {
                    int hit = WaitHandle.WaitAny(waits, delay);
                    if (hit == 0) return;
                    if (hit == 1) { app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); return; }
                    if (hit == 2) { app.Dispatcher.BeginInvoke(new Action(tray.Open)); continue; }
                    bool see = seen;
                    if (!see && (lights == null || rest++ % 2 == 0)) continue; // covered: only the lights go on, with half the readings
                    var s = sampler.Read();
                    var d = details.Read();
                    app.Dispatcher.BeginInvoke(new Action(() => 
                    {
                        if (see && main != null) main.Push(s, d);
                        if (see && mainView != null) foreach (var v in views) v.Push(s, d);
                        if (lights != null && (main != null || mainView != null)) lights.Follow(s, d, main == null ? null : main.Bands);
                    }));
                }
        }

        /// Asks every five minutes, and only while the wallpaper can be seen.
        void WatchClaude()
        {
            var age = new Stopwatch();
            for (int delay = 1500; !stop.WaitOne(delay); delay = 1000)
            {
                if (!seen || !Tint.Shows(Tint.Claude) || (age.IsRunning && age.Elapsed.TotalMinutes < 5)) continue;
                bool again;
                var use = ClaudeUse.Read(out again);
                age.Restart();
                if (use != null) app.Dispatcher.BeginInvoke(new Action(() => { claude = use; if (main != null) main.Show(use); if (mainView != null) mainView.Show(use); }));
                if (!again) return;
            }
        }

        void OnDisplays(object sender, EventArgs e) { app.Dispatcher.BeginInvoke(new Action(Build)); }

        void OnSession(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock) app.Dispatcher.BeginInvoke(new Action(() => { locked = true; Check(); }));
            // Drawing can be lost while locked, so start afresh.
            if (e.Reason == SessionSwitchReason.SessionUnlock) app.Dispatcher.BeginInvoke(new Action(() => { locked = false; Build(); }));
        }

        void Check()
        {
            if (!IsWindow(desktop) || (frames.Count > 0 && !IsWindow(frames[0]))) { Build(); return; } // Explorer was restarted
            foreach (var v in views) if (v.Failed) { failures++; Build(); return; }
            int saver;
            bool saving = SystemParametersInfo(0x72, 0, out saver, 0) && saver != 0;
            bool now = !locked && displayOn && !saving && !Covered(mainScreen);
            bool still = OnBattery();
            if (now != seen) seen = now;
            bool shine = !locked && displayOn && Lights.On;
            if (shine && lights == null) lights = new Lights();
            if (!shine) Darken();
            foreach (var s in scenes) s.Moving = now && !still;
            foreach (var v in views) v.Moving = now && !still && SystemParameters.ClientAreaAnimation;
        }

        /// A colour or a reading was switched in the menu.
        void Restyle()
        {
            if (mainView == null) Build(); else foreach (var v in views) v.Restyle();
        }

        void Darken()
        {
            if (lights != null) lights.Dispose();
            lights = null;
        }

        void Clear()
        {
            foreach (var v in views) v.Dispose();
            foreach (var s in sources) if (!s.IsDisposed) s.Dispose();
            foreach (var f in frames) DestroyWindow(f);
            sources.Clear(); scenes.Clear(); frames.Clear(); views.Clear();
            main = null; mainView = null;
        }

        void Build()
        {
            Clear();
            IntPtr parent, below;
            if (!FindDesktop(out parent, out below)) { desktop = IntPtr.Zero; return; } // tried again in a second
            desktop = parent;
            bool silicon = Look.Current == Look.Silicon && failures < 3; // the ribbons work on any PC
            Native.RECT origin;
            Native.GetWindowRect(parent, out origin);
            var screens = new List<Native.MONITORINFO>();
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, ref Native.RECT r, IntPtr p)
            {
                var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO)) };
                if (Native.GetMonitorInfo(m, ref mi)) screens.Add(mi);
                return true;
            }, IntPtr.Zero);
            foreach (var mi in screens)
            {
                var r = mi.rcMonitor;
                bool primary = (mi.dwFlags & 1) != 0;
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                // The newest Windows 11 desktop only shows layered children, and WPF takes that style off its own windows.
                // So a plain layered window holds the picture. Never active, and clicks pass through.
                IntPtr frame = CreateWindowEx(0x08080020, "Static", "SysPulse wallpaper", 0x46000000,
                    r.Left - origin.Left, r.Top - origin.Top, w, h, parent, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                if (frame == IntPtr.Zero) continue;
                frames.Add(frame);
                SetLayeredWindowAttributes(frame, 0, 255, 2);
                if (silicon)
                {
                    var view = new SiliconView(frame, w, h, mi.rcWork.Bottom - r.Top, primary);
                    views.Add(view);
                    if (primary) { mainView = view; mainScreen = mi.rcWork; if (claude != null) view.Show(claude); }
                    Native.SetWindowPos(frame, below, r.Left - origin.Left, r.Top - origin.Top, w, h, 0x10 | 0x40);
                    continue;
                }
                var source = new HwndSource(new HwndSourceParameters("SysPulse picture", w, h)
                {
                    ParentWindow = frame, WindowStyle = 0x50000000, ExtendedWindowStyle = 0x08000000 // child, visible, never active
                });
                double dpi = source.CompositionTarget.TransformToDevice.M11;
                var scene = new WallScene(w / dpi, h / dpi, (mi.rcWork.Bottom - r.Top) / dpi, primary);
                source.RootVisual = scene;
                Native.SetWindowPos(frame, below, r.Left - origin.Left, r.Top - origin.Top, w, h, 0x10 | 0x40);
                sources.Add(source);
                scenes.Add(scene);
                if (primary) { main = scene; mainScreen = mi.rcWork; if (claude != null) scene.Show(claude); }
            }
            seen = true;
        }

        /// The window to live in, and the one to stay behind: the desktop icons.
        static bool FindDesktop(out IntPtr parent, out IntPtr below)
        {
            below = IntPtr.Zero;
            var progman = Native.FindWindow("Progman", null);
            parent = progman;
            if (progman == IntPtr.Zero) return false;
            IntPtr unused;
            SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out unused); // asks the shell to separate icons and wallpaper
            below = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (below != IntPtr.Zero && (Native.GetWindowLong(progman, -20) & 0x200000) != 0) return true;

            // Before Windows 11 24H2 the wallpaper has a window of its own, behind the one with the icons.
            IntPtr behind = IntPtr.Zero;
            for (var h = Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null); h != IntPtr.Zero; h = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null))
                if (Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                    behind = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
            if (behind == IntPtr.Zero) return false;
            parent = behind; below = IntPtr.Zero;
            return true;
        }

        /// True when one window hides the main desktop, such as a maximized app or a game. Click-through, tool and
        /// never-active windows do not count: they are overlays, often invisible ones that fill the screen.
        static bool Covered(Native.RECT area)
        {
            bool covered = false;
            EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                Native.RECT r;
                if (!IsWindowVisible(h) || IsIconic(h) || (Native.GetWindowLong(h, -20) & 0x080000A0) != 0 || !Native.GetWindowRect(h, out r)) return true;
                if (r.Left > area.Left + 4 || r.Top > area.Top + 4 || r.Right < area.Right - 4 || r.Bottom < area.Bottom - 4) return true;
                int cloaked;
                if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                var name = new StringBuilder(64);
                Native.GetClassName(h, name, name.Capacity);
                if (name.ToString() == "Progman" || name.ToString() == "WorkerW") return true;
                covered = true;
                return false;
            }, IntPtr.Zero);
            return covered;
        }

        static bool OnBattery()
        {
            DetailSampler.PowerStatus p;
            return DetailSampler.GetSystemPowerStatus(out p) && p.Ac == 0;
        }

        public void Dispose()
        {
            watch.Stop();
            Tint.Changed -= Restyle;
            Darken();
            SystemEvents.DisplaySettingsChanged -= OnDisplays;
            SystemEvents.SessionSwitch -= OnSession;
            if (displayPower != IntPtr.Zero) PowerSettingUnregisterNotification(displayPower);
            stop.Set();
            tray.Dispose();
            Clear();
            if (IsWindow(desktop)) RedrawWindow(desktop, IntPtr.Zero, IntPtr.Zero, 0x85); // your own wallpaper again
        }

        delegate bool EnumProc(IntPtr h, IntPtr p);
        delegate uint PowerCallback(IntPtr context, uint type, IntPtr setting);
        [StructLayout(LayoutKind.Sequential)]
        struct Subscription { public PowerCallback Callback; public IntPtr Context; }
        [DllImport("powrprof.dll")] static extern uint PowerSettingRegisterNotification(ref Guid setting, uint flags, ref Subscription s, out IntPtr handle);
        [DllImport("powrprof.dll")] static extern uint PowerSettingUnregisterNotification(IntPtr handle);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int value, out int result, int flags);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr p);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr region, uint flags);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint message, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out int value, int size);
    }

    // ---------------------------------------------------------------- the extra readings

    class AppUse { public string Name; public double Cpu, MemoryGb; }
    class DriveUse { public string Name; public double FreeGb, TotalGb; }

    class Details
    {
        public double[] Cores = new double[0];
        public double? Ghz, ReadRate, WriteRate; // bytes per second
        public List<AppUse> Apps = new List<AppUse>();
        public List<DriveUse> Drives = new List<DriveUse>();
        public int Processes, Battery = -1; // percent; -1 without one
        public bool PluggedIn;
        public TimeSpan Up;
    }

    /// Used from one background thread only.
    class DetailSampler : IDisposable
    {
        readonly IntPtr query, speed, read, write;
        long[] lastIdle, lastBusy;
        Dictionary<long, long> lastCpu = new Dictionary<long, long>();
        readonly Stopwatch appClock = new Stopwatch();
        List<AppUse> apps = new List<AppUse>();
        List<DriveUse> drives = new List<DriveUse>();
        int processes, tick;
        IntPtr buffer = IntPtr.Zero;
        int size;

        public DetailSampler()
        {
            ReadCores(); // the first look only sets the starting point
            ReadApps();
            if (Native.PdhOpenQuery(null, IntPtr.Zero, out query) != 0) return;
            speed = Add(@"\Processor Information(_Total)\Actual Frequency"); // MHz, averaged over all cores
            read = Add(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
            write = Add(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
            Native.PdhCollectQueryData(query);
        }

        IntPtr Add(string path)
        {
            IntPtr c;
            return Native.PdhAddEnglishCounter(query, path, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero;
        }

        static double? Value(IntPtr counter)
        {
            uint type;
            CounterValue v;
            if (counter == IntPtr.Zero || PdhGetFormattedCounterValue(counter, 0x200 | 0x8000, out type, out v) != 0 || v.Status > 1) return null;
            return v.Number;
        }

        public Details Read()
        {
            var d = new Details();
            if (query != IntPtr.Zero && Native.PdhCollectQueryData(query) == 0)
            {
                double? mhz = Value(speed);
                if (mhz > 0) d.Ghz = mhz / 1000;
                d.ReadRate = Value(read);
                d.WriteRate = Value(write);
            }
            d.Cores = ReadCores();
            if (tick % 3 == 0) ReadApps();
            if (tick++ % 15 == 0) ReadDrives();
            d.Apps = apps; d.Drives = drives; d.Processes = processes;
            PowerStatus p;
            if (GetSystemPowerStatus(out p))
            {
                d.PluggedIn = p.Ac == 1;
                if ((p.Flag & 128) == 0 && p.Percent <= 100) d.Battery = p.Percent;
            }
            d.Up = TimeSpan.FromMilliseconds(GetTickCount64());
            return d;
        }

        double[] ReadCores()
        {
            int n = Environment.ProcessorCount, got;
            var idle = new long[n]; var busy = new long[n]; var use = new double[n];
            IntPtr p = Marshal.AllocHGlobal(n * 48);
            try
            {
                if (NtQuerySystemInformation(8, p, n * 48, out got) != 0) return new double[0];
                for (int i = 0; i < n && (i + 1) * 48 <= got; i++)
                {
                    idle[i] = Marshal.ReadInt64(p, i * 48);
                    busy[i] = Marshal.ReadInt64(p, i * 48 + 8) + Marshal.ReadInt64(p, i * 48 + 16); // kernel, which includes idle, and user
                    if (lastBusy == null || busy[i] <= lastBusy[i]) continue;
                    use[i] = Math.Max(0, Math.Min(100, 100 - 100.0 * (idle[i] - lastIdle[i]) / (busy[i] - lastBusy[i])));
                }
            }
            finally { Marshal.FreeHGlobal(p); }
            lastIdle = idle; lastBusy = busy;
            return use;
        }

        /// One call lists every process with its times and memory, so none has to be opened.
        void ReadApps()
        {
            int need, status;
            while ((status = NtQuerySystemInformation(5, buffer, size, out need)) == unchecked((int)0xC0000004))
            {
                Marshal.FreeHGlobal(buffer);
                size = need + 65536;
                buffer = Marshal.AllocHGlobal(size);
            }
            if (status != 0) return;
            double seconds = appClock.Elapsed.TotalSeconds;
            bool first = !appClock.IsRunning;
            appClock.Restart();
            var now = new Dictionary<long, long>();
            var byName = new Dictionary<string, AppUse>(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            for (IntPtr p = buffer; ; )
            {
                long pid = Marshal.ReadInt64(p, 80);
                if (pid != 0) // 0 is idle time
                {
                    count++;
                    long cpu = Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48), key = pid * 397 ^ Marshal.ReadInt64(p, 32), before;
                    now[key] = cpu;
                    int length = Marshal.ReadInt16(p, 56) / 2;
                    string name = length > 0 ? Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, 64), length) : "System";
                    AppUse a;
                    if (!byName.TryGetValue(name, out a)) byName[name] = a = new AppUse { Name = Nice(name) };
                    a.MemoryGb += Marshal.ReadInt64(p, 8) / 1073741824.0;
                    if (!first && lastCpu.TryGetValue(key, out before)) a.Cpu += (cpu - before) / 1e7 / seconds / Environment.ProcessorCount * 100;
                }
                int next = Marshal.ReadInt32(p);
                if (next == 0) break;
                p = IntPtr.Add(p, next);
            }
            lastCpu = now;
            processes = count;
            var list = new List<AppUse>(byName.Values);
            list.Sort((a, b) => Math.Round(a.Cpu, 1) != Math.Round(b.Cpu, 1) ? b.Cpu.CompareTo(a.Cpu) : b.MemoryGb.CompareTo(a.MemoryGb));
            apps = list.GetRange(0, Math.Min(5, list.Count));
        }

        static string Nice(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "svchost.exe": return "Windows services";
                case "dwm.exe": return "Windows desktop";
                case "msmpeng.exe": return "Windows Defender";
                case "msedge.exe": return "Edge";
                case "memcompression": return "Memory compression";
            }
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            return name.Length > 1 && char.IsLower(name[0]) ? char.ToUpperInvariant(name[0]) + name.Substring(1) : name;
        }

        void ReadDrives()
        {
            var list = new List<DriveUse>();
            foreach (var x in DriveInfo.GetDrives())
                try
                {
                    if (x.DriveType == DriveType.Fixed && x.IsReady)
                        list.Add(new DriveUse { Name = x.Name.TrimEnd('\\'), FreeGb = x.TotalFreeSpace / 1073741824.0, TotalGb = x.TotalSize / 1073741824.0 });
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            drives = list;
        }

        public void Dispose()
        {
            if (query != IntPtr.Zero) Native.PdhCloseQuery(query);
            Marshal.FreeHGlobal(buffer);
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PowerStatus { public byte Ac, Flag, Percent, Saver; public int Life, FullLife; }
        [StructLayout(LayoutKind.Explicit, Size = 16)]
        struct CounterValue { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Number; }

        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out PowerStatus p);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int kind, IntPtr p, int size, out int need);
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out CounterValue v);
    }

    // ---------------------------------------------------------------- Claude plan limits

    class ClaudeLimit { public string Name, Resets; public int Used; }

    /// The limits of a Claude plan, for people who have Claude Code. Claude's own program is asked, with its /usage
    /// command, which uses no tokens. SysPulse never sees the sign-in and makes no connection itself.
    class ClaudeUse
    {
        public List<ClaudeLimit> Limits = new List<ClaudeLimit>();
        public DateTime At;

        /// Null when there is nothing to show. Again is false when asking once more would be wrong.
        public static ClaudeUse Read(out bool again)
        {
            again = true;
            try
            {
                string exe = Find();
                if (exe == null) return null;
                // Only settings from our own folder, which has none: this keeps the user's hooks, plugins and servers from starting.
                var info = new ProcessStartInfo(exe, "-p /usage --output-format json --no-session-persistence --strict-mcp-config --setting-sources project")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Path.GetDirectoryName(Installer.SelfPath)
                };
                using (var p = Process.Start(info))
                {
                    p.StandardInput.Close();
                    var text = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(30000)) { p.Kill(); return null; }
                    return text.Wait(2000) ? Parse(text.Result, out again) : null;
                }
            }
            catch (Exception) { return null; } // an extra: the wallpaper goes on without it
        }

        static ClaudeUse Parse(string json, out bool again)
        {
            again = true;
            var all = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            object value;
            if (all == null) return null;
            // A version that does not know the command would send it to a model, and that costs usage. Never ask that one twice.
            if (all.TryGetValue("num_turns", out value) && Convert.ToInt32(value) > 0) { again = false; return null; }
            if (!all.TryGetValue("result", out value)) return null;
            var use = new ClaudeUse { At = DateTime.Now };
            foreach (Match m in Regex.Matches(value as string ?? "", @"^Current (session|week)(?: \(([^)]+)\))?: (\d+)% used(?:.*?resets ([^(\r\n]+))?", RegexOptions.Multiline))
                use.Limits.Add(new ClaudeLimit
                {
                    Name = m.Groups[1].Value == "session" ? "5 hours" : m.Groups[2].Success && m.Groups[2].Value != "all models" ? "Week, " + m.Groups[2].Value : "Week",
                    Used = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), Resets = m.Groups[4].Value.Trim()
                });
            if (use.Limits.Count > 3) use.Limits.RemoveRange(3, use.Limits.Count - 3);
            return use.Limits.Count > 0 ? use : null;
        }

        /// The newest Claude Code on this PC: the one installed by itself, or the one inside the Claude desktop app.
        static string Find()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var found = new List<string>();
            Look(Path.Combine(home, @".local\bin"), 0, found);
            Look(Path.Combine(roaming, @"Claude\claude-code"), 2, found);
            foreach (var d in Folders(Path.Combine(local, "Claude-Data"), "*")) Look(Path.Combine(d, "claude-code"), 2, found);
            foreach (var d in Folders(Path.Combine(local, "Packages"), "Claude_*")) Look(Path.Combine(d, @"LocalCache\Roaming\Claude\claude-code"), 2, found);
            found.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            return found.Count > 0 ? found[0] : null;
        }

        static void Look(string folder, int deeper, List<string> found)
        {
            string exe = Path.Combine(folder, "claude.exe");
            if (File.Exists(exe)) found.Add(exe);
            if (deeper > 0) foreach (var d in Folders(folder, "*")) Look(d, deeper - 1, found);
        }

        static string[] Folders(string path, string pattern)
        {
            try { return Directory.Exists(path) ? Directory.GetDirectories(path, pattern) : new string[0]; }
            catch (IOException) { return new string[0]; }
            catch (UnauthorizedAccessException) { return new string[0]; }
        }
    }

    // ---------------------------------------------------------------- what it shows

    /// Everything on one display. The left side stays clear, as that is where Windows puts the icons.
    class WallScene : Grid
    {
        readonly Motion motion = new Motion();
        readonly Ribbons ribbons;
        readonly ClockFace clock;
        readonly DialsView dials;
        readonly CardsView cards;
        readonly double k, workHeight;
        bool moving = true;

        readonly TranslateTransform drift = new TranslateTransform();
        readonly bool away;

        /// The note is only for the screen saver.
        public WallScene(double w, double h, double workHeight, bool main, string note = null)
        {
            Width = w; Height = h;
            ClipToBounds = true;
            Children.Add(new Aurora(w, h, motion, Tint.Now.Sky));
            Children.Add(ribbons = new Ribbons(w, h, motion));
            Children.Add(new Sparks(w, h, motion));
            if (!main) return;

            this.workHeight = workHeight;
            k = Math.Max(0.5, Math.Min(h / 1080, w / 1720));
            cards = new CardsView(k) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
            Place();
            Children.Add(cards);

            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(clock = new ClockFace(k * 0.82));
            stack.Children.Add(dials = new DialsView(k) { HorizontalAlignment = HorizontalAlignment.Center });
            stack.Margin = new Thickness(0, workHeight * 0.13, Math.Min(110 * k, w * 0.06), 0);
            Children.Add(stack);

            var credit = new StackPanel
            {
                Width = cards.Width - 18 * k, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, workHeight - 64 * k, 40 * k, 0)
            };
            credit.Children.Add(new TextBlock { Text = Look.CreditTitle, FontFamily = Theme.TextFont, FontSize = 12 * k, Foreground = Theme.Solid(Tint.Now.Label) });
            credit.Children.Add(new TextBlock { Text = Look.Copyright, FontFamily = Theme.TextFont, FontSize = 19 * k, Foreground = Theme.Text });
            Children.Add(credit);
            if (note == null) return;
            away = true;
            Children.Add(new TextBlock
            {
                Text = note, FontFamily = Theme.TextFont, FontSize = 15 * k, Foreground = Theme.Solid(Tint.Now.Label),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, workHeight - 60 * k, 0, 0)
            });
            for (int i = 3; i < Children.Count; i++) Children[i].RenderTransform = drift; // all but the background
        }

        void Place() { cards.Margin = new Thickness(0, Math.Max(16 * k, (workHeight - cards.Height) / 2), 40 * k, 0); }

        public void Show(ClaudeUse use)
        {
            cards.Show(use);
            Place();
        }

        public Ribbons Bands { get { return ribbons; } }

        public bool Moving
        {
            set
            {
                if (value == moving) return;
                moving = value;
                if (value) motion.Resume(); else motion.Pause();
            }
        }

        public void Push(Sample s, Details d)
        {
            dials.Push(s);
            clock.Tick(DateTime.Now);
            if (away) { var by = SaverPicture.Drift; drift.X = by.X; drift.Y = by.Y; }
            cards.Push(s, d);
            ribbons.Follow((s.Cpu ?? 0) / 100, (s.Gpu ?? 0) / 100, Math.Min(1, Math.Sqrt(((s.Down ?? 0) + (s.Up ?? 0)) / 20e6)));
        }

        public void Demo()
        {
            dials.Demo();
            clock.Tick(new DateTime(2026, 12, 31, 9, 41, 0));
            ribbons.Set(0.62, 0.72, 0.5);
            var random = new Random(3);
            var d = new Details { Ghz = 4.72, ReadRate = 148e6, WriteRate = 32e6, Processes = 284, Battery = 86, PluggedIn = true, Up = new TimeSpan(3, 7, 12, 0) };
            d.Cores = new double[24];
            for (int i = 0; i < 24; i++) d.Cores[i] = 8 + 70 * Math.Pow(random.NextDouble(), 1.6);
            d.Cores[5] = 94;
            d.Apps.Add(new AppUse { Name = "Blender", Cpu = 21.4, MemoryGb = 6.8 });
            d.Apps.Add(new AppUse { Name = "Chrome", Cpu = 6.2, MemoryGb = 3.1 });
            d.Apps.Add(new AppUse { Name = "Code", Cpu = 3.8, MemoryGb = 1.9 });
            d.Apps.Add(new AppUse { Name = "Spotify", Cpu = 1.1, MemoryGb = 0.4 });
            d.Apps.Add(new AppUse { Name = "Explorer", Cpu = 0.6, MemoryGb = 0.2 });
            d.Drives.Add(new DriveUse { Name = "C:", FreeGb = 412, TotalGb = 952 });
            d.Drives.Add(new DriveUse { Name = "D:", FreeGb = 1240, TotalGb = 1863 });
            cards.Push(new Sample { GpuMemUsedGb = 4.6, GpuMemTotalGb = 8 }, d);
        }
    }

    /// Three bands of fine lines. The graphics card slides ready-made pictures of them, so moving costs very little.
    /// The height of each band follows one reading: blue the CPU, green the GPU, amber the network.
    class Ribbons : Canvas
    {
        readonly List<ScaleTransform> heights = new List<ScaleTransform>();
        readonly List<Func<double, double[]>> colors = new List<Func<double, double[]>>(); // of each band, across the screen

        public Ribbons(double w, double h, Motion motion)
        {
            Width = w; Height = h;
            var tone = Tint.Now.Bands;
            Band(w, h, 0.80, 0.36, tone[0], tone[1], 14, 0.36, 3, 74, motion);
            Band(w, h, 0.78, 0.44, tone[2], tone[3], 20, 0.42, 2, -96, motion);
            Band(w, h, 0.79, 0.50, tone[4], tone[5], 26, 0.52, 1, 118, motion);
            Set(0.1, 0.1, 0.05);
        }

        void Band(double w, double h, double centre, double tall, Color a, Color b, int lines, double strength, int waves, double seconds, Motion motion)
        {
            double height = h * tall;
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w * 2, height));
                for (int i = 0; i < lines; i++)
                {
                    double t = (double)i / (lines - 1), fade = Math.Pow(Math.Sin(Math.PI * (0.08 + 0.84 * t)), 1.5);
                    // The colours repeat with the wave, so the join is never seen.
                    var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, EndPoint = new Point(w, 0), SpreadMethod = GradientSpreadMethod.Repeat };
                    brush.GradientStops.Add(new GradientStop(Theme.Alpha(a, (byte)(255 * strength * fade)), 0));
                    brush.GradientStops.Add(new GradientStop(Theme.Alpha(b, (byte)(255 * strength * fade)), 0.5));
                    brush.GradientStops.Add(new GradientStop(Theme.Alpha(a, (byte)(255 * strength * fade)), 1));
                    var g = new StreamGeometry();
                    using (var gc = g.Open())
                    {
                        const int steps = 240;
                        var points = new List<Point>();
                        for (int s = 0; s <= steps * 2; s++)
                        {
                            double x = 2 * Math.PI * s / steps;
                            double y = 0.62 * Math.Sin(waves * x + t * 1.5) * (0.45 + 0.55 * Math.Cos(x + t * 2.2)) + 0.30 * Math.Sin((waves + 1) * x - t * 2.6);
                            points.Add(new Point(w * s / steps, height * (0.5 + 0.46 * y * (0.55 + 0.45 * t))));
                        }
                        gc.BeginFigure(points[0], false, false);
                        gc.PolyLineTo(points.GetRange(1, points.Count - 1), true, true);
                    }
                    dc.DrawGeometry(null, new Pen(brush, i == lines / 2 ? 2 : 1.1), g);
                }
            }
            drawing.Freeze();
            var slide = new TranslateTransform();
            var scale = new ScaleTransform(1, 1, 0, height / 2);
            heights.Add(scale);
            var picture = new Image { Source = new DrawingImage(drawing), Width = w * 2, Height = height, Stretch = Stretch.Fill, CacheMode = new BitmapCache() };
            picture.RenderTransform = new TransformGroup { Children = { scale, slide } };
            SetTop(picture, h * centre - height / 2);
            Children.Add(picture);
            double[] one = Lights.Linear(a), two = Lights.Linear(b);
            colors.Add(x =>
            {
                double at = x - slide.X / w, part = 1 - Math.Abs(2 * (at - Math.Floor(at)) - 1);
                var c = new double[3];
                Lights.Add(c, one, strength * (1 - part)); Lights.Add(c, two, strength * part);
                return c;
            });
            bool left = seconds > 0;
            motion.Run(slide, TranslateTransform.XProperty, new DoubleAnimation(left ? 0 : -w, left ? -w : 0, TimeSpan.FromSeconds(Math.Abs(seconds)))
            {
                RepeatBehavior = RepeatBehavior.Forever
            }, 30);
        }

        /// What a light below this part of the screen should show: the glow of the sky and the bands as they are now.
        public double[] Light(double x, double cpu, double gpu, double net)
        {
            var c = new double[3];
            var sky = Tint.Now.Sky;
            Lights.Add(c, Lights.Linear(sky[0]), 0.52 * Math.Max(0, 1 - Math.Abs(x - 0.16) / 0.5));
            Lights.Add(c, Lights.Linear(sky[1]), 0.46 * Math.Max(0, 1 - Math.Abs(x - 0.80) / 0.5));
            Lights.Add(c, Lights.Linear(sky[2]), 0.30 * Math.Max(0, 1 - Math.Abs(x - 0.50) / 0.45));
            var load = new[] { net, gpu, cpu };
            for (int i = 0; i < 3; i++) Lights.Add(c, colors[i](x), Tall(load[i]));
            double top = Math.Max(c[0], Math.Max(c[1], c[2])), bright = 0.45 + 0.55 * Math.Max(cpu, gpu);
            for (int i = 0; i < 3; i++) c[i] *= bright / top;
            return c;
        }

        static double Tall(double load) { return 0.30 + 0.70 * Math.Max(0, Math.Min(1, load)); }

        public void Set(double cpu, double gpu, double net)
        {
            heights[2].ScaleY = Tall(cpu); heights[1].ScaleY = Tall(gpu); heights[0].ScaleY = Tall(net);
        }

        public void Follow(double cpu, double gpu, double net)
        {
            var load = new[] { net, gpu, cpu };
            for (int i = 0; i < 3; i++)
            {
                if (!SystemParameters.ClientAreaAnimation) { heights[i].ScaleY = Tall(load[i]); continue; }
                var a = new DoubleAnimation(Tall(load[i]), TimeSpan.FromSeconds(1.8)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                Timeline.SetDesiredFrameRate(a, 30);
                heights[i].BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        }
    }

    /// Small lights that drift up from the ribbons.
    class Sparks : Canvas
    {
        public Sparks(double w, double h, Motion motion)
        {
            Width = w; Height = h;
            var random = new Random(11);
            var colors = new[] { Color.FromRgb(0x7F, 0xB6, 0xFF), Color.FromRgb(0x8D, 0xF7, 0xD0), Color.FromRgb(0xD9, 0xB8, 0xFF) };
            for (int i = 0; i < 26; i++)
            {
                double size = 2 + 4 * random.NextDouble(), seconds = 16 + 22 * random.NextDouble(), rise = h * (0.25 + 0.35 * random.NextDouble());
                var c = colors[i % 3];
                var fill = new RadialGradientBrush(Theme.Alpha(c, 0xE0), Theme.Alpha(c, 0));
                fill.Freeze();
                var move = new TranslateTransform();
                var dot = new System.Windows.Shapes.Ellipse { Width = size, Height = size, Fill = fill, RenderTransform = move, Opacity = 0 };
                SetLeft(dot, w * random.NextDouble());
                SetTop(dot, h * (0.68 + 0.26 * random.NextDouble()));
                Children.Add(dot);
                var begin = TimeSpan.FromSeconds(-seconds * random.NextDouble());
                motion.Run(move, TranslateTransform.YProperty, new DoubleAnimation(0, -rise, TimeSpan.FromSeconds(seconds)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = begin }, 20);
                var glow = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(seconds), RepeatBehavior = RepeatBehavior.Forever, BeginTime = begin };
                glow.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
                glow.KeyFrames.Add(new LinearDoubleKeyFrame(0.9, KeyTime.FromPercent(0.3)));
                glow.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
                motion.Run(dot, OpacityProperty, glow, 20);
            }
        }
    }

    /// The glass cards on the right.
    class CardsView : FrameworkElement
    {
        const double W = 330, Gap = 14, Pad = 18;
        const double CoresHigh = 142, AppsHigh = 196, DrivesHigh = 142, SystemHigh = 142;
        readonly double k;
        Details d = new Details();
        ClaudeUse claude;
        string videoMemory = "\u2013";
        static readonly Typeface Regular = new Typeface(Theme.TextFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Strong = new Typeface(Theme.TextFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static readonly Brush Back = Theme.Solid(Color.FromArgb(0x8A, 0x0B, 0x10, 0x1C));
        static readonly Brush Faint = Theme.Solid(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF));
        static readonly Pen Edge = new Pen(Theme.Solid(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)), 1);
        static readonly Color Hot = Color.FromRgb(0xFF, 0x5D, 0x5D);

        public CardsView(double k)
        {
            this.k = k;
            Width = W * k;
            Fit();
        }

        readonly bool apps = Tint.Shows(Tint.Apps), drives = Tint.Shows(Tint.Drives), limits = Tint.Shows(Tint.Claude);

        void Fit()
        {
            double high = CoresHigh + Gap + SystemHigh;
            if (apps) high += AppsHigh + Gap;
            if (drives) high += DrivesHigh + Gap;
            if (claude != null) high += ClaudeHigh + Gap;
            Height = high * k;
        }

        double ClaudeHigh { get { return 52 + 45 * claude.Limits.Count; } }

        /// The Claude card is only there once there is something to show.
        public void Show(ClaudeUse use)
        {
            if (!limits) return;
            claude = use;
            Fit();
            InvalidateVisual();
        }

        public void Push(Sample s, Details details)
        {
            d = details;
            videoMemory = s.GpuMemUsedGb.HasValue ? F("{0:0.0} / {1:0} GB", s.GpuMemUsedGb, s.GpuMemTotalGb) : "\u2013";
            InvalidateVisual();
        }

        static string F(string format, params object[] a) { return string.Format(CultureInfo.InvariantCulture, format, a); }

        FormattedText Txt(string s, Typeface face, double size, Brush brush)
        {
            return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip * k);
        }

        void Left(DrawingContext dc, string s, Typeface f, double size, Brush b, double x, double y, double max)
        {
            var t = Txt(s, f, size, b);
            t.MaxTextWidth = max; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis;
            dc.DrawText(t, new Point(x, y));
        }

        void Right(DrawingContext dc, string s, Typeface f, double size, Brush b, double x, double y)
        {
            var t = Txt(s, f, size, b);
            dc.DrawText(t, new Point(x - t.Width, y));
        }

        void Card(DrawingContext dc, double y, double h, string title, Color c, string value)
        {
            dc.DrawRoundedRectangle(Back, Edge, new Rect(0.5, y + 0.5, W - 1, h - 1), 18, 18);
            Left(dc, title, Strong, 12, Theme.Solid(c), Pad, y + 14, 180);
            Right(dc, value, Strong, 13, Theme.Text, W - Pad, y + 13);
        }

        static void Bar(DrawingContext dc, Rect r, double part, Color a, Color b)
        {
            dc.DrawRoundedRectangle(Faint, null, r, r.Height / 2, r.Height / 2);
            double w = Math.Max(r.Height, r.Width * Math.Min(1, part));
            dc.DrawRoundedRectangle(new LinearGradientBrush(a, b, 0), null, new Rect(r.X, r.Y, w, r.Height), r.Height / 2, r.Height / 2);
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(k, k));
            double y = 0, line;

            if (claude != null)
            {
                var coral = Color.FromRgb(0xF0, 0x9A, 0x78);
                Card(dc, y, ClaudeHigh, "CLAUDE LIMITS", coral, "");
                Right(dc, "at " + claude.At.ToString("t"), Regular, 12, Theme.Muted, W - Pad, y + 14); // so an old reading never looks live
                line = y + 44;
                foreach (var c in claude.Limits)
                {
                    bool high = c.Used >= 90;
                    Left(dc, c.Name, Strong, 14, Theme.Text, Pad, line, 110);
                    Right(dc, c.Used + "%", Strong, 14, high ? Theme.Solid(Hot) : Theme.Text, W - Pad, line);
                    if (c.Resets != "") Right(dc, "resets " + c.Resets, Regular, 12, Theme.Muted, W - Pad - 46, line + 2);
                    Bar(dc, new Rect(Pad, line + 24, W - 2 * Pad, 7), c.Used / 100.0, high ? Hot : Color.FromRgb(0xD9, 0x6C, 0x47), high ? Color.FromRgb(0xFF, 0xB0, 0x7A) : coral);
                    line += 45;
                }
                y += ClaudeHigh + Gap;
            }

            var blue = Color.FromRgb(0x5C, 0xC8, 0xFF);
            Card(dc, y, CoresHigh, "PROCESSOR CORES", blue, d.Ghz.HasValue ? F("{0:0.0} GHz", d.Ghz) : "");
            int n = d.Cores.Length;
            if (n > 0)
            {
                double room = W - 2 * Pad, step = room / n, wide = Math.Min(14, step * 0.66), tall = CoresHigh - 62;
                for (int i = 0; i < n; i++)
                {
                    var track = new Rect(Pad + i * step + (step - wide) / 2, y + 44, wide, tall);
                    dc.DrawRoundedRectangle(Faint, null, track, wide / 2, wide / 2);
                    double high = Math.Max(wide, tall * d.Cores[i] / 100);
                    bool hot = d.Cores[i] >= 90;
                    dc.DrawRoundedRectangle(new LinearGradientBrush(hot ? Color.FromRgb(0xFF, 0xB0, 0x7A) : Color.FromRgb(0x6F, 0xE4, 0xFF), hot ? Hot : Color.FromRgb(0x35, 0x74, 0xFF), 90),
                        null, new Rect(track.X, track.Bottom - high, wide, high), wide / 2, wide / 2);
                }
            }
            y += CoresHigh + Gap;

            if (apps) y = AppsCard(dc, y);
            if (drives) y = DrivesCard(dc, y);
            SystemCard(dc, y);
            dc.Pop();
        }

        double AppsCard(DrawingContext dc, double y)
        {
            var violet = Color.FromRgb(0xD0, 0xA8, 0xFF);
            Card(dc, y, AppsHigh, "BUSIEST APPS", violet, "");
            Right(dc, "CPU", Regular, 12, Theme.Muted, W - Pad - 78, y + 14);
            Right(dc, "Memory", Regular, 12, Theme.Muted, W - Pad, y + 14);
            double line = y + 42;
            foreach (var a in d.Apps)
            {
                double part = Math.Min(1, a.Cpu / 50);
                if (part > 0.004)
                    dc.DrawRoundedRectangle(new LinearGradientBrush(Theme.Alpha(violet, 0x3C), Theme.Alpha(violet, 0x0C), 0), null, new Rect(Pad - 8, line - 3, Math.Max(12, (W - 2 * Pad + 16) * part), 25), 7, 7);
                Left(dc, a.Name, Strong, 14, Theme.Text, Pad, line, 150);
                Right(dc, F("{0:0.0}%", a.Cpu), Strong, 14, Theme.Text, W - Pad - 78, line);
                Right(dc, a.MemoryGb >= 0.95 ? F("{0:0.0} GB", a.MemoryGb) : F("{0:0} MB", a.MemoryGb * 1024), Regular, 14, Theme.Muted, W - Pad, line);
                line += 29;
            }
            return y + AppsHigh + Gap;
        }

        double DrivesCard(DrawingContext dc, double y)
        {
            var amber = Color.FromRgb(0xFF, 0xC8, 0x6B);
            Card(dc, y, DrivesHigh, "DRIVES", amber, d.ReadRate.HasValue && d.WriteRate.HasValue
                ? "Read " + WidgetView.Rate(d.ReadRate.Value) + "   Write " + WidgetView.Rate(d.WriteRate.Value) : "");
            double line = y + 44;
            for (int i = 0; i < Math.Min(2, d.Drives.Count); i++)
            {
                var v = d.Drives[i];
                double used = 1 - v.FreeGb / v.TotalGb;
                bool full = used >= 0.9;
                Left(dc, v.Name, Strong, 14, Theme.Text, Pad, line, 60);
                Right(dc, (v.FreeGb >= 1000 ? F("{0:0.0} TB", v.FreeGb / 1024) : F("{0:0} GB", v.FreeGb)) + " free of " + (v.TotalGb >= 1000 ? F("{0:0.0} TB", v.TotalGb / 1024) : F("{0:0} GB", v.TotalGb)),
                    Regular, 13, Theme.Muted, W - Pad, line + 1);
                Bar(dc, new Rect(Pad, line + 24, W - 2 * Pad, 7), used, full ? Hot : Color.FromRgb(0xFF, 0x9A, 0x4D), full ? Color.FromRgb(0xFF, 0xB0, 0x7A) : amber);
                line += 45;
            }
            return y + DrivesHigh + Gap;
        }

        void SystemCard(DrawingContext dc, double y)
        {
            var green = Color.FromRgb(0x7D, 0xF0, 0xB4);
            Card(dc, y, SystemHigh, "SYSTEM", green, "");
            Fact(dc, "Battery", d.Battery < 0 ? "None" : d.Battery + "%" + (d.PluggedIn ? ", plugged in" : ""), Pad, y + 40);
            Fact(dc, "Up for", d.Up.TotalDays >= 1 ? F("{0} d {1} h", (int)d.Up.TotalDays, d.Up.Hours) : F("{0} h {1} min", d.Up.Hours, d.Up.Minutes), W / 2 + 12, y + 40);
            Fact(dc, "Video memory", videoMemory, Pad, y + 88);
            Fact(dc, "Processes", d.Processes.ToString(CultureInfo.InvariantCulture), W / 2 + 12, y + 88);
        }

        void Fact(DrawingContext dc, string name, string value, double x, double y)
        {
            Left(dc, name, Regular, 12, Theme.Muted, x, y, 145);
            Left(dc, value, Strong, 15, Theme.Text, x, y + 16, 150);
        }
    }
}
