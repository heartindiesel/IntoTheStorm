using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Security;

namespace Storm.PlatformSimulator
{
    public sealed class Sample
    {
        public readonly double[] Values;
        public Sample(double[] values) { Values = (double[])values.Clone(); }
        public double Pitch { get { return Values[0]; } }
        public double Roll { get { return Values[2]; } }
    }

    public sealed class TelemetryReader
    {
        public const string DefaultMap = "2DOFMemoryDataGrabber";
        public readonly string MapName;
        public TelemetryReader(string mapName) { MapName = mapName; }

        public bool TryRead(out Sample sample, out string status)
        {
            sample = null;
            try
            {
                using (var map = MemoryMappedFile.OpenExisting(MapName, MemoryMappedFileRights.Read))
                using (var view = map.CreateViewAccessor(0, 48, MemoryMappedFileAccess.Read))
                {
                    var first = new double[6];
                    var second = new double[6];
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        view.ReadArray(0, first, 0, 6);
                        view.ReadArray(0, second, 0, 6);
                        bool equal = true;
                        for (int i = 0; i < 6; i++)
                        {
                            if (double.IsNaN(second[i]) || double.IsInfinity(second[i]))
                            {
                                status = "Invalid telemetry: NaN / Infinity";
                                return false;
                            }
                            if (first[i] != second[i]) equal = false;
                        }
                        if (!equal) continue;
                        sample = new Sample(second);
                        status = "Channel available";
                        return true;
                    }
                    status = "Sample changing during read; retrying";
                    return false;
                }
            }
            catch (FileNotFoundException) { status = "Waiting for Unity telemetry"; }
            catch (UnauthorizedAccessException) { status = "Access denied: run both apps as the same Windows user"; }
            catch (SecurityException) { status = "Windows blocked access to the telemetry channel"; }
            catch (IOException error) { status = "Channel unavailable: " + error.Message; }
            catch (ArgumentException) { status = "Channel has an incompatible size or name"; }
            return false;
        }
    }

    public static class Motion
    {
        public static double Normalize(double angle)
        {
            double wrapped = angle % 360;
            if (wrapped > 180) wrapped -= 360;
            if (wrapped < -180) wrapped += 360;
            return wrapped;
        }
        public static double Clamp(double value, double limit) { return Math.Max(-limit, Math.Min(limit, value)); }
        public static double Target(double angle, double gain, bool invert, double limit)
        {
            return Clamp(Normalize(angle) * gain * (invert ? -1 : 1), limit);
        }
        public static double Smooth(double current, double target, double dt, double seconds)
        {
            return seconds <= 0 ? target : current + (target - current) * (1 - Math.Exp(-dt / seconds));
        }
    }
}
