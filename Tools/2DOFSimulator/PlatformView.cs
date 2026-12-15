using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Storm.PlatformSimulator
{
    public sealed class PlatformView : Control
    {
        public double Pitch;
        public double Roll;
        public int View;
        public string Caption;
        private readonly Font heading = new Font("Segoe UI", 11, FontStyle.Bold);
        private readonly Font small = new Font("Segoe UI", 9);
        private struct V
        {
            public double X, Y, Z;
            public V(double x, double y, double z) { X = x; Y = y; Z = z; }
        }
        private sealed class Face
        {
            public V[] Points;
            public Color Color;
            public double Depth;
        }
        private readonly List<Face> faces = new List<Face>();

        public PlatformView(int view, string caption)
        {
            View = view; Caption = caption;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(21, 30, 44);
            Dock = DockStyle.Fill;
            Margin = new Padding(5);
        }

        private V Rotate(V p)
        {
            double r = Roll * Math.PI / 180;
            double a = Pitch * Math.PI / 180;
            double x = Math.Cos(r) * p.X - Math.Sin(r) * p.Y;
            double y = Math.Sin(r) * p.X + Math.Cos(r) * p.Y;
            return new V(x, Math.Cos(a) * y - Math.Sin(a) * p.Z + 0.48,
                Math.Sin(a) * y + Math.Cos(a) * p.Z);
        }

        private V Camera(V p)
        {
            if (View == 0) return new V(-p.X, p.Y, -p.Z);
            if (View == 1) return new V(p.Z, p.Y, -p.X);
            if (View == 2) return new V(p.X, p.Z, p.Y);
            double x = 0.8 * p.X + 0.6 * p.Z;
            double z = -0.6 * p.X + 0.8 * p.Z;
            return new V(x, 0.866 * p.Y - 0.5 * z, 0.5 * p.Y + 0.866 * z);
        }

        private PointF Project(V p)
        {
            V q = Camera(p);
            float scale = Math.Min(Width / 3.6f, Math.Max(1, Height - 95) / 2.8f);
            return new PointF(Width * 0.5f + (float)q.X * scale,
                Height * 0.66f - (float)q.Y * scale);
        }

        private void Box(double x, double y, double z, double w, double h, double d, Color color, bool moving)
        {
            V[] v = new V[8];
            for (int i = 0; i < 8; i++)
            {
                v[i] = new V(x + ((i & 1) == 0 ? -w : w) / 2,
                    y + ((i & 2) == 0 ? -h : h) / 2, z + ((i & 4) == 0 ? -d : d) / 2);
                if (moving) v[i] = Rotate(v[i]);
            }
            int[][] sides = { new[] { 0, 1, 3, 2 }, new[] { 4, 6, 7, 5 }, new[] { 0, 4, 5, 1 },
                new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 5, 7, 3 } };
            for (int s = 0; s < sides.Length; s++)
            {
                var f = new Face { Points = new V[4] };
                for (int i = 0; i < 4; i++) { f.Points[i] = v[sides[s][i]]; f.Depth += Camera(f.Points[i]).Z / 4; }
                double shade = new[] { 0.70, 0.85, 0.60, 1.0, 0.78, 0.90 }[s];
                f.Color = Color.FromArgb((int)(color.R * shade), (int)(color.G * shade), (int)(color.B * shade));
                faces.Add(f);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var grid = new Pen(Color.FromArgb(34, 47, 63)))
            {
                for (int i = -4; i <= 4; i++)
                {
                    double t = i * 0.4;
                    g.DrawLine(grid, Project(new V(t, -0.06, -1.6)), Project(new V(t, -0.06, 1.6)));
                    g.DrawLine(grid, Project(new V(-1.6, -0.06, t)), Project(new V(1.6, -0.06, t)));
                }
            }
            faces.Clear();
            Color steel = Color.FromArgb(87, 107, 129);
            Color frame = Color.FromArgb(57, 190, 209);
            Color seat = Color.FromArgb(69, 99, 152);
            Box(0, 0.025, 0, 1.4, 0.12, 1.8, steel, false);
            Box(0, 0.25, 0, 0.14, 0.4, 0.14, steel, false);
            Box(0, 0, 0, 1.18, 0.10, 1.55, frame, true);
            Box(0, 0.16, -0.24, 0.65, 0.24, 0.65, seat, true);
            Box(0, 0.65, -0.55, 0.65, 0.90, 0.14, seat, true);
            Box(0, 1.12, -0.55, 0.36, 0.22, 0.17, seat, true);
            Box(-0.46, 0.27, -0.2, 0.1, 0.12, 0.65, frame, true);
            Box(0.46, 0.27, -0.2, 0.1, 0.12, 0.65, frame, true);
            Box(-0.42, 0.30, 0.49, 0.055, 0.65, 0.06, steel, true);
            Box(0.42, 0.30, 0.49, 0.055, 0.65, 0.06, steel, true);
            Box(0, 0.63, 0.49, 0.9, 0.06, 0.25, frame, true);
            Box(0, 0.08, 0.63, 0.6, 0.05, 0.23, steel, true);
            faces.Sort(delegate(Face a, Face b) { return a.Depth.CompareTo(b.Depth); });
            using (var edge = new Pen(Color.FromArgb(26, 42, 58), 1))
                foreach (Face face in faces)
                {
                    PointF[] points = Array.ConvertAll(face.Points, Project);
                    using (var fill = new SolidBrush(face.Color)) g.FillPolygon(fill, points);
                    g.DrawPolygon(edge, points);
                }
            using (var leg = new Pen(Color.FromArgb(255, 186, 87), 5))
            {
                g.DrawLine(leg, Project(new V(-0.52, 0.08, -0.54)), Project(Rotate(new V(-0.52, -0.05, -0.54))));
                g.DrawLine(leg, Project(new V(0.52, 0.08, -0.54)), Project(Rotate(new V(0.52, -0.05, -0.54))));
            }
            using (var ink = new SolidBrush(Color.FromArgb(225, 237, 248)))
                g.DrawString(Caption, heading, ink, 15, 13);
            using (var dim = new SolidBrush(Color.FromArgb(146, 168, 191)))
            {
                string direction = View == 0 ? "Looking toward the seat | roll" : View == 1 ? "Front of platform -> | pitch" :
                    View == 2 ? "Front of platform ^ | pitch + roll" : "Fixed camera | pitch + roll";
                g.DrawString(direction, small, dim, 15, 38);
                g.DrawString("Schematic geometry / virtual actuators", small, dim, 15, Height - 28);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { heading.Dispose(); small.Dispose(); }
            base.Dispose(disposing);
        }
    }

    public sealed class MotionGraph : Control
    {
        private readonly Queue<PointF> history = new Queue<PointF>();
        public double Limit = 15;
        public MotionGraph() { DoubleBuffered = true; Dock = DockStyle.Fill; BackColor = Color.FromArgb(21, 30, 44); }
        public void Add(double pitch, double roll)
        {
            history.Enqueue(new PointF((float)pitch, (float)roll));
            while (history.Count > 500) history.Dequeue();
            Invalidate();
        }
        public void Reset() { history.Clear(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var grid = new Pen(Color.FromArgb(45, 62, 82)))
                for (int i = 1; i <= 3; i++) g.DrawLine(grid, 8, Height * i / 4, Width - 8, Height * i / 4);
            PointF[] samples = history.ToArray();
            if (samples.Length < 2) return;
            PointF[] p = new PointF[samples.Length], r = new PointF[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                float x = Width - 8 - (samples.Length - 1 - i) * (Width - 16) / 499f;
                p[i] = new PointF(x, Height / 2f - samples[i].X / (float)Math.Max(1, Limit) * (Height / 2f - 10));
                r[i] = new PointF(x, Height / 2f - samples[i].Y / (float)Math.Max(1, Limit) * (Height / 2f - 10));
            }
            using (var pen = new Pen(Color.FromArgb(71, 218, 221), 2)) g.DrawLines(pen, p);
            using (var pen = new Pen(Color.FromArgb(255, 186, 87), 2)) g.DrawLines(pen, r);
        }
    }
}
