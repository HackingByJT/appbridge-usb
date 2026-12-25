using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppBridgeUsb
{
    internal enum LinkState { Waiting, Next, Blocked, Done }

    // Draws the route from this PC to the app, so a broken link shows exactly where it breaks.
    internal sealed class BridgeStrip : Control
    {
        private static readonly Color Idle = Color.FromArgb(176, 189, 197);
        private static readonly string[] Names = { "Components", "USB cable", "USB debugging", "App" };
        private readonly LinkState[] states = new LinkState[4];
        private readonly string[] details = { "", "", "", "" };
        private readonly Font nameFont, detailFont;

        internal BridgeStrip(string family)
        {
            nameFont = new Font("Segoe UI Semibold", 10F);
            detailFont = new Font(family, 8.75F);
            BackColor = Color.White;
            AccessibleRole = AccessibleRole.StatusBar;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal void SetLink(int link, LinkState state, string detail)
        {
            if (states[link] == state && details[link] == detail) return;
            states[link] = state;
            details[link] = detail;
            string[] spoken = new string[Names.Length];
            for (int i = 0; i < Names.Length; i++) spoken[i] = Names[i] + ": " + details[i];
            AccessibleName = String.Join(". ", spoken);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            base.OnPaint(args);
            Graphics g = args.Graphics;
            using (Pen edge = new Pen(Theme.Border)) g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = Font.Height / 17F; // 17 px is the 9.5 pt line height at 96 DPI.
            float slot = Width / (float)Names.Length, y = 32 * scale, radius = 13 * scale;
            for (int i = 1; i < Names.Length; i++)
            {
                float from = slot * (i - 0.5F) + radius + 5 * scale, to = slot * (i + 0.5F) - radius - 5 * scale;
                bool joined = states[i - 1] == LinkState.Done && states[i] == LinkState.Done;
                using (Pen line = new Pen(joined ? Theme.Accent : Idle, (joined ? 4 : 2) * scale))
                {
                    if (states[i] != LinkState.Blocked || states[i - 1] != LinkState.Done) { g.DrawLine(line, from, y, to, y); continue; }
                    // The bridge stops halfway at the link that needs attention.
                    line.Color = Theme.Attention;
                    float middle = (from + to) / 2, gap = 10 * scale;
                    g.DrawLine(line, from, y, middle - gap, y);
                    g.DrawLine(line, middle + gap, y, to, y);
                }
            }
            for (int i = 0; i < Names.Length; i++) DrawNode(g, i, slot * (i + 0.5F), y, radius, slot, scale);
        }

        private void DrawNode(Graphics g, int index, float x, float y, float radius, float slot, float scale)
        {
            LinkState state = states[index];
            Color color = state == LinkState.Blocked ? Theme.Attention : state == LinkState.Waiting ? Idle : Theme.Accent;
            RectangleF circle = new RectangleF(x - radius, y - radius, radius * 2, radius * 2);
            if (state == LinkState.Done || state == LinkState.Blocked)
                using (SolidBrush fill = new SolidBrush(color)) g.FillEllipse(fill, circle);
            else
                using (Pen ring = new Pen(color, 2.5F * scale)) g.DrawEllipse(ring, circle);
            using (Pen mark = new Pen(Color.White, 2.5F * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (state == LinkState.Done)
                    g.DrawLines(mark, new[] { new PointF(x - 5 * scale, y), new PointF(x - 1.5F * scale, y + 4 * scale), new PointF(x + 5.5F * scale, y - 4 * scale) });
                else if (state == LinkState.Blocked)
                {
                    g.DrawLine(mark, x, y - 6 * scale, x, y + 1 * scale);
                    g.DrawLine(mark, x, y + 6 * scale, x, y + 6.1F * scale);
                }
            }
            int left = (int)(x - slot / 2) + 4, width = (int)slot - 8, top = (int)(y + radius + 7 * scale);
            const TextFormatFlags Flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, Names[index], nameFont, new Rectangle(left, top, width, nameFont.Height), state == LinkState.Waiting ? Theme.Muted : Theme.Ink, Flags);
            TextRenderer.DrawText(g, details[index], detailFont, new Rectangle(left, top + nameFont.Height + 1, width, detailFont.Height + 2),
                state == LinkState.Blocked ? Theme.Attention : Theme.Muted, Flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { nameFont.Dispose(); detailFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    internal static class Theme
    {
        internal static readonly Color Ink = Color.FromArgb(24, 42, 56);
        internal static readonly Color Muted = Color.FromArgb(78, 96, 108);
        internal static readonly Color Accent = Color.FromArgb(0, 102, 104);
        internal static readonly Color Attention = Color.FromArgb(173, 84, 0);
        internal static readonly Color Error = Color.FromArgb(164, 39, 40);
        internal static readonly Color Canvas = Color.FromArgb(242, 245, 247);
        internal static readonly Color Border = Color.FromArgb(216, 224, 229);
    }
}
