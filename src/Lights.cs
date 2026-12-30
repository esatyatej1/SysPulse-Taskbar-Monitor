// Copyright (c) 2026 Satya Tej Enumula. See LICENSE-WALLPAPER.md: the credit shown on screen must stay.
// Makes keyboard and case lights follow the wallpaper. Off until chosen in the menu.
// Talks to lights that follow the open HID LampArray standard, the one behind Dynamic Lighting in Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace SysPulse
{
    class Lights : IDisposable
    {
        const string Key = @"Software\SysPulse", Name = "Lights";

        public static bool On
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && k.GetValue(Name) != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                    if (value) k.SetValue(Name, 1); else k.DeleteValue(Name, false);
            }
        }

        public static bool Present
        {
            get
            {
                var all = LampDevice.Find();
                foreach (var d in all) d.Dispose();
                return all.Count > 0;
            }
        }

        readonly List<LampDevice> devices = LampDevice.Find();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly object gate = new object();
        readonly Thread thread;
        bool ready;

        public Lights()
        {
            thread = new Thread(Work) { IsBackground = true, Name = "lights", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        /// New readings, about once a second. Ribbons is null while Silicon is showing.
        public void Follow(Sample s, Details d, Ribbons ribbons)
        {
            double gpu = (s.Gpu ?? 0) / 100, memory = (s.Ram ?? 0) / 100, net = Math.Min(1, Math.Sqrt(((s.Down ?? 0) + (s.Up ?? 0)) / 20e6));
            var cores = ribbons == null ? AcrossTheScreen(d.Cores) : null;
            lock (gate)
            {
                foreach (var device in devices)
                    foreach (var lamp in device.Lamps)
                        lamp.Want = ribbons != null ? ribbons.Light(lamp.X, (s.Cpu ?? 0) / 100, gpu, net) : Silicon(lamp, cores, gpu, net, memory);
                ready = true;
            }
        }

        // ------------------------------------------------------------ the colours of the Silicon wallpaper, as in its program

        /// The cores from left to right, the way the camera sees the chip.
        static double[] AcrossTheScreen(double[] cores)
        {
            int n = Math.Min(64, cores.Length), cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(n * 1.5)));
            var place = new double[n]; var load = new double[n];
            for (int i = 0; i < n; i++)
            {
                place[i] = i % cols * 8.4 - i / cols * 4.9;
                load[i] = Math.Max(0, Math.Min(1, cores[i] / 100));
            }
            Array.Sort(place, load);
            return load;
        }

        static double[] Silicon(Lamp lamp, double[] cores, double gpu, double net, double memory)
        {
            var c = new double[3];
            if (lamp.Keys)
            {
                // The cores above this part of the keyboard. Busy ones shine more, as they do on the screen.
                double sum = 0, bright = 0, lead = 0, near = 0, at = lamp.X * (cores.Length - 1), wide = Math.Max(1, cores.Length / 9.0);
                for (int i = 0; i < cores.Length; i++)
                {
                    double l = cores[i], close = Math.Exp(-(i - at) * (i - at) / (2 * wide * wide)), w = close * (0.002 + l * l * l * l);
                    Add(c, Glow(l), w);
                    sum += w; near += close; bright += close * l; lead += w * l;
                }
                if (sum <= 0) return c;
                return Scale(c, (0.45 + 0.55 * (bright / near + lead / sum) / 2) / sum);
            }
            if (lamp.Y > 0.5) { Add(c, Tint.Now.Edge, 0.15 + 0.85 * memory); return c; } // the lit edge of the plate
            // The wires: the theme's colour for the graphics card, amber the network. Lights of their own, as mixed they would be white.
            if (lamp.Y < 0.01) Add(c, Tint.Now.Wire, 0.2 + 0.8 * gpu); else Add(c, new[] { 1, 0.42, 0.1 }, 0.12 + 0.88 * net);
            return c;
        }

        static double[] Glow(double l)
        {
            double a = Step(0.1, 0.8, l), b = Step(0.82, 0.92, l);
            var c = new double[3];
            Add(c, Tint.Now.Low, (1 - a) * (1 - b));
            Add(c, Tint.Now.High, a * (1 - b));
            Add(c, Tint.Now.Hot, b);
            return c;
        }

        static double Step(double from, double to, double x) { x = Math.Max(0, Math.Min(1, (x - from) / (to - from))); return x * x * (3 - 2 * x); }
        static double[] Scale(double[] c, double by) { for (int i = 0; i < 3; i++) c[i] *= by; return c; }
        public static void Add(double[] to, double[] c, double by) { for (int i = 0; i < 3; i++) to[i] += c[i] * by; }

        /// Screen colours are stored for the eye; lights need the real amount of light.
        public static double[] Linear(Color c) { return new[] { Math.Pow(c.R / 255.0, 2.2), Math.Pow(c.G / 255.0, 2.2), Math.Pow(c.B / 255.0, 2.2) }; }

        // ------------------------------------------------------------ sending

        void Work()
        {
            var clock = Stopwatch.StartNew();
            double last = 0, claimed = -10;
            while (!stop.WaitOne(45))
            {
                double now = clock.Elapsed.TotalSeconds, ease = 1 - Math.Exp(-Math.Min(0.2, now - last) * 2.4);
                last = now;
                lock (gate)
                {
                    if (!ready) continue;
                    foreach (var d in devices)
                        foreach (var lamp in d.Lamps)
                            for (int i = 0; i < 3; i++) lamp.Now[i] += (lamp.Want[i] - lamp.Now[i]) * ease;
                }
                bool claim = now - claimed > 5; // other lighting programs may have taken the lights since
                if (claim) claimed = now;
                foreach (var d in devices)
                {
                    if (claim) d.Own(true);
                    d.Send(now);
                }
            }
        }

        /// Gives the lights back to the program or the keyboard that had them.
        public void Dispose()
        {
            stop.Set();
            thread.Join(2000);
            foreach (var d in devices) { d.Own(false); d.Dispose(); }
        }
    }

    class Lamp
    {
        public double X, Y; // 0 to 1, from the left and from the back
        public bool Keys;
        public double[] Want = new double[3], Now = new double[3];
    }

    /// One keyboard or other device with lights.
    class LampDevice : IDisposable
    {
        const int Size = 51, PerReport = 8; // the layout Microsoft publishes for device makers. Others are left alone
        public readonly List<Lamp> Lamps = new List<Lamp>();
        SafeFileHandle handle;
        byte ask, answer, colors, control;
        byte[][] sent;

        public static List<LampDevice> Find()
        {
            var found = new List<LampDevice>();
            Guid hid;
            HidD_GetHidGuid(out hid);
            int length;
            if (CM_Get_Device_Interface_List_Size(out length, ref hid, null, 0) != 0 || length < 2) return found;
            var names = new char[length];
            if (CM_Get_Device_Interface_List(ref hid, null, names, length, 0) != 0) return found;
            foreach (string path in new string(names).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var d = new LampDevice();
                if (d.Open(path)) found.Add(d); else d.Dispose();
            }
            return found;
        }

        bool Open(string path)
        {
            // First without any access, which only allows a look at what it is.
            using (var look = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                if (look.IsInvalid || !Fits(look)) return false;
            handle = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (handle.IsInvalid) return false;
            var b = new byte[Size];
            b[0] = 1;
            if (!HidD_GetFeature(handle, b, Size)) return false;
            int count = BitConverter.ToUInt16(b, 1);
            double w = Math.Max(1, BitConverter.ToInt32(b, 3)), h = Math.Max(1, BitConverter.ToInt32(b, 7));
            if (count < 1 || count > 256) return false;
            for (int i = 0; i < count; i++)
            {
                var q = new byte[Size];
                q[0] = ask; q[1] = (byte)i; q[2] = (byte)(i >> 8);
                var a = new byte[Size];
                a[0] = answer;
                if (!HidD_SetFeature(handle, q, Size) || !HidD_GetFeature(handle, a, Size) || BitConverter.ToUInt16(a, 1) != i) return false;
                Lamps.Add(new Lamp
                {
                    X = Math.Max(0, Math.Min(1, BitConverter.ToInt32(a, 3) / w)), Y = Math.Max(0, Math.Min(1, BitConverter.ToInt32(a, 7) / h)),
                    Keys = (BitConverter.ToInt32(a, 19) & 1) != 0
                });
            }
            sent = new byte[(count + PerReport - 1) / PerReport][];
            return true;
        }

        bool Fits(SafeFileHandle h)
        {
            IntPtr p;
            if (!HidD_GetPreparsedData(h, out p)) return false;
            try
            {
                var caps = new ushort[64];
                if (HidP_GetCaps(p, caps) != 0x110000 || caps[1] != 0x59 || caps[0] != 1 || caps[4] != Size) return false;
                byte about = 0;
                for (int kind = 0; kind < 2; kind++)
                {
                    ushort n = 200;
                    var v = new byte[72 * n];
                    if ((kind == 0 ? HidP_GetValueCaps(2, v, ref n, p) : HidP_GetButtonCaps(2, v, ref n, p)) != 0x110000) continue;
                    for (int i = 0; i < n; i++)
                    {
                        byte id = v[i * 72 + 2];
                        switch (BitConverter.ToUInt16(v, i * 72 + 8))
                        {
                            case 0x02: about = id; break;
                            case 0x20: ask = id; break;
                            case 0x22: answer = id; break;
                            case 0x50: colors = id; break;
                            case 0x70: control = id; break;
                        }
                    }
                }
                return about == 1 && ask != 0 && answer != 0 && colors != 0 && control != 0;
            }
            finally { HidD_FreePreparsedData(p); }
        }

        /// True takes the lights, false returns them.
        public void Own(bool mine)
        {
            var b = new byte[Size];
            b[0] = control; b[1] = (byte)(mine ? 0 : 1);
            HidD_SetFeature(handle, b, Size);
            if (mine) Array.Clear(sent, 0, sent.Length);
        }

        public void Send(double time)
        {
            bool changed = false;
            var next = new byte[sent.Length][];
            for (int part = 0; part < next.Length; part++)
            {
                var b = next[part] = new byte[Size];
                int first = part * PerReport, n = Math.Min(PerReport, Lamps.Count - first);
                b[0] = colors; b[1] = (byte)n;
                if (part == next.Length - 1) b[2] = 1; // show them all together
                for (int i = 0; i < n; i++)
                {
                    var lamp = Lamps[first + i];
                    double alive = 0.9 + 0.1 * Math.Sin(time * 1.1 + lamp.X * 5 + lamp.Y * 3);
                    b[3 + i * 2] = (byte)(first + i); b[4 + i * 2] = (byte)((first + i) >> 8);
                    for (int j = 0; j < 3; j++) b[19 + i * 4 + j] = (byte)Math.Max(0, Math.Min(255, Math.Round(255 * lamp.Now[j] * alive)));
                    b[22 + i * 4] = 255;
                }
                if (sent[part] == null || !Same(sent[part], b)) changed = true;
            }
            if (!changed) return;
            foreach (var b in next) HidD_SetFeature(handle, b, Size);
            sent = next;
        }

        static bool Same(byte[] a, byte[] b) { for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

        public void Dispose() { if (handle != null) handle.Dispose(); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_Size(out int length, ref Guid kind, string device, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List(ref Guid kind, string device, [Out] char[] list, int length, int flags);
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid id);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int size);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int size);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, [Out] ushort[] caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int kind, [Out] byte[] v, ref ushort n, IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int kind, [Out] byte[] v, ref ushort n, IntPtr p);
    }
}
