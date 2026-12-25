using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AppBridgeUsb
{
    internal static class Theme
    {
        internal static readonly Color Yolk = Color.FromArgb(255, 197, 48);
        internal static readonly Color YolkPale = Color.FromArgb(255, 240, 200);
        internal static readonly Color Ink = Color.FromArgb(23, 32, 58);
        internal static readonly Color Screen = Color.FromArgb(45, 91, 255);
        internal static readonly Color ScreenOff = Color.FromArgb(48, 60, 94);
        internal static readonly Color Muted = Color.FromArgb(88, 98, 120);
        internal static readonly Color Attention = Color.FromArgb(190, 64, 12);
        internal static readonly Color Error = Color.FromArgb(180, 35, 24);
        internal static readonly Color Canvas = Color.FromArgb(244, 246, 250);
        internal static readonly Color Border = Color.FromArgb(214, 220, 231);

        internal static readonly float Scale = ReadScale();
        internal static readonly bool Animate = ReadAnimate();
        private static readonly string Family = Installed("Segoe UI Variable Text", "Segoe UI");
        private static readonly string StrongFamily = Installed("Segoe UI Variable Text Semibold", "Segoe UI Semibold");

        internal static Font Text(float size) { return new Font(Family, size); }
        internal static Font Strong(float size) { return new Font(StrongFamily, size); }

        internal static Color Mix(Color from, Color to, float amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb((int)(from.R + (to.R - from.R) * amount), (int)(from.G + (to.G - from.G) * amount), (int)(from.B + (to.B - from.B) * amount));
        }

        internal static GraphicsPath Round(RectangleF box, float radius)
        {
            float size = Math.Max(0.1F, Math.Min(radius * 2, Math.Min(box.Width, box.Height)));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(box.Left, box.Top, size, size, 180, 90);
            path.AddArc(box.Right - size, box.Top, size, size, 270, 90);
            path.AddArc(box.Right - size, box.Bottom - size, size, size, 0, 90);
            path.AddArc(box.Left, box.Bottom - size, size, size, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Fill(Graphics g, Color color, RectangleF box, float radius)
        {
            using (GraphicsPath path = Round(box, radius))
            using (SolidBrush brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        internal static void Outline(Graphics g, Color color, float width, RectangleF box, float radius)
        {
            box.Inflate(-width / 2, -width / 2);
            using (GraphicsPath path = Round(box, radius))
            using (Pen pen = new Pen(color, width)) g.DrawPath(pen, path);
        }

        private static string Installed(string preferred, string fallback)
        {
            try { using (new FontFamily(preferred)) return preferred; }
            catch (ArgumentException) { return fallback; }
        }

        private static float ReadScale()
        {
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) return screen.DpiX / 96F;
        }

        // Follows Windows' "Animation effects" setting, and stays still over Remote Desktop.
        private static bool ReadAnimate()
        {
            const uint ClientAreaAnimation = 0x1042;
            bool enabled = true;
            try { if (!SystemParametersInfo(ClientAreaAnimation, 0, ref enabled, 0)) enabled = true; }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            return enabled && !SystemInformation.TerminalServerSession;
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        private static extern bool SystemParametersInfo(uint action, uint size, ref bool value, uint update);
    }

    // The product's name and drawings. assets/asoma.ico and the SVG files repeat this same geometry.
    internal static class Brand
    {
        internal const string Name = "Asoma", Version = "0.1.0 beta";

        internal static Icon LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("asoma.ico"))
                return stream == null ? null : new Icon(stream);
        }

        // A phone peeking over a window sill, drawn on a 64-unit tile.
        internal static void DrawTile(Graphics g, float size)
        {
            GraphicsState saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(size / 64F, size / 64F);
            bool small = size < 40;
            using (GraphicsPath tile = Theme.Round(new RectangleF(0, 0, 64, 64), 15))
            {
                using (SolidBrush yolk = new SolidBrush(Theme.Yolk)) g.FillPath(yolk, tile);
                float left = small ? 11 : 13, width = 64 - left * 2, top = small ? 9 : 11;
                Theme.Fill(g, Theme.Ink, new RectangleF(left, top, width, 45), 9);
                Theme.Fill(g, Theme.Screen, new RectangleF(left + 3.5F, top + 3.5F, width - 7, 45), 6);
                float eye = small ? 6.8F : 6.4F, gap = small ? 8.6F : 8F, y = small ? 28 : 28.5F;
                foreach (float x in new[] { 32 - gap, 32 + gap })
                {
                    using (SolidBrush white = new SolidBrush(Color.White)) g.FillEllipse(white, x - eye, y - eye, eye * 2, eye * 2);
                    float pupil = eye * 0.52F;
                    using (SolidBrush ink = new SolidBrush(Theme.Ink)) g.FillEllipse(ink, x + 1.2F - pupil, y + 1.2F - pupil, pupil * 2, pupil * 2);
                }
                Region before = g.Clip;
                g.SetClip(tile, CombineMode.Intersect);
                using (SolidBrush sill = new SolidBrush(Color.White)) g.FillRectangle(sill, 0, 46, 64, 18);
                g.Clip = before;
                before.Dispose();
                if (!small)
                    foreach (float x in new[] { 3.5F, 8.2F, 51.8F, 56.5F })
                        Theme.Fill(g, Theme.Ink, new RectangleF(x, 42, 4, 10), 2);
            }
            g.Restore(saved);
        }

        internal const float WordHeight = 40;

        // "asoma" as plain strokes, so it needs no font. The o is an eye.
        internal static void DrawWord(Graphics g, float x, float y, float height, Color color)
        {
            GraphicsState saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(x, y);
            g.ScaleTransform(height / WordHeight, height / WordHeight);
            using (Pen pen = new Pen(color, 11) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (SolidBrush fill = new SolidBrush(color))
            {
                DrawA(g, pen, 0);
                using (GraphicsPath s = new GraphicsPath())
                {
                    s.AddBeziers(new[] {
                        new PointF(70.5F, 9), new PointF(68.5F, 6.5F), new PointF(65, 5.5F), new PointF(61, 5.5F),
                        new PointF(55, 5.5F), new PointF(51.5F, 8), new PointF(51.5F, 12),
                        new PointF(51.5F, 17), new PointF(56, 18.5F), new PointF(61, 19.7F),
                        new PointF(66.5F, 21), new PointF(71.5F, 22.5F), new PointF(71.5F, 27.8F),
                        new PointF(71.5F, 32), new PointF(67.5F, 34.5F), new PointF(61.5F, 34.5F),
                        new PointF(56.5F, 34.5F), new PointF(52.5F, 33), new PointF(50.5F, 30)
                    });
                    g.DrawPath(pen, s);
                }
                g.DrawEllipse(pen, 87.5F, 5.5F, 29, 29);
                g.FillEllipse(fill, 99, 13, 9, 9);
                using (GraphicsPath m = new GraphicsPath())
                {
                    m.AddLine(132.5F, 34.5F, 132.5F, 14.5F);
                    m.AddArc(132.5F, 5.5F, 18, 18, 180, 180);
                    m.AddLine(150.5F, 14.5F, 150.5F, 34.5F);
                    m.StartFigure();
                    m.AddArc(150.5F, 5.5F, 18, 18, 180, 180);
                    m.AddLine(168.5F, 14.5F, 168.5F, 34.5F);
                    g.DrawPath(pen, m);
                }
                DrawA(g, pen, 179);
            }
            g.Restore(saved);
        }

        private static void DrawA(Graphics g, Pen pen, float x)
        {
            g.DrawEllipse(pen, x + 5.5F, 5.5F, 29, 29);
            g.DrawLine(pen, x + 34.5F, 5.5F, x + 34.5F, 34.5F);
        }

        // scrcpy reads its window icons from a folder. Without ours it simply shows its own.
        internal static string PrepareSessionIcons(string toolsDirectory)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppBridgeUSB", "icons");
                Directory.CreateDirectory(folder);
                using (Bitmap image = new Bitmap(256, 256, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(image)) DrawTile(g, 256);
                    image.Save(Path.Combine(folder, "scrcpy.png"), ImageFormat.Png);
                }
                string disconnected = Path.Combine(toolsDirectory, "disconnected.png");
                if (File.Exists(disconnected)) File.Copy(disconnected, Path.Combine(folder, "disconnected.png"), true);
                return folder;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ExternalException) { return null; }
        }
    }

    // One value that glides to its target and repaints its owner. All of them share a timer that stops when idle.
    internal sealed class Motion
    {
        private static readonly System.Collections.Generic.List<Motion> Moving = new System.Collections.Generic.List<Motion>();
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        private static readonly Timer Beat = StartBeat();
        private readonly Control owner;
        private readonly int duration;
        private readonly bool bounce;
        private float from, target;
        private long started;

        internal Motion(Control owner, int duration, bool bounce, float value)
        {
            this.owner = owner;
            this.duration = duration;
            this.bounce = bounce;
            from = target = Value = value;
        }

        internal float Value { get; private set; }
        internal float Target { get { return target; } }

        internal void To(float next)
        {
            if (next == target) return;
            from = Value;
            target = next;
            if (!Theme.Animate || !owner.IsHandleCreated || !owner.Visible)
            {
                Moving.Remove(this);
                Value = target;
                owner.Invalidate(true);
                return;
            }
            started = Clock.ElapsedMilliseconds;
            if (!Moving.Contains(this)) Moving.Add(this);
            Beat.Start();
        }

        private static Timer StartBeat()
        {
            Timer timer = new Timer { Interval = 15 };
            timer.Tick += delegate {
                foreach (Motion motion in Moving.ToArray()) motion.Step();
                if (Moving.Count == 0) timer.Stop();
            };
            return timer;
        }

        private void Step()
        {
            float t = Math.Min(1F, (Clock.ElapsedMilliseconds - started) / (float)duration), left = 1 - t;
            // Both ease out; the bouncing one goes a little past the target and comes back.
            float eased = bounce ? 1 - left * left * (2.7F * left - 1.7F) : 1 - left * left * left;
            Value = t >= 1 ? target : from + (target - from) * eased;
            if (t >= 1 || owner.IsDisposed) Moving.Remove(this);
            if (!owner.IsDisposed) owner.Invalidate(true);
        }
    }
}
