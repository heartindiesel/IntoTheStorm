using System;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace _4DOF
{
    /// <summary>
    /// Отправляет телеметрию в приложение X-DOF через общую память Windows.
    ///
    /// Каждые <see cref="SendIntervalMs"/> миллисекунд фоновый поток записывает
    /// шесть чисел double из <see cref="Data"/> в MemoryMappedFile с именем
    /// <see cref="MapName"/>. X-DOF и эмулятор платформы читают этот же блок.
    ///
    /// Размер пакета совпадает с 2DOF, но порядок и смысл каналов отличаются.
    /// В сцене должен работать только
    /// ОДИН отправитель: два отправителя будут перетирать данные друг друга,
    /// и платформа начнёт дёргаться между ними.
    /// </summary>
    public sealed class MotionTelemetrySender : IDisposable
    {
        /// <summary>Имя общей памяти. Должно совпадать с ключом в X-DOF.</summary>
        public const string MapName = "2DOFMemoryDataGrabber";

        /// <summary>Период отправки, мс.</summary>
        public const int SendIntervalMs = 20;
        public const int SampleBytes = MotionTelemetryData.ChannelCount * sizeof(double);

        /// <summary>Данные, которые уходят на платформу.</summary>
        public MotionTelemetryData Data { get; } = new MotionTelemetryData();

        /// <summary>Идёт ли отправка.</summary>
        public bool IsSending { get { lock (_lifecycle) return _thread != null && _thread.IsAlive; } }
        public string LastError => _lastError;

        private Thread _thread;
        private readonly string _mapName;
        private readonly object _lifecycle = new object();
        private readonly ManualResetEventSlim _stop = new ManualResetEventSlim(false);
        private bool _disposed;
        private volatile string _lastError;

        public MotionTelemetrySender(string mapName = MapName) { _mapName = mapName; }

        /// <summary>Запускает фоновую отправку. Повторный вызов ничего не делает.</summary>
        public void Start()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            lock (_lifecycle)
            {
                if (_disposed || (_thread != null && _thread.IsAlive) ||
                    Environment.GetEnvironmentVariable("STORM_DISABLE_HARDWARE") == "1") return;
                _stop.Reset();
                _lastError = null;
                _thread = new Thread(Loop) { IsBackground = true, Name = "4DOF telemetry sender" };
                _thread.Start();
            }
#endif
        }

        /// <summary>
        /// Останавливает отправку. Перед остановкой в память записываются нули,
        /// для запроса нейтрального состояния у получателя.
        /// </summary>
        public void Stop()
        {
            lock (_lifecycle)
            {
                if (_disposed) return;
                _stop.Set();
                if (_thread == null) return;
                if (_thread.IsAlive) _thread.Join(1000);
                if (!_thread.IsAlive) _thread = null;
            }
        }

        public void Dispose()
        {
            Stop();
            lock (_lifecycle)
            {
                if (_disposed) return;
                _disposed = true;
                if (_thread == null || !_thread.IsAlive) _stop.Dispose();
            }
        }

        private void Loop()
        {
            try
            {
                using var lease = new Mutex(false, "Local\\StormTelemetryWriter_" + _mapName);
                bool owned = false;
                try
                {
                    try { owned = lease.WaitOne(0); }
                    catch (AbandonedMutexException) { owned = true; }
                    if (!owned) { _lastError = "Telemetry channel already has a writer."; return; }
                    using var file = MemoryMappedFile.CreateOrOpen(_mapName, SampleBytes);
                    using var accessor = file.CreateViewAccessor(0, SampleBytes);
                    var buffer = new double[MotionTelemetryData.ChannelCount];
                    try
                    {
                        while (!_stop.IsSet)
                        {
                            Data.CopyTo(buffer);
                            accessor.WriteArray(0, buffer, 0, buffer.Length);
                            if (_stop.Wait(SendIntervalMs)) break;
                        }
                    }
                    finally
                    {
                        Array.Clear(buffer, 0, buffer.Length);
                        accessor.WriteArray(0, buffer, 0, buffer.Length);
                        accessor.Flush();
                    }
                }
                finally { if (owned) lease.ReleaseMutex(); }
            }
            catch (Exception error) { _lastError = error.GetType().Name + ": " + error.Message; }
        }
    }
}
