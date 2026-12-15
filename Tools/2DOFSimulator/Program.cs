using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace Storm.PlatformSimulator
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string mapName = TelemetryReader.DefaultMap;
            string snapshot = null;
            bool demo = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--map" && i + 1 < args.Length) mapName = args[++i];
                else if (args[i] == "--demo") demo = true;
                else if (args[i] == "--snapshot" && i + 1 < args.Length) snapshot = args[++i];
            }
            using (var window = new SimulatorForm(mapName, demo, snapshot)) Application.Run(window);
        }
    }

    public sealed class SimulatorForm : Form
    {
        private readonly TelemetryReader reader;
        private readonly Timer timer = new Timer { Interval = 20 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly ComboBox mode = new ComboBox();
        private readonly ComboBox thirdView = new ComboBox();
        private readonly NumericUpDown limit = Number(15, 1, 45, 1);
        private readonly NumericUpDown gain = Number(1, 0, 5, 0.1m);
        private readonly NumericUpDown smoothing = Number(0.12m, 0, 2, 0.02m);
        private readonly CheckBox invertPitch = new CheckBox { Text = "Invert pitch", AutoSize = true };
        private readonly CheckBox invertRoll = new CheckBox { Text = "Invert roll", AutoSize = true };
        private readonly TrackBar manualPitch = new TrackBar { Minimum = -450, Maximum = 450, TickFrequency = 150, Width = 180 };
        private readonly TrackBar manualRoll = new TrackBar { Minimum = -450, Maximum = 450, TickFrequency = 150, Width = 180 };
        private readonly Label status = new Label();
        private readonly Label values = new Label();
        private readonly Label manualValues = new Label();
        private readonly Label changed = new Label();
        private readonly Label warning = new Label();
        private readonly PlatformView[] views;
        private readonly MotionGraph graph = new MotionGraph();
        private double pitch, roll, lastTime, lastChange;
        private double[] previous;
        private readonly string snapshot;
        private bool snapshotSaved;
        private readonly Font uiFont = new Font("Segoe UI", 10);
        private readonly Font titleFont = new Font("Segoe UI", 20, FontStyle.Bold);
        private readonly Font dataFont = new Font("Consolas", 11);

        private static NumericUpDown Number(decimal value, decimal min, decimal max, decimal increment)
        {
            return new NumericUpDown { Value = value, Minimum = min, Maximum = max, Increment = increment,
                DecimalPlaces = increment < 1 ? 2 : 0, Width = 70 };
        }

        private static void AddSetting(FlowLayoutPanel panel, string title, Control input)
        {
            var group = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(5, 0, 5, 0) };
            group.Controls.Add(new Label { Text = title, AutoSize = true, Margin = new Padding(0, 5, 5, 0) });
            group.Controls.Add(input);
            panel.Controls.Add(group);
        }

        private static void StyleCombo(ComboBox combo)
        {
            combo.ForeColor = Color.FromArgb(20, 30, 44);
            combo.BackColor = Color.FromArgb(231, 239, 246);
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                e.DrawBackground();
                Color ink = (e.State & DrawItemState.Selected) != 0 ? SystemColors.HighlightText : combo.ForeColor;
                using (var brush = new SolidBrush(ink))
                    e.Graphics.DrawString(combo.Items[e.Index].ToString(), e.Font, brush, e.Bounds.X + 2, e.Bounds.Y + 1);
                e.DrawFocusRectangle();
            };
        }

        public SimulatorForm(string mapName, bool demo, string snapshotPath)
        {
            reader = new TelemetryReader(mapName);
            snapshot = snapshotPath;
            Text = "2DOF Platform Simulator | Into the Storm";
            ClientSize = new Size(1320, 850);
            MinimumSize = new Size(1120, 780);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(12, 19, 31);
            ForeColor = Color.FromArgb(225, 237, 248);
            Font = uiFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 7 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 61));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Controls.Add(root);
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            header.Controls.Add(new Label { Text = "2DOF  /  PLATFORM MONITOR", AutoSize = true,
                Font = titleFont, Dock = DockStyle.Fill }, 0, 0);
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleRight;
            header.Controls.Add(status, 1, 0);
            root.Controls.Add(header, 0, 0);
            var settings = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(4, 4, 0, 0) };
            mode.DropDownStyle = ComboBoxStyle.DropDownList;
            StyleCombo(mode);
            mode.Items.AddRange(new object[] { "Unity telemetry", "Demo / ocean", "Manual angles" });
            mode.Width = 165;
            settings.Controls.Add(mode);
            AddSetting(settings, "Limit +/- deg", limit);
            AddSetting(settings, "Gain", gain);
            AddSetting(settings, "Smooth (s)", smoothing);
            settings.Controls.Add(invertPitch); settings.Controls.Add(invertRoll);
            thirdView.DropDownStyle = ComboBoxStyle.DropDownList;
            StyleCombo(thirdView);
            thirdView.Items.AddRange(new object[] { "View 3: perspective", "View 3: top" });
            thirdView.Width = 175; thirdView.SelectedIndex = 0;
            settings.Controls.Add(thirdView);
            var help = new Button { Text = "Help", AutoSize = true, ForeColor = Color.Black, BackColor = Color.FromArgb(220, 230, 240) };
            help.Click += delegate { MessageBox.Show(this,
                "UNITY: start Play and load the ship. The existing CarTelemetryHandler publishes the channel.\n\n" +
                "DEMO: independent ocean motion. MANUAL: set pitch and roll with the sliders.\n\n" +
                "Pitch = Unity X (positive: nose down). Roll = Unity Z (positive: left side down). " +
                "Yaw and velocity are displayed only; a 2DOF platform has no yaw or translation.\n\n" +
                "This app only reads telemetry. It does not connect to motors or 2DOF Center. " +
                "The mechanical drawing and actuator travel are illustrative, not calibrated to a physical unit.\n\n" +
                "The protocol has no heartbeat: unchanged data may mean pause, a steady pose, or an inactive writer.\n\n" +
                "If STORM_DISABLE_HARDWARE=1 in Unity, the existing sender is disabled too. " +
                "For software-only observation, keep the physical platform disconnected and 2DOF Center closed.\n\n" +
                "Channel: " + reader.MapName, "2DOF Simulator", MessageBoxButtons.OK, MessageBoxIcon.Information); };
            settings.Controls.Add(help);
            root.Controls.Add(settings, 0, 1);
            var manual = new FlowLayoutPanel { Dock = DockStyle.Fill };
            manual.Controls.Add(new Label { Text = "Manual pitch", AutoSize = true, Margin = new Padding(5, 9, 0, 0) });
            manual.Controls.Add(manualPitch);
            manual.Controls.Add(new Label { Text = "Manual roll", AutoSize = true, Margin = new Padding(5, 9, 0, 0) });
            manual.Controls.Add(manualRoll);
            manualValues.AutoSize = true; manualValues.Margin = new Padding(5, 9, 0, 0); manual.Controls.Add(manualValues);
            var center = new Button { Text = "Center", AutoSize = true, ForeColor = Color.Black, BackColor = Color.FromArgb(220, 230, 240) };
            center.Click += delegate { manualPitch.Value = 0; manualRoll.Value = 0; };
            manual.Controls.Add(center);
            root.Controls.Add(manual, 0, 2);
            var panels = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            for (int i = 0; i < 3; i++) panels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            views = new[] { new PlatformView(0, "01 / FRONT"), new PlatformView(1, "02 / SIDE"), new PlatformView(3, "03 / PERSPECTIVE") };
            for (int i = 0; i < 3; i++) panels.Controls.Add(views[i], i, 0);
            root.Controls.Add(panels, 0, 3);
            values.Dock = DockStyle.Fill; values.TextAlign = ContentAlignment.MiddleLeft;
            values.Font = dataFont;
            root.Controls.Add(values, 0, 4);
            var chart = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
            chart.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); chart.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var chartHeader = new FlowLayoutPanel { Dock = DockStyle.Fill };
            chartHeader.Controls.Add(new Label { Text = "OUTPUT / last ~10 s     Pitch", AutoSize = true, ForeColor = Color.FromArgb(71, 218, 221) });
            chartHeader.Controls.Add(new Label { Text = "Roll", AutoSize = true, ForeColor = Color.FromArgb(255, 186, 87) });
            changed.AutoSize = true; chartHeader.Controls.Add(changed);
            chart.Controls.Add(chartHeader, 0, 0); chart.Controls.Add(graph, 0, 1); root.Controls.Add(chart, 0, 5);
            warning.Dock = DockStyle.Fill; warning.TextAlign = ContentAlignment.MiddleLeft;
            warning.ForeColor = Color.FromArgb(146, 168, 191);
            root.Controls.Add(warning, 0, 6);
            mode.SelectedIndexChanged += delegate {
                previous = null; lastChange = clock.Elapsed.TotalSeconds; graph.Reset();
                pitch = roll = 0; manualPitch.Enabled = manualRoll.Enabled = mode.SelectedIndex == 2;
            };
            mode.SelectedIndex = demo ? 1 : 0;
            timer.Tick += TickMotion;
            FormClosed += delegate { timer.Stop(); };
            Shown += delegate { lastTime = clock.Elapsed.TotalSeconds; timer.Start(); };
        }

        private void TickMotion(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.1, Math.Max(0, now - lastTime)); lastTime = now;
            Sample sample = null; string state;
            bool available;
            if (mode.SelectedIndex == 0) available = reader.TryRead(out sample, out state);
            else
            {
                sample = mode.SelectedIndex == 1 ? new Sample(new[] { 10 * Math.Sin(now * 0.8), 0,
                    12 * Math.Sin(now * 0.57 + 0.8), 0, 0, 0 }) :
                    new Sample(new[] { manualPitch.Value / 10.0, 0, manualRoll.Value / 10.0, 0, 0, 0 });
                state = mode.SelectedIndex == 1 ? "DEMO / generated motion" : "MANUAL / local angles";
                available = true;
            }
            status.Text = state;
            status.ForeColor = available ? Color.FromArgb(71, 218, 221) : Color.FromArgb(255, 186, 87);
            double targetPitch = 0, targetRoll = 0;
            bool clipped = false;
            if (sample != null)
            {
                bool different = previous == null;
                for (int i = 0; i < 6 && !different; i++) different = previous[i] != sample.Values[i];
                if (different) { previous = sample.Values; lastChange = now; }
                targetPitch = Motion.Target(sample.Pitch, (double)gain.Value, invertPitch.Checked, (double)limit.Value);
                targetRoll = Motion.Target(sample.Roll, (double)gain.Value, invertRoll.Checked, (double)limit.Value);
                clipped = Math.Abs(Motion.Normalize(sample.Pitch) * (double)gain.Value) > (double)limit.Value ||
                    Math.Abs(Motion.Normalize(sample.Roll) * (double)gain.Value) > (double)limit.Value;
                values.Text = string.Format(CultureInfo.InvariantCulture,
                    "INPUT  X/pitch {0,7:F2} deg    Y/yaw {1,7:F2} deg    Z/roll {2,7:F2} deg\n" +
                    "SPEED  X {3,7:F2} m/s    Y {4,7:F2} m/s    Z {5,7:F2} m/s", sample.Values[0], sample.Values[1],
                    sample.Values[2], sample.Values[3], sample.Values[4], sample.Values[5]);
                changed.Text = "Values unchanged: " + (now - lastChange).ToString("F1") + " s (no heartbeat in protocol)";
            }
            else { values.Text = "No valid input. Virtual platform returning to center.\nChannel: " + reader.MapName;
                changed.Text = "Start Unity Play, Demo, or Manual angles"; }
            pitch = Motion.Smooth(pitch, targetPitch, dt, (double)smoothing.Value);
            roll = Motion.Smooth(roll, targetRoll, dt, (double)smoothing.Value);
            pitch = Motion.Clamp(pitch, (double)limit.Value); roll = Motion.Clamp(roll, (double)limit.Value);
            foreach (PlatformView view in views) { view.Pitch = pitch; view.Roll = roll; }
            views[2].View = thirdView.SelectedIndex == 0 ? 3 : 2;
            views[2].Caption = thirdView.SelectedIndex == 0 ? "03 / PERSPECTIVE" : "03 / TOP";
            foreach (PlatformView view in views) view.Invalidate();
            manualValues.Text = string.Format(CultureInfo.InvariantCulture, "{0:+0.0;-0.0;0.0} / {1:+0.0;-0.0;0.0} deg", manualPitch.Value / 10m, manualRoll.Value / 10m);
            graph.Limit = (double)limit.Value; graph.Add(pitch, roll);
            warning.Text = string.Format(CultureInfo.InvariantCulture,
                "OUTPUT  Pitch {0:+0.00;-0.00;0.00} deg   Roll {1:+0.00;-0.00;0.00} deg   |   {2}Illustrative motion model; no hardware output.",
                pitch, roll, clipped ? "LIMIT REACHED  |  " : "");
            if (snapshot != null && !snapshotSaved && now > 1.2)
            {
                snapshotSaved = true;
                using (var bitmap = new Bitmap(Width, Height)) { DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height)); bitmap.Save(snapshot); }
                Close();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
            if (disposing) { uiFont.Dispose(); titleFont.Dispose(); dataFont.Dispose(); }
        }
    }
}
