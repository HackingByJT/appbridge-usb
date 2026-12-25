using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppBridgeUsb
{
    internal enum LinkState { Waiting, Next, Blocked, Done }
    internal enum Mood { Searching, Worried, Awake, Eager, Working, Happy }

    // The left side: a phone that rises over the sill as the connection advances, and the steps below it.
    internal sealed class Stage : Control
    {
        private const float StepHeight = 44, StepsTop = 20, StepsBottom = 14;
        private static readonly string[] Names = { "Components", "USB cable", "USB debugging", "What to show" };
        private readonly LinkState[] states = new LinkState[4];
        private readonly string[] details = { "", "", "", "" };
        private readonly Motion[] marks = new Motion[4];
        private readonly Motion rise, light, smile, alarm;
        private readonly Font nameFont = Theme.Strong(10F), detailFont = Theme.Text(9F), lineFont = Theme.Text(10.5F);
        private readonly Timer life = new Timer { Interval = 50 };
        private Mood mood = Mood.Searching;
        private PointF gaze;
        private float lid;
        private int beats, nextBlink = 60;

        internal Stage()
        {
            BackColor = Theme.Yolk;
            AccessibleRole = AccessibleRole.StatusBar;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            for (int i = 0; i < marks.Length; i++) marks[i] = new Motion(this, 320, true, 0);
            rise = new Motion(this, 620, true, 0);
            light = new Motion(this, 450, false, 0);
            smile = new Motion(this, 300, false, 0);
            alarm = new Motion(this, 380, true, 0);
            life.Tick += delegate { Live(); };
            if (Theme.Animate) life.Start();
        }

        internal Mood Mood
        {
            get { return mood; }
            set
            {
                mood = value;
                rise.To(mood == Mood.Searching ? 0.42F : mood == Mood.Worried ? 0.66F : mood == Mood.Awake ? 0.84F : 1F);
                light.To(mood == Mood.Searching || mood == Mood.Worried ? 0 : 1);
                smile.To(mood == Mood.Eager || mood == Mood.Happy ? 1 : 0);
                alarm.To(mood == Mood.Worried ? 1 : 0);
            }
        }

        internal void SetLink(int link, LinkState state, string detail)
        {
            if (states[link] == state && details[link] == detail) return;
            states[link] = state;
            details[link] = detail;
            marks[link].To(state == LinkState.Done || state == LinkState.Blocked ? 1 : 0);
            string[] spoken = new string[Names.Length];
            for (int i = 0; i < Names.Length; i++) spoken[i] = Names[i] + ": " + details[i];
            AccessibleName = String.Join(". ", spoken);
            Invalidate();
        }

        private float Sill { get { return Height - (StepsTop + StepHeight * Names.Length + StepsBottom) * Theme.Scale; } }

        // Blinks and looks around. Only the face is repainted, and nothing runs while the window is in the background.
        private void Live()
        {
            Form form = FindForm();
            if (form == null || Form.ActiveForm != form || form.WindowState == FormWindowState.Minimized) return;
            beats++;
            PointF wanted;
            if (mood == Mood.Working) wanted = new PointF((float)Math.Cos(beats * 0.32), (float)Math.Sin(beats * 0.32));
            else if (mood == Mood.Searching) wanted = new PointF((float)Math.Sin(beats * 0.06), -0.15F);
            else
            {
                Point cursor = PointToClient(Cursor.Position);
                float dx = cursor.X - Width / 2F, dy = cursor.Y - Sill * 0.6F;
                float distance = (float)Math.Sqrt(dx * dx + dy * dy) + 90 * Theme.Scale;
                wanted = new PointF(dx / distance, dy / distance);
            }
            PointF next = new PointF(gaze.X + (wanted.X - gaze.X) * 0.35F, gaze.Y + (wanted.Y - gaze.Y) * 0.35F);
            int blink = beats - nextBlink;
            float closed = blink < 0 ? 0 : blink < 2 ? 0.6F : blink < 4 ? 1 : blink < 5 ? 0.5F : 0;
            if (blink >= 5) nextBlink = beats + 50 + (beats * 37) % 60;
            if (closed == lid && Math.Abs(next.X - gaze.X) + Math.Abs(next.Y - gaze.Y) < 0.01F) return;
            gaze = next;
            lid = closed;
            Invalidate(Rectangle.Round(new RectangleF(Width / 2F - 80 * Theme.Scale, 90 * Theme.Scale, 160 * Theme.Scale, Sill - 90 * Theme.Scale)));
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            base.OnPaint(args);
            Graphics g = args.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Theme.Scale, sill = Sill;
            Brand.DrawWord(g, 26 * s, 26 * s, 34 * s, Theme.Ink);
            TextRenderer.DrawText(g, "Your phone, peeking into Windows", lineFont, new Point((int)(23 * s), (int)(70 * s)), Theme.Ink, TextFormatFlags.NoPrefix);
            GraphicsState saved = g.Save();
            g.SetClip(new RectangleF(0, 0, Width, sill));
            DrawPhone(g, sill, s);
            g.Restore(saved);
            using (SolidBrush paper = new SolidBrush(Color.White)) g.FillRectangle(paper, 0, sill, Width, Height - sill);
            DrawHands(g, sill, s);
            for (int i = 0; i < Names.Length; i++) DrawStep(g, i, sill + (StepsTop + StepHeight * i) * s, s);
        }

        private void DrawPhone(Graphics g, float sill, float s)
        {
            // Short windows get a smaller phone rather than one that covers the name.
            float full = Math.Min(218 * s, Math.Max(90 * s, sill - 112 * s)), k = full / 218F, middle = Width / 2F;
            float width = 134 * k, top = sill - full * rise.Value;
            Theme.Fill(g, Theme.Ink, new RectangleF(middle - width / 2, top, width, full * 1.4F), 25 * k);
            Theme.Fill(g, Theme.Mix(Theme.ScreenOff, Theme.Screen, light.Value), new RectangleF(middle - width / 2 + 8 * k, top + 8 * k, width - 16 * k, full * 1.4F), 18 * k);
            using (SolidBrush ink = new SolidBrush(Theme.Ink)) g.FillEllipse(ink, middle - 4 * k, top + 16 * k, 8 * k, 8 * k);

            float eye = 18 * k, y = top + 58 * k;
            foreach (int side in new[] { -1, 1 })
            {
                float x = middle + side * 25 * k;
                if (mood == Mood.Happy)
                {
                    using (Pen arc = RoundPen(Color.White, 6 * k)) g.DrawArc(arc, x - 13 * k, y - 7 * k, 26 * k, 24 * k, 200, 140);
                    continue;
                }
                float open = Math.Max(0.08F, 1 - lid), tall = eye * open;
                using (SolidBrush white = new SolidBrush(Color.White)) g.FillEllipse(white, x - eye, y - tall, eye * 2, tall * 2);
                if (open < 0.3F) continue;
                float pupil = 9 * k, px = x + gaze.X * 8 * k, py = y + gaze.Y * 8 * k * open;
                using (SolidBrush ink = new SolidBrush(Theme.Ink)) g.FillEllipse(ink, px - pupil, py - pupil * open, pupil * 2, pupil * 2 * open);
                using (SolidBrush glint = new SolidBrush(Color.White)) g.FillEllipse(glint, px - 5 * k, py - 5.5F * k * open, 5 * k, 5 * k * open);
            }
            if (smile.Value > 0.05F)
                using (Pen mouth = RoundPen(Color.White, 5 * k))
                {
                    float half = 15 * k * smile.Value;
                    g.DrawArc(mouth, middle - half, top + 86 * k, half * 2, 20 * k * smile.Value, 20, 140);
                }
            if (alarm.Value > 0.05F)
            {
                float radius = 17 * k * alarm.Value, x = middle + width / 2 - 4 * k, by = top + 6 * k;
                using (SolidBrush edge = new SolidBrush(Theme.Yolk)) g.FillEllipse(edge, x - radius - 4 * k, by - radius - 4 * k, (radius + 4 * k) * 2, (radius + 4 * k) * 2);
                using (SolidBrush fill = new SolidBrush(Theme.Attention)) g.FillEllipse(fill, x - radius, by - radius, radius * 2, radius * 2);
                using (Pen mark = RoundPen(Color.White, 4 * k))
                {
                    g.DrawLine(mark, x, by - 8 * k, x, by + 1 * k);
                    g.DrawLine(mark, x, by + 8 * k, x, by + 8.1F * k);
                }
            }
        }

        private void DrawHands(Graphics g, float sill, float s)
        {
            foreach (int side in new[] { -1, 1 })
                for (int finger = 0; finger < 3; finger++)
                    Theme.Fill(g, Theme.Ink, new RectangleF(Width / 2F + side * (90 + finger * 11) * s - 4.5F * s, sill - 9 * s, 9 * s, 20 * s), 4.5F * s);
        }

        private void DrawStep(Graphics g, int index, float top, float s)
        {
            LinkState state = states[index];
            float x = 38 * s, y = top + StepHeight * s / 2, radius = 11 * s, filled = marks[index].Value;
            bool blocked = state == LinkState.Blocked;
            Color color = blocked ? Theme.Attention : state == LinkState.Waiting ? Theme.Border : Theme.Ink;
            if (index < Names.Length - 1)
                using (Pen line = new Pen(state == LinkState.Done && states[index + 1] == LinkState.Done ? Theme.Ink : Theme.Border, 2 * s))
                    g.DrawLine(line, x, y + radius + 4 * s, x, y + StepHeight * s - radius - 4 * s);
            using (Pen ring = new Pen(color, 2 * s)) g.DrawEllipse(ring, x - radius, y - radius, radius * 2, radius * 2);
            if (filled > 0.02F)
            {
                float size = radius * filled;
                using (SolidBrush fill = new SolidBrush(color)) g.FillEllipse(fill, x - size, y - size, size * 2, size * 2);
                float m = s * Math.Min(1.15F, filled);
                using (Pen mark = RoundPen(blocked ? Color.White : Theme.Yolk, 2.4F * m))
                    if (blocked)
                    {
                        g.DrawLine(mark, x, y - 5 * m, x, y + 1 * m);
                        g.DrawLine(mark, x, y + 5 * m, x, y + 5.1F * m);
                    }
                    else g.DrawLines(mark, new[] { new PointF(x - 4.5F * m, y + 0.3F * m), new PointF(x - 1.2F * m, y + 3.8F * m), new PointF(x + 5 * m, y - 3.6F * m) });
            }
            bool alone = String.IsNullOrEmpty(details[index]);
            int left = (int)(60 * s), width = Width - left - (int)(12 * s);
            int text = alone ? (int)(y - nameFont.Height / 2F) : (int)(y - (nameFont.Height + detailFont.Height) / 2F);
            const TextFormatFlags Flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, Names[index], nameFont, new Rectangle(left, text, width, nameFont.Height), state == LinkState.Waiting ? Theme.Muted : Theme.Ink, Flags);
            if (!alone)
                TextRenderer.DrawText(g, details[index], detailFont, new Rectangle(left, text + nameFont.Height, width, detailFont.Height + 1), blocked ? Theme.Attention : Theme.Muted, Flags);
        }

        internal static Pen RoundPen(Color color, float width)
        {
            return new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { life.Dispose(); nameFont.Dispose(); detailFont.Dispose(); lineFont.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
