using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppBridgeUsb
{
    // Standard buttons, check boxes and radio buttons with their own drawing, so the
    // keyboard and screen readers keep working as in any Windows program.
    internal sealed class PillButton : Button
    {
        private readonly bool primary;
        private readonly Motion hover;

        internal PillButton(bool primary)
        {
            this.primary = primary;
            hover = new Motion(this, 160, false, 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Font = primary ? Theme.Strong(10.5F) : Theme.Text(9.5F);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs args) { base.OnMouseEnter(args); hover.To(1); }
        protected override void OnMouseLeave(EventArgs args) { base.OnMouseLeave(args); hover.To(0); }

        protected override void OnPaint(PaintEventArgs args)
        {
            Graphics g = args.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF box = new RectangleF(0.5F, 0.5F, Width - 1, Height - 1);
            float radius = 10 * Theme.Scale;
            Color back = !Enabled ? Theme.Canvas : primary ? Theme.Mix(Theme.Ink, Theme.Yolk, hover.Value) : Theme.Mix(Color.White, Theme.YolkPale, hover.Value);
            Color ink = !Enabled ? Theme.Muted : primary && hover.Value < 0.5F ? Color.White : Theme.Ink;
            Theme.Fill(g, back, box, radius);
            if (!primary || !Enabled) Theme.Outline(g, Theme.Border, Theme.Scale, box, radius);
            if (Focused && ShowFocusCues)
            {
                box.Inflate(-3 * Theme.Scale, -3 * Theme.Scale);
                Theme.Outline(g, ink, 1.5F * Theme.Scale, box, radius - 3 * Theme.Scale);
            }
            Widget.Label(g, this, ClientRectangle, ink, TextFormatFlags.HorizontalCenter, ShowKeyboardCues);
        }
    }

    internal sealed class Toggle : CheckBox
    {
        private readonly Motion slide;

        internal Toggle(string text, bool on)
        {
            slide = new Motion(this, 180, false, on ? 1 : 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Text = text;
            Checked = on;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            Cursor = Cursors.Hand;
        }

        protected override void OnCheckedChanged(EventArgs args)
        {
            base.OnCheckedChanged(args);
            if (slide != null) slide.To(Checked ? 1 : 0);
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            Graphics g = args.Graphics;
            float s = Theme.Scale, on = slide.Value;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF track = new RectangleF(2 * s, (Height - 20 * s) / 2, 36 * s, 20 * s);
            Color off = Color.FromArgb(150, 159, 178);
            Theme.Fill(g, Enabled ? Theme.Mix(off, Theme.Ink, on) : Theme.Border, track, 10 * s);
            using (SolidBrush knob = new SolidBrush(Enabled ? Theme.Mix(Color.White, Theme.Yolk, on) : Color.White))
                g.FillEllipse(knob, track.Left + (3 + 16 * on) * s, track.Top + 3 * s, 14 * s, 14 * s);
            if (Focused && ShowFocusCues)
                Theme.Outline(g, Theme.Screen, 1.5F * s, new RectangleF(track.X - 2 * s, track.Y - 2 * s, track.Width + 4 * s, track.Height + 4 * s), 12 * s);
            int left = (int)(47 * s);
            Widget.Label(g, this, new Rectangle(left, 0, Width - left, Height), Enabled ? Theme.Ink : Theme.Muted, TextFormatFlags.Left, ShowKeyboardCues);
        }
    }

    // Two choices with a marker that slides between them.
    internal sealed class ModeSwitch : Control
    {
        private readonly Motion slide;
        private readonly Segment first, second;

        internal ModeSwitch(string left, string right)
        {
            slide = new Motion(this, 240, false, 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.Grouping;
            first = new Segment(this, left) { Checked = true };
            second = new Segment(this, right);
            Controls.Add(first);
            Controls.Add(second);
            second.CheckedChanged += delegate {
                slide.To(second.Checked ? 1 : 0);
                if (Changed != null) Changed(this, EventArgs.Empty);
            };
        }

        internal event EventHandler Changed;
        internal bool SecondPicked { get { return second.Checked; } }

        protected override void OnLayout(LayoutEventArgs args)
        {
            base.OnLayout(args);
            if (second == null) return;
            first.Bounds = new Rectangle(0, 0, Width / 2, Height);
            second.Bounds = new Rectangle(Width / 2, 0, Width - Width / 2, Height);
        }

        private void DrawTrack(Graphics g, Control part)
        {
            float s = Theme.Scale, inset = 4 * s, half = Width / 2F;
            g.Clear(Parent.BackColor);
            g.TranslateTransform(-part.Left, -part.Top);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF track = new RectangleF(0, 0, Width, Height);
            Theme.Fill(g, Color.White, track, 12 * s);
            Theme.Outline(g, Theme.Border, s, track, 12 * s);
            Theme.Fill(g, Enabled ? Theme.Yolk : Theme.Border, new RectangleF(inset + slide.Value * (half - inset / 2), inset, half - inset * 1.5F, Height - inset * 2), 9 * s);
            g.ResetTransform();
        }

        private sealed class Segment : RadioButton
        {
            private readonly ModeSwitch owner;

            internal Segment(ModeSwitch owner, string text)
            {
                this.owner = owner;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                Text = text;
                Font = Theme.Strong(10F);
                Cursor = Cursors.Hand;
            }

            protected override void OnPaint(PaintEventArgs args)
            {
                owner.DrawTrack(args.Graphics, this);
                args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float s = Theme.Scale;
                if (Focused && ShowFocusCues)
                    Theme.Outline(args.Graphics, Theme.Ink, 1.5F * s, new RectangleF(7 * s, 7 * s, Width - 14 * s, Height - 14 * s), 6 * s);
                Widget.Label(args.Graphics, this, ClientRectangle, Checked && Enabled ? Theme.Ink : Theme.Muted, TextFormatFlags.HorizontalCenter, ShowKeyboardCues);
            }
        }
    }

    // A rounded white frame around a borderless control. The search one shows a magnifier.
    internal sealed class Frame : Panel
    {
        private readonly bool search;
        private readonly Control inner;
        private readonly Motion focus;

        internal Frame(Control inner, bool search)
        {
            this.search = search;
            this.inner = inner;
            focus = new Motion(this, 160, false, 0);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            inner.GotFocus += delegate { focus.To(1); };
            inner.LostFocus += delegate { focus.To(0); };
            Controls.Add(inner);
            if (search) { Cursor = Cursors.IBeam; Click += delegate { inner.Focus(); }; }
        }

        protected override void OnLayout(LayoutEventArgs args)
        {
            base.OnLayout(args);
            if (inner == null) return;
            int edge = (int)(5 * Theme.Scale), left = (int)(36 * Theme.Scale);
            if (search) inner.SetBounds(left, (Height - inner.Height) / 2, Math.Max(0, Width - left - edge * 2), inner.Height);
            else inner.SetBounds(edge, edge, Math.Max(0, Width - edge * 2), Math.Max(0, Height - edge * 2));
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            Graphics g = args.Graphics;
            float s = Theme.Scale;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF box = new RectangleF(0, 0, Width, Height);
            Theme.Fill(g, Color.White, box, 10 * s);
            Theme.Outline(g, Theme.Mix(Theme.Border, Theme.Ink, focus.Value), (1 + focus.Value * 0.6F) * s, box, 10 * s);
            if (!search) return;
            float middle = Height / 2F;
            using (Pen pen = Stage.RoundPen(Theme.Mix(Theme.Muted, Theme.Ink, focus.Value), 1.8F * s))
            {
                g.DrawEllipse(pen, 13 * s, middle - 7 * s, 11 * s, 11 * s);
                g.DrawLine(pen, 22.6F * s, middle + 2.6F * s, 26.5F * s, middle + 6.5F * s);
            }
        }
    }

    internal static class Widget
    {
        internal static void Label(Graphics g, Control control, Rectangle area, Color color, TextFormatFlags align, bool cues)
        {
            TextRenderer.DrawText(g, control.Text, control.Font, area, color,
                align | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | (cues ? 0 : TextFormatFlags.HidePrefix));
        }
    }
}
