using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using Storm.PlatformSimulator;

internal static class SimulatorTests
{
    private static int assertions;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }
    private static void Near(double actual, double expected, string message)
    {
        Check(Math.Abs(actual - expected) < 1e-9, message + ": " + actual + " != " + expected);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--publisher") return Publish(args[1], args[2]);
        try
        {
            Near(Motion.Normalize(359), -1, "Unity Euler wrap");
            Near(Motion.Normalize(-359), 1, "Negative wrap");
            Near(Motion.Target(30, 1, false, 15), 15, "Positive travel limit");
            Near(Motion.Target(-30, 1, false, 15), -15, "Negative travel limit");
            Near(Motion.Target(359, 2, true, 15), 2, "Normalize before gain and inversion");
            Near(Motion.Smooth(8, 0, 0.02, 0), 0, "Immediate centering without smoothing");
            double one = Motion.Smooth(0, 10, 0.1, 0.12), many = 0;
            for (int i = 0; i < 5; i++) many = Motion.Smooth(many, 10, 0.02, 0.12);
            Near(one, many, "Smoothing independent of polling frequency");
            Check(one > 0 && one < 10, "Smoothing does not overshoot");
            Check(Motion.Smooth(10, 0, 1, 0.12) < 0.01, "Lost input returns to center");
            string name = "StormSimulatorTest_" + Guid.NewGuid().ToString("N");
            var reader = new TelemetryReader(name);
            Sample sample; string status;
            Check(!reader.TryRead(out sample, out status), "Missing channel handled");
            using (var child = new Publisher(name, "normal"))
            {
                Check(reader.TryRead(out sample, out status), "Read from independent process");
                double[] expected = { 7.25, 123.5, -11.75, 1.5, -2.5, 3.5 };
                for (int i = 0; i < 6; i++) Near(sample.Values[i], expected[i], "Binary double at offset " + i * 8);
                Near(sample.Pitch, 7.25, "Pitch is first double");
                Near(sample.Roll, -11.75, "Roll is third double, not yaw");
                Check(reader.TryRead(out sample, out status), "Steady / paused sample remains valid");
                CheckWindow(name);
                using (var map = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read))
                {
                    bool refused = false;
                    try { using (var view = map.CreateViewAccessor(0, 48, MemoryMappedFileAccess.Write)) { } }
                    catch (UnauthorizedAccessException) { refused = true; }
                    Check(refused, "Read-only rights cannot acquire writable view");
                }
            }
            Check(!reader.TryRead(out sample, out status), "Reader releases handle; writer exit removes map");
            using (var child = new Publisher(name, "normal"))
                Check(reader.TryRead(out sample, out status), "Reconnect after restart with same name");
            using (var child = new Publisher(name, "nan"))
                Check(!reader.TryRead(out sample, out status) && status.Contains("Invalid"), "Reject NaN packet");
            using (var child = new Publisher(name, "infinity"))
                Check(!reader.TryRead(out sample, out status) && status.Contains("Invalid"), "Reject infinity packet");
            using (var child = new Publisher(name, "changing"))
            {
                int successes = 0;
                for (int i = 0; i < 100; i++)
                {
                    if (!reader.TryRead(out sample, out status)) continue;
                    successes++;
                    for (int j = 0; j < 6; j++) Check(!double.IsNaN(sample.Values[j]), "Changing packet stays finite");
                }
                Check(successes > 0, "Read while publisher updates");
            }
            Check(!reader.TryRead(out sample, out status), "No lingering handle after repeated reads");
            Console.WriteLine("PASS: " + assertions + " assertions; independent-process 48-byte IPC, reconnect, invalid data, limits, smoothing.");
            Console.WriteLine("Only unique StormSimulatorTest_* channels used; production / hardware channel untouched.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static T Field<T>(SimulatorForm form, string name)
    {
        return (T)typeof(SimulatorForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
    }

    private static void Tick(SimulatorForm form)
    {
        typeof(SimulatorForm).GetMethod("TickMotion", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(form, new object[] { null, EventArgs.Empty });
    }

    private static void CheckWindow(string name)
    {
        using (var form = new SimulatorForm(name, false, null))
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-20000, -20000);
            form.ShowInTaskbar = false;
            form.Show();
            Application.DoEvents();
            Field<NumericUpDown>(form, "smoothing").Value = 0;
            Tick(form);
            Near(Field<double>(form, "pitch"), 7.25, "Whole app consumes publisher pitch");
            Near(Field<double>(form, "roll"), -11.75, "Whole app consumes publisher roll");
            Check(Field<Label>(form, "status").Text == "Channel available", "Whole app shows available channel");
            var mode = Field<ComboBox>(form, "mode");
            mode.SelectedIndex = 2;
            Field<TrackBar>(form, "manualPitch").Value = 300;
            Field<TrackBar>(form, "manualRoll").Value = -100;
            Tick(form);
            Near(Field<double>(form, "pitch"), 15, "Manual mode clips above travel limit");
            Near(Field<double>(form, "roll"), -10, "Manual mode preserves unclipped roll");
            Check(Field<Label>(form, "warning").Text.Contains("LIMIT REACHED"), "Clipping visibly reported");
            Field<CheckBox>(form, "invertRoll").Checked = true;
            Tick(form);
            Near(Field<double>(form, "roll"), 10, "UI inversion reaches model");
            Field<ComboBox>(form, "thirdView").SelectedIndex = 1;
            Tick(form);
            Check(Field<PlatformView[]>(form, "views")[2].View == 2, "Top view selection reaches renderer");
            form.ClientSize = new Size(1120, 780);
            using (var image = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                image.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "preview-manual-top.png"));
            }
            mode.SelectedIndex = 1;
            Tick(form);
            Check(Field<Label>(form, "status").Text.Contains("DEMO"), "Demo runs independently of telemetry mode");
            form.ClientSize = new Size(1320, 850);
            Field<ComboBox>(form, "thirdView").SelectedIndex = 0;
            Field<NumericUpDown>(form, "smoothing").Value = 0.12m;
            Field<CheckBox>(form, "invertRoll").Checked = false;
            for (int i = 0; i < 60; i++) { Thread.Sleep(20); Tick(form); }
            using (var image = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                image.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "preview-demo.png"));
            }
        }
        using (var disconnected = new SimulatorForm(name + "_missing", false, null))
        {
            disconnected.StartPosition = FormStartPosition.Manual;
            disconnected.Location = new Point(-20000, -20000);
            disconnected.ShowInTaskbar = false;
            disconnected.Show();
            Application.DoEvents();
            Tick(disconnected);
            Check(Field<Label>(disconnected, "status").Text.Contains("Waiting"), "Whole app survives absent publisher");
            using (var image = new Bitmap(disconnected.Width, disconnected.Height))
            {
                disconnected.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                image.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "preview-waiting.png"));
            }
        }
    }

    private static int Publish(string name, string kind)
    {
        using (var ready = EventWaitHandle.OpenExisting(name + "_ready"))
        using (var stop = EventWaitHandle.OpenExisting(name + "_stop"))
        using (var map = MemoryMappedFile.CreateNew(name, 48))
        using (var view = map.CreateViewAccessor(0, 48, MemoryMappedFileAccess.Write))
        {
            double[] values = { 7.25, 123.5, -11.75, 1.5, -2.5, 3.5 };
            if (kind == "nan") values[4] = double.NaN;
            if (kind == "infinity") values[0] = double.PositiveInfinity;
            view.WriteArray(0, values, 0, 6);
            ready.Set();
            while (!stop.WaitOne(20))
            {
                if (kind == "changing") { values[0] += 0.01; values[2] -= 0.01; }
                view.WriteArray(0, values, 0, 6);
            }
        }
        return 0;
    }

    private sealed class Publisher : IDisposable
    {
        private readonly EventWaitHandle ready, stop;
        private readonly Process process;
        public Publisher(string name, string kind)
        {
            ready = new EventWaitHandle(false, EventResetMode.ManualReset, name + "_ready");
            stop = new EventWaitHandle(false, EventResetMode.ManualReset, name + "_stop");
            process = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                "--publisher " + name + " " + kind) { UseShellExecute = false, CreateNoWindow = true });
            if (!ready.WaitOne(5000)) { Dispose(); throw new Exception("Test publisher did not start"); }
        }
        public void Dispose()
        {
            stop.Set();
            if (!process.WaitForExit(5000)) { process.Kill(); process.WaitForExit(); }
            process.Dispose(); ready.Dispose(); stop.Dispose();
        }
    }
}
