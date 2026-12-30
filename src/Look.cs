// Copyright (c) 2026 Satya Tej Enumula. See LICENSE-WALLPAPER.md: the credit shown on screen must stay.
// SysPulse shows one thing at a time: the widget, or one of the two live wallpapers. This holds the choice.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;

namespace SysPulse
{
    static class Look
    {
        public const string Widget = "widget", Ribbons = "ribbons", Silicon = "silicon";
        /// Part of the picture of both wallpapers, on the right. There is no setting for it.
        public const string Copyright = "\u00A9 Satya Tej Enumula", CreditTitle = "Designed by";

        const string Key = @"Software\SysPulse", Name = "Look";

        public static string Current
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    var v = k == null ? null : k.GetValue(Name) as string;
                    return v == Ribbons || v == Silicon ? v : Widget;
                }
            }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(Name, value); }
        }

        public static bool IsWallpaper { get { return Current != Widget; } }

        /// A new process closes the one that is showing now, then shows the new choice.
        public static void Change(string look)
        {
            if (look == Current) return;
            Current = look;
            Process.Start(new ProcessStartInfo(Installer.SelfPath, "--switch") { WorkingDirectory = Path.GetDirectoryName(Installer.SelfPath), UseShellExecute = false });
        }

        public static void Forget()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key, true)) if (k != null) k.DeleteValue(Name, false);
        }

        /// The choices, at the top of every SysPulse menu.
        public static void AddTo(ItemCollection items)
        {
            string now = Current;
            items.Add(WidgetWindow.Item("\uE90E", "Widget", now == Widget, () => Change(Widget)));
            items.Add(WidgetWindow.Item("\uE91B", "Ribbons wallpaper", now == Ribbons, () => Change(Ribbons)));
            items.Add(WidgetWindow.Item("\uE950", "Silicon 3D wallpaper", now == Silicon, () => Change(Silicon)));
            items.Add(Line());
        }

        public static Separator Line() { return new Separator { Style = (Style)Theme.Styles["Line"] }; }
    }

    /// The small icon next to the clock while a wallpaper is showing, as there is no widget to right-click then.
    class TrayIcon : IDisposable
    {
        const int Message = 0x8001;
        readonly HwndSource window; // hidden, only receives messages
        readonly ContextMenu menu = new ContextMenu { Style = (Style)Theme.Styles["Menu"] };
        readonly Action exit;
        readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        readonly IntPtr icon;

        public TrayIcon(Action exit)
        {
            this.exit = exit;
            window = new HwndSource(new HwndSourceParameters("SysPulse menu", 0, 0) { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 });
            window.AddHook(Hook);
            var small = new IntPtr[1];
            ExtractIconEx(Installer.SelfPath, 0, null, small, 1);
            icon = small[0];
            Add();
        }

        IconData Data()
        {
            return new IconData
            {
                Size = Marshal.SizeOf(typeof(IconData)), Window = window.Handle, Id = 1, Flags = 7, Callback = Message, Icon = icon,
                Tip = "SysPulse: right-click to change", Info = "", InfoTitle = ""
            };
        }

        void Add() { var d = Data(); Shell_NotifyIcon(0, ref d); }

        IntPtr Hook(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == (int)taskbarCreated) Add(); // Explorer was restarted
            if (message == Message && ((int)l == 0x202 || (int)l == 0x205)) { Open(); handled = true; }
            return IntPtr.Zero;
        }

        public void Open()
        {
            var items = menu.Items;
            items.Clear();
            Look.AddTo(items);
            Tint.AddTo(items);
            bool lit = Lights.On;
            if (lit || Lights.Present) items.Add(WidgetWindow.Item("\uE706", "Match keyboard lights", lit, () => { Lights.On = !lit; }));
            WidgetWindow.AddShared(items, exit);
            Native.SetForegroundWindow(window.Handle); // so that a click elsewhere closes the menu
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        public void Dispose()
        {
            menu.IsOpen = false;
            var d = Data();
            Shell_NotifyIcon(2, ref d);
            if (icon != IntPtr.Zero) DestroyIcon(icon);
            window.Dispose();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct IconData
        {
            public int Size; public IntPtr Window; public int Id, Flags, Callback; public IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
            public int State, StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
            public int Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
            public int InfoFlags; public Guid Item; public IntPtr Balloon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int what, ref IconData d);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, int count);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    }
}
