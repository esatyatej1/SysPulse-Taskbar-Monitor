// Everything SysPulse draws: the widget tiles, the right-click menu and the setup window.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace SysPulse
{
    static class Theme
    {
        public static readonly FontFamily TextFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly Color Blue = Color.FromRgb(0x4C, 0xB4, 0xFF);
        public static readonly Color Green = Color.FromRgb(0x4F, 0xDD, 0xA0);
        public static readonly Color Violet = Color.FromRgb(0xB7, 0x94, 0xFF);
        public static readonly Brush Text = Solid(Color.FromRgb(0xFF, 0xFF, 0xFF));
        public static readonly Brush Muted = Solid(Color.FromRgb(0xC3, 0xC7, 0xD0));
        public static readonly Color Amber = Color.FromRgb(0xFF, 0xC1, 0x5E);
        public static readonly Color HotColor = Color.FromRgb(0xFF, 0x7B, 0x72);

        public static readonly ResourceDictionary Styles = (ResourceDictionary)XamlReader.Parse(Xaml);

        public static Brush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static Color Alpha(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <Style x:Key='Menu' TargetType='ContextMenu'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='HasDropShadow' Value='False'/>
    <Setter Property='Foreground' Value='#FFFFFF'/>
    <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ContextMenu'>
          <Grid Margin='14'>
            <Border CornerRadius='8' Background='#2B2D33'>
              <Border.Effect><DropShadowEffect BlurRadius='14' ShadowDepth='3' Direction='270' Opacity='0.45'/></Border.Effect>
            </Border>
            <Border CornerRadius='8' Background='#2B2D33' BorderBrush='#454850' BorderThickness='1' Padding='4'>
              <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
            </Border>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='MenuItem' TargetType='MenuItem'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Foreground' Value='#FFFFFF'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='MenuItem'>
          <Border x:Name='Row' CornerRadius='5' Background='Transparent' MinHeight='34' MinWidth='196' Margin='0,1'>
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='38'/><ColumnDefinition Width='*'/><ColumnDefinition Width='36'/>
              </Grid.ColumnDefinitions>
              <TextBlock Text='{TemplateBinding Tag}' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='15'
                         Foreground='#C3C7D0' HorizontalAlignment='Center' VerticalAlignment='Center'/>
              <ContentPresenter Grid.Column='1' ContentSource='Header' VerticalAlignment='Center'/>
              <TextBlock x:Name='Mark' Grid.Column='2' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='12'
                         Foreground='#4CB4FF' HorizontalAlignment='Center' VerticalAlignment='Center'/>
              <Popup x:Name='PART_Popup' AllowsTransparency='True' Focusable='False' Placement='Right' PopupAnimation='Fade'
                     HorizontalOffset='-10' VerticalOffset='-19'
                     IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}'>
                <Grid Margin='14'>
                  <Border CornerRadius='8' Background='#2B2D33'>
                    <Border.Effect><DropShadowEffect BlurRadius='14' ShadowDepth='3' Direction='270' Opacity='0.45'/></Border.Effect>
                  </Border>
                  <Border CornerRadius='8' Background='#2B2D33' BorderBrush='#454850' BorderThickness='1' Padding='4'>
                    <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
                  </Border>
                </Grid>
              </Popup>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='HasItems' Value='True'>
              <Setter TargetName='Mark' Property='Text' Value='&#xE76C;'/>
              <Setter TargetName='Mark' Property='Foreground' Value='#C3C7D0'/>
              <Setter TargetName='Mark' Property='FontSize' Value='10'/>
            </Trigger>
            <Trigger Property='IsChecked' Value='True'><Setter TargetName='Mark' Property='Text' Value='&#xE73E;'/></Trigger>
            <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#3C3F47'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='Row' Property='Background' Value='#34373E'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Line' TargetType='Separator'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Template'>
      <Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Margin='0,4' Background='#454850'/></ControlTemplate></Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Button' TargetType='Button'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Foreground' Value='#FFFFFF'/>
    <Setter Property='Background' Value='#3A3D45'/>
    <Setter Property='Height' Value='36'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='Focus' CornerRadius='7' BorderThickness='2' BorderBrush='Transparent' Margin='-3' Padding='1'>
            <Border x:Name='Face' CornerRadius='5' Background='{TemplateBinding Background}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Opacity' Value='0.88'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='Face' Property='Opacity' Value='0.72'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Focus' Property='BorderBrush' Value='#FFFFFF'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Switch' TargetType='CheckBox'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Foreground' Value='#FFFFFF'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Border x:Name='Card' CornerRadius='6' Background='#2B2D33' BorderBrush='#3A3D45' BorderThickness='1' Padding='14,12'>
            <DockPanel>
              <Border x:Name='Track' DockPanel.Dock='Right' Width='40' Height='20' CornerRadius='10' BorderThickness='1' BorderBrush='#9A9FAA' Background='Transparent'>
                <Ellipse x:Name='Knob' Width='12' Height='12' Fill='#C3C7D0' HorizontalAlignment='Left' Margin='3,0'/>
              </Border>
              <ContentPresenter VerticalAlignment='Center'/>
            </DockPanel>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Track' Property='Background' Value='#4CB4FF'/>
              <Setter TargetName='Track' Property='BorderBrush' Value='#4CB4FF'/>
              <Setter TargetName='Knob' Property='Fill' Value='#0B1A26'/>
              <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Card' Property='BorderBrush' Value='#FFFFFF'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
    }

    // ---------------------------------------------------------------- frosted glass

    static class Glass
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Accent { public int State, Flags; public uint Color; public int Animation; }
        [StructLayout(LayoutKind.Sequential)]
        struct AttributeData { public int Attribute; public IntPtr Data; public IntPtr Size; }
        [StructLayout(LayoutKind.Sequential)]
        struct Margins { public int Left, Right, Top, Bottom; }

        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref AttributeData data);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref Margins m);

        /// Windows 11 rounded corners and a thin border, drawn by the system so they stay crisp at any scaling.
        public static void Round(IntPtr h)
        {
            int round = 2, border = 0x005A524E; // 0x00BBGGRR
            DwmSetWindowAttribute(h, 33, ref round, 4);
            DwmSetWindowAttribute(h, 34, ref border, 4);
        }

        /// Fully see-through with square corners and no border, for sitting in the taskbar.
        public static void Clear(Window w, IntPtr h)
        {
            int square = 1, none = unchecked((int)0xFFFFFFFE);
            DwmSetWindowAttribute(h, 33, ref square, 4);
            DwmSetWindowAttribute(h, 34, ref none, 4);
            SetAccent(w, h, 2, 0, true);
        }

        public static bool TaskbarIsLight()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k != null && (k.GetValue("SystemUsesLightTheme") as int?) == 1;
        }

        /// Blurs what is behind the window. The official backdrop turns solid whenever a window is not
        /// active, and a widget never is, so this uses the call the shell's own always-on surfaces use.
        /// If Windows ever drops it, the window falls back to a solid dark card.
        public static void Blur(Window w, IntPtr h, byte tint)
        {
            SetAccent(w, h, 4, ((uint)tint << 24) | 0x201A17, tint < 255); // 0xAABBGGRR
        }

        static void SetAccent(Window w, IntPtr h, int state, uint color, bool seeThrough)
        {
            HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Colors.Transparent;
            var m = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            DwmExtendFrameIntoClientArea(h, ref m);
            var accent = new Accent { State = state, Flags = 2, Color = color };
            int size = Marshal.SizeOf(accent);
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, p, false);
                var data = new AttributeData { Attribute = 19, Data = p, Size = new IntPtr(size) };
                bool ok = SetWindowCompositionAttribute(h, ref data) != 0;
                w.Background = ok && seeThrough ? Brushes.Transparent : Theme.Solid(Color.FromRgb(0x17, 0x1A, 0x20));
            }
            catch (EntryPointNotFoundException)
            {
                w.Background = Theme.Solid(Color.FromRgb(0x17, 0x1A, 0x20));
            }
            finally { Marshal.FreeHGlobal(p); }
        }
    }

    // ---------------------------------------------------------------- widget

    class Meter
    {
        public const int Points = 60;
        public string Label, Detail = "";
        public double? Value;
        public double From;
        public Color Color;
        public readonly List<double> History = new List<double>();

        public Meter(string label, Color color) { Label = label; Color = color; }

        public void Push(double? v)
        {
            From = Value ?? 0;
            Value = v;
            History.Add(v ?? 0);
            if (History.Count > Points + 1) History.RemoveAt(0); // one extra, sliding out on the left
        }
    }

    class WidgetView : FrameworkElement
    {
        const double NetWidth = 98, DetailWidth = 78, RingWidth = 90;

        public bool ShowNetwork, ShowGpuDetail;
        public double? Temperature;
        public string GpuMemory = "";
        double down, up;
        readonly Meter network = new Meter("Network", Theme.Amber);

        public static double StripWidth(bool net, bool detail)
        {
            return 12 + 3 * RingWidth + (net ? NetWidth : 0) + (detail ? DetailWidth : 0);
        }

        public Size WantedSize()
        {
            return Compact ? new Size(StripWidth(ShowNetwork, ShowGpuDetail), 46) : new Size(ShowNetwork ? 482 : 364, 126);
        }

        public void PushNetwork(double downRate, double upRate)
        {
            down = downRate; up = upRate;
            network.Push(downRate + upRate);
        }

        public static string Rate(double bytes)
        {
            string[] units = { "KB/s", "MB/s", "GB/s" };
            double v = bytes / 1000;
            int u = 0;
            while (v >= 999.5 && u < 2) { v /= 1000; u++; }
            return v.ToString(u > 0 && v < 9.95 ? "0.0" : "0", CultureInfo.InvariantCulture) + " " + units[u];
        }


        // Runs 0 to 1 after each reading, so numbers, rings and graphs glide to the new value.
        static readonly DependencyProperty PhaseProperty = DependencyProperty.Register("Phase", typeof(double), typeof(WidgetView),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        static readonly Typeface Regular = Face(Theme.TextFont, FontWeights.Normal);
        static readonly Typeface Strong = Face(Theme.TextFont, FontWeights.SemiBold);
        static readonly Typeface Display = Face(Theme.DisplayFont, FontWeights.SemiBold);
        static readonly Brush Tile = Theme.Solid(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF));
        static readonly Brush HotText = Theme.Solid(Theme.HotColor);
        static readonly Brush DarkText = Theme.Solid(Color.FromRgb(0x1A, 0x1A, 0x1A));
        static readonly Brush DarkMuted = Theme.Solid(Color.FromRgb(0x50, 0x53, 0x5A));
        static readonly Pen LightRingTrack = MakePen(Color.FromArgb(0x28, 0, 0, 0), 3.5);
        static readonly Pen RingTrack = MakePen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF), 3.5);

        public readonly Meter[] Meters;
        public bool Compact, Light; // Light: the taskbar is light, so draw in dark colours

        public WidgetView(params Meter[] meters) { Meters = meters; }

        static Typeface Face(FontFamily f, FontWeight w) { return new Typeface(f, FontStyles.Normal, w, FontStretches.Normal); }

        static Pen MakePen(Color c, double w)
        {
            var p = new Pen(Theme.Solid(c), w) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            p.Freeze();
            return p;
        }

        public void Advance()
        {
            if (!SystemParameters.ClientAreaAnimation) { InvalidateVisual(); return; }
            var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(400)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Timeline.SetDesiredFrameRate(a, 30);
            BeginAnimation(PhaseProperty, a);
        }

        FormattedText Txt(string s, Typeface face, double size, Brush brush, double maxWidth)
        {
            var t = new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            if (maxWidth > 0) { t.MaxTextWidth = maxWidth; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; }
            return t;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double phase = (double)GetValue(PhaseProperty);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); // the whole card takes clicks
            double x = Compact ? 12 : 8;
            if (Compact && ShowNetwork) { DrawNetwork(dc, x); x += NetWidth; }
            for (int i = 0; i < Meters.Length; i++)
            {
                var m = Meters[i];
                double shown = m.From + ((m.Value ?? 0) - m.From) * phase;
                if (!Compact) { DrawTile(dc, m, shown, phase, new Rect(x, 8, 112, 110)); x += 118; continue; }
                DrawRing(dc, m, shown, x);
                x += RingWidth;
                if (i == 1 && ShowGpuDetail) { DrawGpuDetail(dc, x - 12); x += DetailWidth; }
            }
            if (!Compact && ShowNetwork) DrawNetworkTile(dc, phase, new Rect(x, 8, 112, 110));
        }

        Brush PlainText { get { return Light ? DarkText : Theme.Text; } }
        Brush MutedText { get { return Light ? DarkMuted : Theme.Muted; } }

        /// Two lines, download over upload. The numbers end at a fixed edge so they do not jump about.
        void DrawNetwork(DrawingContext dc, double x)
        {
            double mid = ActualHeight / 2;
            for (int i = 0; i < 2; i++)
            {
                double y = mid + (i == 0 ? -17 : 0), rate = i == 0 ? down : up;
                dc.DrawText(Txt(i == 0 ? "\u2193" : "\u2191", Strong, 12, Accent(i == 0 ? Theme.Amber : Theme.Blue), 0), new Point(x + 2, y));
                var value = Txt(Rate(rate), Strong, 12, PlainText, 0);
                dc.DrawText(value, new Point(x + 80 - value.Width, y));
            }
        }

        void DrawGpuDetail(DrawingContext dc, double x)
        {
            double mid = ActualHeight / 2;
            bool hot = Temperature >= HotDegrees;
            string top = Temperature.HasValue ? Math.Round(Temperature.Value).ToString(CultureInfo.InvariantCulture) + "\u00B0C" : "Memory";
            dc.DrawText(Txt(top, Strong, 12, hot ? Accent(Theme.HotColor) : PlainText, 0), new Point(x, mid - 17));
            dc.DrawText(Txt(GpuMemory, Regular, 11, MutedText, 0), new Point(x, mid));
        }

        const double HotDegrees = 85;

        Brush Accent(Color c)
        {
            return Theme.Solid(Light ? Color.FromRgb((byte)(c.R * 0.62), (byte)(c.G * 0.62), (byte)(c.B * 0.78)) : c);
        }

        void DrawNetworkTile(DrawingContext dc, double phase, Rect r)
        {
            dc.PushClip(new RectangleGeometry(r, 6, 6));
            dc.DrawRectangle(Tile, null, r);
            DrawGraph(dc, network, network.Color, phase, new Rect(r.X, r.Bottom - 34, r.Width, 33));
            dc.DrawText(Txt("NETWORK", Strong, 12, Theme.Solid(network.Color), 0), new Point(r.X + 12, r.Y + 9));
            dc.DrawText(Txt("\u2193 " + Rate(down), Strong, 15, Theme.Text, 0), new Point(r.X + 11, r.Y + 30));
            dc.DrawText(Txt("\u2191 " + Rate(up), Regular, 13, Theme.Muted, 0), new Point(r.X + 12, r.Y + 52));
            dc.Pop();
        }

        static string Number(Meter m, double shown)
        {
            return m.Value.HasValue ? Math.Round(shown).ToString(CultureInfo.InvariantCulture) : "\u2013";
        }

        void DrawTile(DrawingContext dc, Meter m, double shown, double phase, Rect r)
        {
            bool hot = m.Value >= 90;
            var color = hot ? Theme.HotColor : m.Color;
            dc.PushClip(new RectangleGeometry(r, 6, 6));
            dc.DrawRectangle(Tile, null, r);
            DrawGraph(dc, m, color, phase, new Rect(r.X, r.Bottom - 34, r.Width, 33));

            dc.DrawText(Txt(m.Label, Strong, 12, Theme.Solid(color), 0), new Point(r.X + 12, r.Y + 9));
            var value = Txt(Number(m, shown), Display, 28, hot ? HotText : Theme.Text, 0);
            dc.DrawText(value, new Point(r.X + 11, r.Y + 21));
            if (m.Value.HasValue)
            {
                var pct = Txt("%", Regular, 14, Theme.Muted, 0);
                dc.DrawText(pct, new Point(r.X + 13 + value.Width, r.Y + 21 + value.Baseline - pct.Baseline));
            }
            string detail = m.Detail;
            if (m == Meters[1] && ShowGpuDetail && GpuMemory.Length > 0)
                detail = (Temperature.HasValue ? Math.Round(Temperature.Value).ToString(CultureInfo.InvariantCulture) + "\u00B0 \u00B7 " : "") + GpuMemory.Replace(" / ", "/");
            if (detail.Length > 0) dc.DrawText(Txt(detail, Regular, 11, Theme.Muted, r.Width - 20), new Point(r.X + 12, r.Y + 57));
            dc.Pop();
        }

        static void DrawGraph(DrawingContext dc, Meter m, Color color, double phase, Rect r)
        {
            int n = m.History.Count;
            if (n < 2) return;
            double top = 100; // percent; network has no fixed maximum, so its graph scales to the last minute's peak
            if (m.Label == "Network") { top = 100000; foreach (double v in m.History) top = Math.Max(top, v); }
            double step = r.Width / (Meter.Points - 1), x0 = r.Right - (n - 1) * step + (1 - phase) * step;
            var p = new Point[n];
            for (int i = 0; i < n; i++) p[i] = new Point(x0 + i * step, r.Bottom - 2 - m.History[i] / top * (r.Height - 4));

            var line = new StreamGeometry();
            var area = new StreamGeometry();
            using (var lc = line.Open())
            using (var ac = area.Open())
            {
                lc.BeginFigure(p[0], false, false);
                ac.BeginFigure(new Point(p[0].X, r.Bottom + 1), true, true);
                ac.LineTo(p[0], false, false);
                // Curves through the midpoints: smooth, and never higher or lower than the real readings.
                for (int i = 1; i < n; i++)
                {
                    var mid = i == n - 1 ? p[i] : new Point((p[i].X + p[i + 1].X) / 2, (p[i].Y + p[i + 1].Y) / 2);
                    lc.QuadraticBezierTo(p[i], mid, true, true);
                    ac.QuadraticBezierTo(p[i], mid, false, true);
                }
                ac.LineTo(new Point(p[n - 1].X, r.Bottom + 1), false, false);
            }
            var fill = new LinearGradientBrush(Theme.Alpha(color, 0x70), Theme.Alpha(color, 0x08), 90)
            {
                MappingMode = BrushMappingMode.Absolute, StartPoint = r.TopLeft, EndPoint = r.BottomLeft
            };
            dc.DrawGeometry(fill, null, area);
            dc.DrawGeometry(null, MakePen(color, 1.75), line);
        }

        void DrawRing(DrawingContext dc, Meter m, double shown, double x)
        {
            const double radius = 12;
            bool hot = m.Value >= 90;
            var accent = hot ? Theme.HotColor : m.Color;
            if (Light) accent = Color.FromRgb((byte)(accent.R * 0.62), (byte)(accent.G * 0.62), (byte)(accent.B * 0.78));
            Brush text = hot ? Theme.Solid(accent) : Light ? DarkText : Theme.Text;
            double mid = ActualHeight / 2;
            var c = new Point(x + radius + 2, ActualHeight / 2);
            dc.DrawEllipse(null, Light ? LightRingTrack : RingTrack, c, radius, radius);
            if (shown >= 0.5)
            {
                double angle = Math.Min(shown, 99.99) / 100 * 2 * Math.PI;
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    gc.BeginFigure(new Point(c.X, c.Y - radius), false, false);
                    gc.ArcTo(new Point(c.X + radius * Math.Sin(angle), c.Y - radius * Math.Cos(angle)), new Size(radius, radius),
                        0, angle > Math.PI, SweepDirection.Clockwise, true, false);
                }
                dc.DrawGeometry(null, MakePen(accent, 3.5), g);
            }
            double left = x + 36;
            dc.DrawText(Txt(m.Label, Regular, 11, Light ? DarkMuted : Theme.Muted, 0), new Point(left, mid - 17));
            dc.DrawText(Txt(Number(m, shown) + (m.Value.HasValue ? "%" : ""), Strong, 14, text, 0), new Point(left, mid - 4));
        }
    }

    // ---------------------------------------------------------------- setup and message window

    class Logo : FrameworkElement
    {
        public Logo() { Width = Height = 52; HorizontalAlignment = HorizontalAlignment.Left; }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRoundedRectangle(Theme.Solid(Color.FromRgb(0x2B, 0x2D, 0x33)), null, new Rect(0, 0, 52, 52), 13, 13);
            var colors = new[] { Theme.Blue, Theme.Green, Theme.Violet };
            var heights = new[] { 18.0, 28.0, 13.0 };
            for (int i = 0; i < 3; i++)
                dc.DrawRoundedRectangle(Theme.Solid(colors[i]), null, new Rect(11 + i * 11, 40 - heights[i], 8, heights[i]), 3, 3);
        }
    }

    class FluentDialog : Window
    {
        readonly CheckBox toggle;

        FluentDialog(string title, string body, string ok, string cancel, string toggleText, bool toggleOn)
        {
            Title = "SysPulse";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.Solid(Color.FromRgb(0x1D, 0x1F, 0x24));
            FontFamily = Theme.TextFont;
            FontSize = 14;
            UseLayoutRounding = true;
            MouseLeftButtonDown += delegate { DragMove(); };
            SourceInitialized += delegate { Glass.Round(new WindowInteropHelper(this).Handle); };

            var panel = new StackPanel { Margin = new Thickness(28, 28, 28, 24) };
            panel.Children.Add(new Logo());
            panel.Children.Add(new TextBlock
            {
                Text = title, FontFamily = Theme.DisplayFont, FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text,
                Margin = new Thickness(0, 18, 0, 8), TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(new TextBlock { Text = body, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, LineHeight = 21 });
            if (toggleText != null)
            {
                toggle = new CheckBox { Content = toggleText, IsChecked = toggleOn, Style = (Style)Theme.Styles["Switch"], Margin = new Thickness(0, 20, 0, 0) };
                panel.Children.Add(toggle);
            }

            var buttons = new UniformGrid { Rows = 1, Margin = new Thickness(-4, 26, -4, 0) };
            var accept = MakeButton(ok, true);
            accept.Click += delegate { DialogResult = true; };
            buttons.Children.Add(accept);
            if (cancel != null) buttons.Children.Add(MakeButton(cancel, false));
            else accept.IsCancel = true;
            panel.Children.Add(buttons);
            Content = panel;
            Loaded += delegate { Activate(); };
        }

        static Button MakeButton(string text, bool primary)
        {
            var b = new Button { Content = text, Style = (Style)Theme.Styles["Button"], Margin = new Thickness(4, 0, 4, 0), IsDefault = primary, IsCancel = !primary };
            if (primary)
            {
                b.Background = Theme.Solid(Theme.Blue);
                b.Foreground = Theme.Solid(Color.FromRgb(0x0B, 0x1A, 0x26));
                b.FontWeight = FontWeights.SemiBold;
            }
            return b;
        }

        public static bool Ask(string title, string body, string ok, string toggleText, ref bool toggleOn)
        {
            var d = new FluentDialog(title, body, ok, "Cancel", toggleText, toggleOn);
            bool yes = d.ShowDialog() == true;
            if (d.toggle != null) toggleOn = d.toggle.IsChecked == true;
            return yes;
        }

        public static void Tell(string title, string body)
        {
            new FluentDialog(title, body, "Done", null, null, false).ShowDialog();
        }
    }
}
