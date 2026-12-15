using System;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace _2DOF
{
    public sealed class SendingData : IDisposable
    {
        public const int WAIT_TIME = 20;
        public const int SampleCount = 6;
        public const int SampleBytes = SampleCount * sizeof(double);
        public readonly ObjectTelemetryData ObjectTelemetryData = new();
        private readonly string mapName;
        private readonly object lifecycle = new();
        private readonly ManualResetEventSlim stop = new(false);
        private Thread thread;
        private bool disposed;
        private volatile string lastError;
        public string LastError => lastError;
        public bool IsRunning { get { lock (lifecycle) return thread != null && thread.IsAlive; } }

        public SendingData(string mapName = "2DOFMemoryDataGrabber")
        {
            this.mapName = mapName;
        }

        public void SendingStart()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            lock (lifecycle)
            {
                if (disposed || (thread != null && thread.IsAlive) ||
                    Environment.GetEnvironmentVariable("STORM_DISABLE_HARDWARE") == "1") return;
                stop.Reset();
                lastError = null;
                thread = new Thread(HandlerData) { IsBackground = true, Name = "Ship telemetry" };
                thread.Start();
            }
#endif
        }

        public void SendingStop()
        {
            lock (lifecycle)
            {
                if (disposed) return;
                stop.Set();
                if (thread == null) return;
                if (thread.IsAlive) thread.Join(1000);
                if (!thread.IsAlive) thread = null;
            }
        }

        private void HandlerData()
        {
            try
            {
                using var lease = new Mutex(false, "Local\\StormTelemetryWriter_" + mapName);
                bool owned = false;
                try
                {
                    try { owned = lease.WaitOne(0); }
                    catch (AbandonedMutexException) { owned = true; }
                    if (!owned) { lastError = "Telemetry channel already has a writer."; return; }
                    using var map = MemoryMappedFile.CreateOrOpen(mapName, SampleBytes);
                    using var accessor = map.CreateViewAccessor(0, SampleBytes);
                    var sample = new double[SampleCount];
                    try
                    {
                        while (!stop.IsSet)
                        {
                            ObjectTelemetryData.CopyTo(sample);
                            accessor.WriteArray(0, sample, 0, SampleCount);
                            if (stop.Wait(WAIT_TIME)) break;
                        }
                    }
                    finally
                    {
                        Array.Clear(sample, 0, sample.Length);
                        accessor.WriteArray(0, sample, 0, sample.Length);
                        accessor.Flush();
                    }
                }
                finally { if (owned) lease.ReleaseMutex(); }
            }
            catch (Exception error)
            {
                lastError = error.GetType().Name + ": " + error.Message;
            }
        }

        public void Dispose()
        {
            SendingStop();
            lock (lifecycle)
            {
                if (disposed) return;
                disposed = true;
                if (thread == null || !thread.IsAlive) stop.Dispose();
            }
        }
    }
}
