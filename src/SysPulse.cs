// SysPulse: a small always-on-top CPU / GPU / RAM widget for Windows 11.
// Built with the C# compiler that ships inside Windows (see build.ps1), so the syntax is C# 5.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation;
using Microsoft.Win32;

[assembly: AssemblyTitle("SysPulse")]
[assembly: AssemblyProduct("SysPulse")]
[assembly: AssemblyDescription("Always-on-top CPU, GPU and RAM widget")]
[assembly: AssemblyCopyright(SysPulse.Look.Copyright)]
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: AssemblyFileVersion("1.4.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace SysPulse
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var flags = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);
            bool quiet = flags.Contains("--quiet");
            string self = Path.GetFileNameWithoutExtension(Installer.SelfPath);

            if (string.Equals(Path.GetExtension(Installer.SelfPath), ".scr", StringComparison.OrdinalIgnoreCase)) return Saver.Run(args);
            if (flags.Contains("--lock")) { Saver.Lock(); return 0; }
            if (flags.Contains("--uninstall")) return Installer.Uninstall(quiet);
            if (flags.Contains("--install") || self.IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0)
                return Installer.Install(quiet);

            if (flags.Contains("--switch")) { Installer.StopRunning(); Wallpaper.Stop(); }
            if (Look.IsWallpaper) return Wallpaper.Run();

            bool isNew;
            using (var mutex = new Mutex(true, Installer.MutexName, out isNew))
            {
                if (!isNew) return 0; // already running
                var app = new Application();
                app.Run(new WidgetWindow());
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }

    // ---------------------------------------------------------------- install / uninstall (per user, no admin)

    static class Installer
    {
        public const string MutexName = @"Local\SysPulse.Instance";
        public const string ExitEventName = @"Local\SysPulse.Exit";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SysPulse";

        public static string SelfPath { get { return Assembly.GetExecutingAssembly().Location; } }

        static string InstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\SysPulse"); }
        }
        static string InstalledExe { get { return Path.Combine(InstallDir, "SysPulse.exe"); } }
        static string Shortcut
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SysPulse.lnk"); }
        }

        public static bool AutoStart
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue("SysPulse") != null;
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("SysPulse", "\"" + SelfPath + "\"");
                    else k.DeleteValue("SysPulse", false);
                }
            }
        }

        public static int Install(bool quiet)
        {
            // An update keeps the choice already made; a new install starts with Windows unless switched off.
            bool auto = !File.Exists(InstalledExe) || AutoStart;
            if (!quiet && !FluentDialog.Ask("Install SysPulse",
                "Live CPU, GPU and RAM usage, right in your taskbar. Installs for your account only.",
                "Install", "Start when I sign in", ref auto)) return 1;
            try
            {
                StopRunning();
                Wallpaper.Stop();
                Directory.CreateDirectory(InstallDir);
                CopyWithRetry(SelfPath, InstalledExe);
                Saver.Refresh(InstalledExe);
                Wallpaper.Upgrade();

                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (auto) k.SetValue("SysPulse", "\"" + InstalledExe + "\"");
                    else k.DeleteValue("SysPulse", false);
                using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                {
                    k.SetValue("DisplayName", "SysPulse");
                    k.SetValue("DisplayVersion", "1.4.0");
                    k.SetValue("Publisher", "SysPulse");
                    k.SetValue("DisplayIcon", InstalledExe);
                    k.SetValue("InstallLocation", InstallDir);
                    k.SetValue("UninstallString", "\"" + InstalledExe + "\" --uninstall");
                    k.SetValue("QuietUninstallString", "\"" + InstalledExe + "\" --uninstall --quiet");
                    k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }

                MakeShortcut(Shortcut, InstalledExe, "", "CPU, GPU and RAM widget");

                Process.Start(new ProcessStartInfo(InstalledExe) { WorkingDirectory = InstallDir });
            }
            catch (Exception ex)
            {
                return Fail("SysPulse could not be installed.", ex, quiet);
            }
            if (!quiet)
                FluentDialog.Tell("You're all set",
                    Look.IsWallpaper ? "Your live wallpaper is showing. Right-click the SysPulse icon next to the clock to change it."
                    : "SysPulse is in your taskbar, next to the clock and tray icons.\n\nDrag it left or right to move it. Right-click for options and live wallpapers.");
            return 0;
        }

        public static void MakeShortcut(string path, string exe, string arguments, string description)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(path);
            link.TargetPath = exe;
            link.Arguments = arguments;
            link.WorkingDirectory = Path.GetDirectoryName(exe);
            link.Description = description;
            link.Save();
        }

        public static int Uninstall(bool quiet)
        {
            bool unused = false;
            if (!quiet && !FluentDialog.Ask("Remove SysPulse?", "This removes the widget and its settings from this PC.",
                "Remove", null, ref unused)) return 1;
            try
            {
                StopRunning();
                Saver.TurnOff();
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\SysPulse", false); // every choice
                Wallpaper.Stop();
                Wallpaper.Upgrade();
                Look.Forget();
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue("SysPulse", false);
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
                File.Delete(Shortcut);
                File.Delete(Path.Combine(InstallDir, "settings.ini"));
                File.Delete(Path.Combine(InstallDir, "SysPulse.scr.old"));
                if (!quiet) FluentDialog.Tell("SysPulse is removed", "You can install it again at any time with the setup file.");

                // This exe is still running, so a short-lived cmd removes it once we exit.
                // Only our own exe is deleted; rmdir without /s leaves the folder if anything else is in it.
                Process.Start(new ProcessStartInfo("cmd.exe",
                    "/c ping -n 3 127.0.0.1 >nul & del /q \"" + InstalledExe + "\" & rmdir \"" + InstallDir + "\"")
                {
                    CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath()
                });
            }
            catch (Exception ex)
            {
                return Fail("SysPulse could not be fully removed.", ex, quiet);
            }
            return 0;
        }

        static int Fail(string what, Exception ex, bool quiet)
        {
            if (!quiet) FluentDialog.Tell(what, ex.Message);
            return 2;
        }

        public static void StopRunning()
        {
            EventWaitHandle ev;
            if (!EventWaitHandle.TryOpenExisting(ExitEventName, out ev)) return;
            using (ev) ev.Set();
            for (int i = 0; i < 50; i++)
            {
                Mutex m;
                if (!Mutex.TryOpenExisting(MutexName, out m)) return;
                m.Dispose();
                Thread.Sleep(100);
            }
        }

        static void CopyWithRetry(string from, string to)
        {
            for (int i = 0; ; i++)
            {
                try { File.Copy(from, to, true); return; }
                catch (IOException) { if (i >= 20) throw; Thread.Sleep(150); }
            }
        }
    }

    // ---------------------------------------------------------------- settings

    class Settings
    {
        public int? X, Y;
        public bool Taskbar = true;
        public int DockOffset; // physical pixels between the strip and the tray icons
        public bool Compact;
        public string Glass = "frosted"; // clear, frosted or solid
        public string Gpu = "";
        public bool Network = true, GpuDetail = true;

        static string FilePath { get { return Path.Combine(Path.GetDirectoryName(Installer.SelfPath), "settings.ini"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string v = line.Substring(eq + 1);
                    int n;
                    switch (line.Substring(0, eq))
                    {
                        case "x": if (int.TryParse(v, out n)) s.X = n; break;
                        case "y": if (int.TryParse(v, out n)) s.Y = n; break;
                        case "taskbar": s.Taskbar = v != "0"; break;
                        case "dock": if (int.TryParse(v, out n)) s.DockOffset = Math.Max(0, n); break;
                        case "compact": s.Compact = v == "1"; break;
                        case "gpu": s.Gpu = v; break;
                        case "network": s.Network = v != "0"; break;
                        case "gpudetail": s.GpuDetail = v != "0"; break;
                        case "glass": s.Glass = v; break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            if (X.HasValue && Y.HasValue) sb.AppendLine("x=" + X).AppendLine("y=" + Y);
            sb.AppendLine("taskbar=" + (Taskbar ? "1" : "0"));
            sb.AppendLine("dock=" + DockOffset);
            sb.AppendLine("compact=" + (Compact ? "1" : "0"));
            sb.AppendLine("glass=" + Glass);
            sb.AppendLine("gpu=" + Gpu);
            sb.AppendLine("network=" + (Network ? "1" : "0"));
            sb.AppendLine("gpudetail=" + (GpuDetail ? "1" : "0"));
            try { File.WriteAllText(FilePath, sb.ToString()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // ---------------------------------------------------------------- readings

    class GpuInfo
    {
        public string Name;
        public ulong DedicatedMemory, SharedMemory;
        public List<Native.LUID> Ids = new List<Native.LUID>();
        public List<string> Luids = new List<string>(); // as written in the counter names
    }

    class Sample
    {
        public double? Cpu, Gpu, Ram;
        public string GpuName = "";
        public double RamUsedGb, RamTotalGb;
        public double? GpuTemp, GpuMemUsedGb; // null when the GPU does not report it
        public double GpuMemTotalGb;
        public double? Down, Up; // bytes per second
    }

    /// Reads usage. Used from one background thread only, apart from SelectedGpu and Gpus.
    class Sampler : IDisposable
    {
        public volatile string SelectedGpu = "";
        public volatile List<GpuInfo> Gpus = new List<GpuInfo>();

        /// Where the app icons on the taskbar end, in physical pixels; 0 when not known.
        public volatile int IconsRight;

        IntPtr query, counter, dedicated, shared;
        readonly Dictionary<ulong, ulong[]> lastNet = new Dictionary<ulong, ulong[]>();
        readonly Stopwatch netClock = new Stopwatch();
        ulong lastIdle, lastTotal;
        DateTime lastGpuScan = DateTime.MinValue;

        public Sampler()
        {
            ScanGpus();
            if (Native.PdhOpenQuery(null, IntPtr.Zero, out query) != 0 ||
                Native.PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out counter) != 0)
                counter = IntPtr.Zero;
            if (query != IntPtr.Zero)
            {
                if (Native.PdhAddEnglishCounter(query, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out dedicated) != 0) dedicated = IntPtr.Zero;
                if (Native.PdhAddEnglishCounter(query, @"\GPU Adapter Memory(*)\Shared Usage", IntPtr.Zero, out shared) != 0) shared = IntPtr.Zero;
            }
            Read();
        }

        void ScanGpus()
        {
            lastGpuScan = DateTime.UtcNow;
            try { Gpus = Dxgi.ListGpus(); }
            catch (Exception) { /* keep the previous list; the GPU row shows a dash if there is none */ }
        }

        public Sample Read()
        {
            var s = new Sample();
            s.Cpu = ReadCpu();

            var mem = new Native.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX));
            if (Native.GlobalMemoryStatusEx(ref mem))
            {
                double gb = 1024.0 * 1024 * 1024;
                s.RamTotalGb = mem.ullTotalPhys / gb;
                s.RamUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / gb;
                s.Ram = 100 * s.RamUsedGb / s.RamTotalGb;
            }

            ReadNetwork(s);
            ReadGpu(s);
            return s;
        }

        /// Adds up every connected physical adapter. VPN and virtual adapters are left out, as their traffic
        /// also passes through a physical one and would be counted twice.
        void ReadNetwork(Sample s)
        {
            IntPtr table;
            if (Native.GetIfTable2(out table) != 0) return;
            try
            {
                double seconds = netClock.Elapsed.TotalSeconds;
                bool first = !netClock.IsRunning;
                netClock.Restart();
                ulong down = 0, up = 0;
                int count = Marshal.ReadInt32(table);
                for (int i = 0; i < count; i++)
                {
                    IntPtr row = IntPtr.Add(table, 8 + i * 1352); // MIB_IF_ROW2
                    int flags = Marshal.ReadByte(row, 1152);
                    if ((flags & 1) == 0 || (flags & 2) != 0 || Marshal.ReadInt32(row, 1156) != 1) continue; // hardware, not a filter, up
                    ulong id = (ulong)Marshal.ReadInt64(row, 0);
                    ulong rx = (ulong)Marshal.ReadInt64(row, 1208), tx = (ulong)Marshal.ReadInt64(row, 1280);
                    ulong[] last;
                    if (lastNet.TryGetValue(id, out last) && rx >= last[0] && tx >= last[1]) { down += rx - last[0]; up += tx - last[1]; }
                    lastNet[id] = new[] { rx, tx };
                }
                if (first || seconds < 0.05) return;
                s.Down = down / seconds;
                s.Up = up / seconds;
            }
            finally { Native.FreeMibTable(table); }
        }

        /// Finds the end of the app icons, so the strip can shrink before it would cover one.
        public void FindIcons()
        {
            try
            {
                var bar = Native.FindWindow("Shell_TrayWnd", null);
                if (bar == IntPtr.Zero) { IconsRight = 0; return; }
                double right = 0;
                foreach (AutomationElement e in AutomationElement.FromHandle(bar).FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ClassNameProperty, "Taskbar.TaskListButtonAutomationPeer")))
                {
                    var r = e.Current.BoundingRectangle;
                    if (!r.IsEmpty) right = Math.Max(right, r.Right);
                }
                IconsRight = (int)right;
            }
            catch (Exception) { IconsRight = 0; } // Explorer restarting, or a taskbar that does not say: show everything
        }

        double? ReadCpu()
        {
            ulong idle, kernel, user;
            if (!Native.GetSystemTimes(out idle, out kernel, out user)) return null;
            ulong total = kernel + user; // kernel time already includes idle
            double? result = null;
            if (lastTotal != 0 && total > lastTotal)
                result = Clamp(100.0 * (1 - (double)(idle - lastIdle) / (total - lastTotal)));
            lastIdle = idle; lastTotal = total;
            return result;
        }

        void ReadGpu(Sample s)
        {
            // Default is the GPU with the most memory of its own: the graphics card on a laptop with two GPUs.
            GpuInfo gpu = null;
            foreach (var g in Gpus)
                if (g.Name == SelectedGpu) { gpu = g; break; }
                else if (gpu == null || g.DedicatedMemory > gpu.DedicatedMemory) gpu = g;
            if (gpu == null)
            {
                if ((DateTime.UtcNow - lastGpuScan).TotalSeconds > 60) ScanGpus();
                return;
            }
            s.GpuName = gpu.Name;
            if (counter == IntPtr.Zero || Native.PdhCollectQueryData(query) != 0) return;

            // Same method as Task Manager: add up all processes per engine, then show the busiest engine.
            var engines = new Dictionary<string, double>();
            bool seen = ReadCounter(counter, gpu, engines);
            // Adapter ids change after a driver update or reset, so look again if ours has gone.
            if (!seen && (DateTime.UtcNow - lastGpuScan).TotalSeconds > 60) ScanGpus();
            double max = 0;
            foreach (double v in engines.Values) max = Math.Max(max, v);
            s.Gpu = Clamp(max);

            // Graphics built into the processor have almost no memory of their own and use part of the RAM.
            const double gb = 1024.0 * 1024 * 1024;
            bool own = gpu.DedicatedMemory > gb;
            var memory = new Dictionary<string, double>();
            if (ReadCounter(own ? dedicated : shared, gpu, memory))
            {
                double used = 0;
                foreach (double v in memory.Values) used += v;
                s.GpuMemUsedGb = used / gb;
                s.GpuMemTotalGb = (own ? gpu.DedicatedMemory : gpu.SharedMemory) / gb;
            }
            foreach (var id in gpu.Ids)
                if (!s.GpuTemp.HasValue) s.GpuTemp = Native.GpuTemperature(id);
        }

        /// Adds the counter's values for one GPU to totals, by name without the process part. False if that GPU is not listed.
        static bool ReadCounter(IntPtr handle, GpuInfo gpu, Dictionary<string, double> totals)
        {
            if (handle == IntPtr.Zero) return false;
            uint size = 0, count;
            const uint fmt = 0x200 | 0x8000; // double, not capped at 100
            if (Native.PdhGetFormattedCounterArray(handle, fmt, ref size, out count, IntPtr.Zero) != Native.PDH_MORE_DATA) return false;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (Native.PdhGetFormattedCounterArray(handle, fmt, ref size, out count, buf) != 0) return false;
                bool seen = false;
                int step = Marshal.SizeOf(typeof(Native.PDH_ITEM));
                for (int i = 0; i < count; i++)
                {
                    var item = (Native.PDH_ITEM)Marshal.PtrToStructure(IntPtr.Add(buf, i * step), typeof(Native.PDH_ITEM));
                    string name = Marshal.PtrToStringUni(item.szName);
                    int at = name.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
                    if (at < 0) continue;
                    string key = name.Substring(at).ToLowerInvariant();
                    if (!gpu.Luids.Exists(l => key.StartsWith(l, StringComparison.Ordinal))) continue;
                    seen = true;
                    if (item.CStatus > 1) continue; // 0 and 1 are valid data
                    double v;
                    totals.TryGetValue(key, out v);
                    totals[key] = v + item.doubleValue;
                }
                return seen;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static double Clamp(double v) { return Math.Max(0, Math.Min(100, v)); }

        public void Dispose()
        {
            if (query != IntPtr.Zero) Native.PdhCloseQuery(query);
            query = counter = dedicated = shared = IntPtr.Zero;
        }
    }

    // ---------------------------------------------------------------- window

    class WidgetWindow : Window
    {
        readonly Settings settings = Settings.Load();
        readonly Meter cpu = new Meter("CPU", Theme.Blue);
        readonly Meter gpu = new Meter("GPU", Theme.Green);
        readonly Meter ram = new Meter("RAM", Theme.Violet);
        readonly WidgetView view;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly EventWaitHandle exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Installer.ExitEventName);
        Sampler sampler;
        Thread worker;
        IntPtr hwnd, hook;
        Native.WinEventProc onForeground; // held here so it is not garbage collected while Windows uses it
        bool docked, dragging;

        public WidgetWindow()
        {
            Title = "SysPulse";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = true;
            Content = view = new WidgetView(cpu, gpu, ram);
            ApplySize();

            ContextMenu = new ContextMenu { Style = (Style)Theme.Styles["Menu"] };
            // Before it opens, not after: taking the foreground raises the widget, which would then cover the menu.
            ContextMenuOpening += delegate { BuildMenu(); Native.SetForegroundWindow(hwnd); };
            BuildMenu();
            SourceInitialized += OnReady;
            MouseLeftButtonDown += OnPress;
            Closed += OnClosed;
        }

        void ApplySize()
        {
            view.Compact = docked || settings.Compact;
            if (!docked) { view.ShowNetwork = settings.Network; view.ShowGpuDetail = settings.GpuDetail; }
            var s = view.WantedSize();
            Width = s.Width; Height = s.Height;
            view.InvalidateVisual();
        }

        void OnReady(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            // Tool window: not in Alt+Tab. No-activate: clicking it never takes focus from your app.
            int ex = Native.GetWindowLong(hwnd, -20);
            Native.SetWindowLong(hwnd, -20, ex | 0x80 | 0x08000000);
            docked = settings.Taskbar;
            ApplySize();
            ApplyGlass();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Place));
            // Clicking the taskbar raises it above us, so go back on top as soon as the active window changes.
            onForeground = delegate
            {
                KeepInFront();
                var again = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                again.Tick += delegate { again.Stop(); KeepInFront(); };
                again.Start();
            };
            hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, onForeground, 0, 0, 0);
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            worker = new Thread(Work) { IsBackground = true, Name = "sampler" };
            worker.Start();
        }

        void ApplyGlass()
        {
            if (docked) { Glass.Clear(this, hwnd); return; }
            Glass.Round(hwnd);
            byte tint = settings.Glass == "clear" ? (byte)0x70 : settings.Glass == "solid" ? (byte)0xFF : (byte)0xB4;
            Glass.Blur(this, hwnd, tint);
        }

        void Work()
        {
            using (sampler = new Sampler { SelectedGpu = settings.Gpu })
            {
                var waits = new WaitHandle[] { stop, exitSignal };
                int delay = 400, ticks = 0;
                while (true)
                {
                    int hit = WaitHandle.WaitAny(waits, delay);
                    if (hit == 0) return;
                    if (hit == 1) { Dispatcher.BeginInvoke(new Action(Close)); return; }
                    delay = 1000;
                    var s = sampler.Read();
                    if (settings.Taskbar && ticks++ % 5 == 0) sampler.FindIcons();
                    Dispatcher.BeginInvoke(new Action(() => Show(s)));
                }
            }
        }

        void Show(Sample s)
        {
            cpu.Detail = Environment.ProcessorCount + " threads";
            gpu.Detail = ShortName(s.GpuName);
            ram.Detail = string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0} GB", s.RamUsedGb, s.RamTotalGb);
            view.Temperature = s.GpuTemp;
            view.GpuMemory = s.GpuMemUsedGb.HasValue
                ? string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0} GB", s.GpuMemUsedGb.Value, s.GpuMemTotalGb) : "";
            if (s.Down.HasValue && s.Up.HasValue) view.PushNetwork(s.Down.Value, s.Up.Value);
            cpu.Push(s.Cpu); gpu.Push(s.Gpu); ram.Push(s.Ram);
            view.Advance();
            KeepInFront();
        }

        void KeepInFront()
        {
            if (ContextMenu.IsOpen || dragging) return;
            if (settings.Taskbar) { Place(); return; }
            Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200);
        }

        static string ShortName(string n)
        {
            foreach (string s in new[] { "NVIDIA ", "GeForce ", "AMD ", "(R)", "(TM)", " Laptop GPU" }) n = n.Replace(s, "");
            return n.Trim();
        }

        // ---- in the taskbar. Windows 11 has no public way to add to it, so the strip sits exactly over its free space.

        void Place()
        {
            var taskbar = Native.FindWindow("Shell_TrayWnd", null);
            Native.RECT bar;
            bool found = Native.GetWindowRect(taskbar, out bar);
            // A taskbar on the left or right edge is too narrow for the strip: use the floating widget there.
            bool dock = settings.Taskbar && !(found && bar.Bottom - bar.Top > bar.Right - bar.Left);
            if (dock != docked)
            {
                docked = dock;
                ApplySize();
                ApplyGlass();
                UpdateLayout();
            }
            if (!dock)
            {
                Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);
                RestorePosition();
                return;
            }

            var screen = MonitorOf(bar).rcMonitor;
            int visible = Math.Min(bar.Bottom, screen.Bottom) - Math.Max(bar.Top, screen.Top);
            if (!found || visible < (bar.Bottom - bar.Top) / 2 || IsFullscreen(screen))
            {
                Native.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | 0x4 | 0x10 | 0x80); // hide
                return;
            }

            bool light = Glass.TaskbarIsLight();
            if (view.Light != light) { view.Light = light; view.InvalidateVisual(); }

            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            double height = (bar.Bottom - bar.Top) / scale;
            if (Math.Abs(Height - height) > 0.1) { Height = height; UpdateLayout(); }
            int right = TrayLeft(taskbar, bar) - settings.DockOffset;
            Fit(right, scale);
            var b = Bounds();
            int x = Math.Max(bar.Left, right - (b.Right - b.Left));
            Native.SetWindowPos(hwnd, new IntPtr(-1), x, bar.Top, 0, 0, 0x1 | 0x10 | 0x40 | 0x200); // on top and shown
        }

        /// Drops the extra parts while the app icons need the room, and brings them back afterwards.
        void Fit(int right, double scale)
        {
            int icons = sampler == null ? 0 : sampler.IconsRight;
            // Not limited when the icons are unknown, or when the strip was dragged to the left of them.
            double room = icons > 0 && right > icons ? (right - icons) / scale : double.MaxValue;
            bool net = settings.Network, detail = settings.GpuDetail;
            if (WidgetView.StripWidth(net, detail) > room) detail = false;
            if (WidgetView.StripWidth(net, detail) > room) net = false;
            view.ShowNetwork = net; view.ShowGpuDetail = detail;
            double w = WidgetView.StripWidth(net, detail);
            if (Math.Abs(Width - w) < 0.1) return;
            Width = w;
            view.InvalidateVisual();
            UpdateLayout();
        }

        static int TrayLeft(IntPtr taskbar, Native.RECT bar)
        {
            Native.RECT tray;
            var h = Native.FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            return Native.GetWindowRect(h, out tray) && tray.Left > bar.Left && tray.Left < bar.Right ? tray.Left : bar.Right - 260;
        }

        /// True while a game, video or presentation covers the taskbar's screen; the strip then hides with the taskbar.
        bool IsFullscreen(Native.RECT screen)
        {
            var h = Native.GetForegroundWindow();
            Native.RECT r;
            if (h == IntPtr.Zero || h == hwnd || !Native.GetWindowRect(h, out r)) return false;
            if (r.Left > screen.Left || r.Top > screen.Top || r.Right < screen.Right || r.Bottom < screen.Bottom) return false;
            int style = Native.GetWindowLong(h, -16);
            if ((style & 0x01000000) != 0 && (style & 0x00C00000) == 0x00C00000) return false; // an ordinary maximized window
            var name = new StringBuilder(64);
            Native.GetClassName(h, name, name.Capacity);
            // The desktop, Start, Search and Task View also fill the screen, but leave the taskbar showing.
            return Array.IndexOf(new[] { "Progman", "WorkerW", "Shell_TrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow" }, name.ToString()) < 0;
        }

        void SetTaskbar(bool on)
        {
            settings.Taskbar = on;
            settings.Save();
            Place();
        }

        // ---- floating position, kept in physical pixels so it is right on any mix of displays

        Native.RECT Bounds()
        {
            Native.RECT r;
            Native.GetWindowRect(hwnd, out r);
            return r;
        }

        static Native.MONITORINFO MonitorOf(Native.RECT r)
        {
            var mi = new Native.MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            Native.GetMonitorInfo(Native.MonitorFromRect(ref r, 2), ref mi);
            return mi;
        }

        void MoveTo(int x, int y)
        {
            Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, 0x1 | 0x4 | 0x10);
        }

        void RestorePosition()
        {
            if (settings.X.HasValue && settings.Y.HasValue)
            {
                MoveTo(settings.X.Value, settings.Y.Value);
                KeepOnScreen();
                return;
            }
            var r = new Native.RECT(); // the primary display starts at 0,0
            r.Right = r.Bottom = 1;
            var work = MonitorOf(r).rcWork;
            MoveTo(work.Left + 1, work.Top + 1); // take on that display's scaling before measuring
            var b = Bounds();
            // Bottom right: the top right corner would cover the close button of maximized windows.
            MoveTo(work.Right - (b.Right - b.Left) - 16, work.Bottom - (b.Bottom - b.Top) - 16);
        }

        void KeepOnScreen()
        {
            var b = Bounds();
            var m = MonitorOf(b).rcMonitor;
            int x = Math.Max(m.Left, Math.Min(b.Left, m.Right - (b.Right - b.Left)));
            int y = Math.Max(m.Top, Math.Min(b.Top, m.Bottom - (b.Bottom - b.Top)));
            if (x != b.Left || y != b.Top) MoveTo(x, y);
        }

        void SavePosition()
        {
            var b = Bounds();
            settings.X = b.Left; settings.Y = b.Top;
            settings.Save();
        }

        void OnDisplayChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Place));
        }

        void OnPress(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) { if (!docked) ToggleCompact(); return; }
            var before = Bounds();
            dragging = true;
            try { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
            finally { dragging = false; }
            var after = Bounds();
            if (before.Left == after.Left && before.Top == after.Top) return;
            if (docked)
            {
                // Keep where it was dropped along the taskbar, and snap back into it.
                var taskbar = Native.FindWindow("Shell_TrayWnd", null);
                Native.RECT bar;
                if (Native.GetWindowRect(taskbar, out bar))
                    settings.DockOffset = Math.Max(0, Math.Min(TrayLeft(taskbar, bar) - after.Right, bar.Right - bar.Left));
                settings.Save();
                Place();
                return;
            }
            KeepOnScreen();
            SavePosition();
        }

        void ToggleCompact()
        {
            var old = Bounds();
            settings.Compact = !settings.Compact;
            ApplySize();
            UpdateLayout();
            StayAttached(old);
        }

        void StayAttached(Native.RECT old)
        {
            // Stay attached to whichever side of the screen the widget sits on.
            var now = Bounds();
            var m = MonitorOf(old).rcMonitor;
            bool right = old.Left + old.Right > m.Left + m.Right, bottom = old.Top + old.Bottom > m.Top + m.Bottom;
            MoveTo(right ? old.Right - (now.Right - now.Left) : old.Left,
                   bottom ? old.Bottom - (now.Bottom - now.Top) : old.Top);
            KeepOnScreen();
            SavePosition();
        }

        // ---- right-click menu

        public static MenuItem Item(string icon, string text, bool isChecked, Action click)
        {
            var i = new MenuItem { Tag = icon, IsChecked = isChecked, Style = (Style)Theme.Styles["MenuItem"] };
            i.Header = new TextBlock { Text = text };
            if (click != null) i.Click += delegate { click(); };
            return i;
        }

        void BuildMenu()
        {
            // Icons are characters of Segoe Fluent Icons, the Windows 11 icon font.
            var items = ContextMenu.Items;
            items.Clear();
            Look.AddTo(items);
            items.Add(Item("\uE75B", "Show in taskbar", settings.Taskbar, () => SetTaskbar(!settings.Taskbar)));
            if (!docked)
            {
                items.Add(settings.Compact ? Item("\uE740", "Expand", false, ToggleCompact) : Item("\uE73F", "Compact", false, ToggleCompact));
                var look = Item("\uE790", "Background", false, null);
                foreach (string name in new[] { "Clear", "Frosted", "Solid" })
                {
                    string key = name.ToLowerInvariant();
                    look.Items.Add(Item("", name, settings.Glass == key, () => { settings.Glass = key; ApplyGlass(); settings.Save(); }));
                }
                items.Add(look);
            }

            var show = Item("\uE7B3", "Show", false, null);
            show.Items.Add(Item("", "Network speed", settings.Network, () => { settings.Network = !settings.Network; PartsChanged(); }));
            show.Items.Add(Item("", "GPU temperature and memory", settings.GpuDetail, () => { settings.GpuDetail = !settings.GpuDetail; PartsChanged(); }));
            items.Add(show);

            if (sampler != null && sampler.Gpus.Count > 1)
            {
                var pick = Item("\uE7F4", "GPU to show", false, null);
                foreach (var g in sampler.Gpus)
                {
                    string name = g.Name;
                    pick.Items.Add(Item("", ShortName(name), ShortName(name) == gpu.Detail, () =>
                    {
                        sampler.SelectedGpu = settings.Gpu = name;
                        gpu.History.Clear();
                        settings.Save();
                    }));
                }
                items.Add(pick);
            }

            items.Add(Item("\uE777", "Reset position", false, () => { if (docked) settings.DockOffset = 0; else settings.X = settings.Y = null; settings.Save(); Place(); }));
            AddShared(items, Close);
        }

        /// The part of the menu that the widget and the wallpapers have in common.
        public static void AddShared(ItemCollection items, Action exit)
        {
            int minutes = Saver.Minutes;
            var saver = Item("\uE708", "Screen saver", false, null);
            if (minutes > 0) saver.Items.Add(Item("\uE72E", "Lock now", false, Saver.Lock));
            foreach (int m in new[] { 3, 5, 10, 30 })
            {
                int after = m;
                saver.Items.Add(Item("", "Start after " + m + " minutes", minutes == m, () => ChangeSaver(() => Saver.TurnOn(after))));
            }
            saver.Items.Add(Item("", "Off", minutes == 0, () => ChangeSaver(Saver.TurnOff)));
            items.Add(saver);
            bool auto = Installer.AutoStart;
            items.Add(Item("\uE7E8", "Start with Windows", auto, () => { Installer.AutoStart = !auto; }));
            items.Add(Look.Line());
            items.Add(Item("\uE711", "Exit", false, exit));
        }

        static void ChangeSaver(Action change)
        {
            try { change(); }
            catch (Exception ex) { FluentDialog.Tell("The screen saver could not be changed.", ex.Message); }
        }

        void PartsChanged()
        {
            settings.Save();
            if (docked) { Place(); return; }
            var old = Bounds();
            ApplySize();
            UpdateLayout();
            StayAttached(old);
        }

        void OnClosed(object sender, EventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
            stop.Set();
            if (worker != null) worker.Join(2000);
        }
    }

    // ---------------------------------------------------------------- Windows APIs

    static class Dxgi
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Desc1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }

        // The underscore methods only hold their place in the COM vtable.
        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFactory1
        {
            void _SetPrivateData(); void _SetPrivateDataInterface(); void _GetPrivateData(); void _GetParent();
            void _EnumAdapters(); void _MakeWindowAssociation(); void _GetWindowAssociation(); void _CreateSwapChain(); void _CreateSoftwareAdapter();
            [PreserveSig] int EnumAdapters1(uint index, out IAdapter1 adapter);
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAdapter1
        {
            void _SetPrivateData(); void _SetPrivateDataInterface(); void _GetPrivateData(); void _GetParent();
            void _EnumOutputs(); void _GetDesc(); void _CheckInterfaceSupport();
            [PreserveSig] int GetDesc1(out Desc1 desc);
        }

        [DllImport("dxgi.dll")]
        static extern int CreateDXGIFactory1([MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IFactory1 factory);

        public static List<GpuInfo> ListGpus()
        {
            var list = new List<GpuInfo>();
            IFactory1 factory;
            Marshal.ThrowExceptionForHR(CreateDXGIFactory1(typeof(IFactory1).GUID, out factory));
            try
            {
                IAdapter1 a;
                for (uint i = 0; factory.EnumAdapters1(i, out a) == 0; i++)
                {
                    Desc1 d;
                    int hr = a.GetDesc1(out d);
                    Marshal.ReleaseComObject(a);
                    if (hr != 0 || (d.Flags & 2) != 0) continue; // 2 = software renderer
                    var g = list.Find(x => x.Name == d.Description);
                    if (g == null) list.Add(g = new GpuInfo { Name = d.Description });
                    g.DedicatedMemory = Math.Max(g.DedicatedMemory, d.DedicatedVideoMemory.ToUInt64());
                    g.SharedMemory = Math.Max(g.SharedMemory, d.SharedSystemMemory.ToUInt64());
                    g.Ids.Add(new Native.LUID { Low = d.LuidLow, High = d.LuidHigh });
                    g.Luids.Add(string.Format("luid_0x{0:x8}_0x{1:x8}_", d.LuidHigh, d.LuidLow));
                }
            }
            finally { Marshal.ReleaseComObject(factory); }
            return list;
        }
    }

    static class Native
    {
        public const uint PDH_MORE_DATA = 0x800007D2;

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [StructLayout(LayoutKind.Explicit, Size = 24)] // 64-bit layout; the exe is built x64
        public struct PDH_ITEM
        {
            [FieldOffset(0)] public IntPtr szName;
            [FieldOffset(8)] public uint CStatus;
            [FieldOffset(16)] public double doubleValue;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID { public uint Low; public int High; }
        [StructLayout(LayoutKind.Sequential)]
        struct OpenAdapter { public LUID Luid; public uint Handle; }
        [StructLayout(LayoutKind.Sequential)]
        struct QueryAdapter { public uint Handle; public int Type; public IntPtr Data; public uint Size; }

        [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapter a);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref QueryAdapter q);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint handle);

        /// Degrees Celsius from the graphics driver, by the route Task Manager uses. Works for any brand, without admin rights.
        public static double? GpuTemperature(LUID id)
        {
            var a = new OpenAdapter { Luid = id };
            if (D3DKMTOpenAdapterFromLuid(ref a) != 0) return null;
            const int size = 64; // D3DKMT_ADAPTER_PERFDATA
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                for (int i = 0; i < size; i += 8) Marshal.WriteInt64(p, i, 0);
                var q = new QueryAdapter { Handle = a.Handle, Type = 62, Data = p, Size = size };
                if (D3DKMTQueryAdapterInfo(ref q) != 0) return null;
                int tenths = Marshal.ReadInt32(p, 56);
                return tenths > 0 && tenths < 2000 ? tenths / 10.0 : (double?)null;
            }
            finally
            {
                Marshal.FreeHGlobal(p);
                D3DKMTCloseAdapter(ref a.Handle);
            }
        }

        [DllImport("iphlpapi.dll")] public static extern int GetIfTable2(out IntPtr table);
        [DllImport("iphlpapi.dll")] public static extern void FreeMibTable(IntPtr table);

        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
        public static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
        public static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] public static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
        public static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);
        [DllImport("pdh.dll")] public static extern uint PdhCloseQuery(IntPtr query);

        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int index, int value);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder name, int max);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        public delegate bool MonitorProc(IntPtr monitor, IntPtr dc, ref RECT r, IntPtr p);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr p);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
    }
}
