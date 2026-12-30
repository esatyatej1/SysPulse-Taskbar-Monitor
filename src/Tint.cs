// Copyright (c) 2026 Satya Tej Enumula. See LICENSE-WALLPAPER.md: the credit shown on screen must stay.
// The colour themes of the wallpapers, and which of the optional readings are shown. Both are chosen in the menu.
using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace SysPulse
{
    /// One colour theme. The numbers are amounts of light, as the Silicon program and the keyboard lights use them.
    class Tint
    {
        public string Name;
        public double[] Low, High, Hot, Wire, Edge, Air, Shine, Deep; // quiet, busy and full cores, circuit lines, memory strip, then the surroundings
        public Color Label;      // small headings on Silicon
        public Color[] Sky, Bands; // Ribbons: four soft lights, then two colours each for the network, GPU and CPU ribbon

        static double[] L(double r, double g, double b) { return new[] { r, g, b }; }
        static Color C(int rgb) { return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }
        static Color[] Cs(params int[] rgb) { return Array.ConvertAll(rgb, C); }

        public static readonly Tint[] All =
        {
            new Tint
            {
                Name = "Blue", Low = L(.03, .22, 1), High = L(.1, .95, 1), Hot = L(1, .2, .04), Wire = L(.08, .5, 1), Edge = L(.42, .16, 1),
                Air = L(.12, .16, .28), Shine = L(.45, .58, .9), Deep = L(.008, .02, .055), Label = C(0x7CC4FF),
                Sky = Cs(0x1F6BFF, 0x7A3DFF, 0x00C2A8, 0x2A4BD8), Bands = Cs(0xFF9A4D, 0xFF5F9E, 0x2BE3A4, 0x28B4FF, 0x3E8BFF, 0xA06BFF)
            },
            new Tint
            {
                Name = "Purple", Low = L(.22, .04, 1), High = L(.95, .22, 1), Hot = L(1, .2, .04), Wire = L(.42, .14, 1), Edge = L(.08, .55, 1),
                Air = L(.17, .12, .28), Shine = L(.65, .48, .9), Deep = L(.024, .01, .055), Label = C(0xCDAEFF),
                Sky = Cs(0x7A2BFF, 0xC43DFF, 0x5A2BE0, 0x5A2AD8), Bands = Cs(0xFF9A4D, 0xFF5F9E, 0xFF6BE1, 0x9A5CFF, 0x7C4DFF, 0xC77BFF)
            },
            new Tint
            {
                Name = "Green", Low = L(.005, .34, .11), High = L(.22, 1, .32), Hot = L(1, .2, .04), Wire = L(.04, .8, .32), Edge = L(.06, .6, .9),
                Air = L(.10, .20, .16), Shine = L(.45, .8, .62), Deep = L(.004, .028, .02), Label = C(0x8DF0B6),
                Sky = Cs(0x00A85A, 0x0F8F7A, 0x3CC24A, 0x0B7A52), Bands = Cs(0xFFC24D, 0xC8E84A, 0x7DF06A, 0x1FD6A0, 0x22D07A, 0x2BE3C4)
            },
            new Tint // gold for full cores here, as orange would hardly show
            {
                Name = "Red", Low = L(.62, .012, .035), High = L(1, .12, .10), Hot = L(1, .62, .08), Wire = L(1, .07, .09), Edge = L(1, .10, .42),
                Air = L(.26, .13, .15), Shine = L(.9, .5, .5), Deep = L(.05, .01, .014), Label = C(0xFFA39B),
                Sky = Cs(0xE0202F, 0xB01E5A, 0xFF5A2A, 0xA81C3C), Bands = Cs(0xFFC24D, 0xFF8A3D, 0xFF6A4D, 0xFF3D6E, 0xFF3B4A, 0xFF5FA0)
            }
        };

        const string Key = @"Software\SysPulse", TintName = "Tint", HideName = "Hide";
        public const string Claude = "claude", Apps = "apps", Drives = "drives";
        static volatile Tint now = Find(Load(TintName));
        static volatile string hidden = Load(HideName); // names between bars, such as |apps|drives|

        /// Raised on the thread of the menu, which is also the one of the wallpaper.
        public static event Action Changed;

        public static Tint Now { get { return now; } }
        public static bool Shows(string part) { return hidden.IndexOf("|" + part + "|", StringComparison.Ordinal) < 0; }

        static Tint Find(string name)
        {
            foreach (var t in All) if (t.Name == name) return t;
            return All[0];
        }

        static string Load(string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key)) return (k == null ? null : k.GetValue(name) as string) ?? "";
        }

        static void Save(string name, string value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, value);
            if (Changed != null) Changed();
        }

        static void Choose(Tint t) { now = t; Save(TintName, t.Name); }

        static void Toggle(string part)
        {
            var list = new List<string>(hidden.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
            if (!list.Remove(part)) list.Add(part);
            hidden = list.Count == 0 ? "" : "|" + string.Join("|", list) + "|";
            Save(HideName, hidden);
        }

        public static void AddTo(ItemCollection items)
        {
            var color = WidgetWindow.Item("\uE790", "Colour", false, null);
            foreach (var t in All)
            {
                var one = t;
                color.Items.Add(WidgetWindow.Item("", t.Name, t == now, () => Choose(one)));
            }
            items.Add(color);
            var show = WidgetWindow.Item("\uE7B3", "Show", false, null);
            Part(show, "Claude limits", Claude);
            Part(show, "Busiest apps", Apps);
            Part(show, "Drives", Drives);
            items.Add(show);
        }

        static void Part(MenuItem menu, string text, string part) { menu.Items.Add(WidgetWindow.Item("", text, Shows(part), () => Toggle(part))); }
    }
}
