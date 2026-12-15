using System;
using UnityEngine;

namespace _2DOF
{
    public class ObjectTelemetryData
    {
        private readonly object sync = new();
        private Vector3 angles;
        private Vector3 velocity;
        public Vector3 Angles
        {
            get { lock (sync) return angles; }
            set { lock (sync) angles = value; }
        }
        public Vector3 Velocity
        {
            get { lock (sync) return velocity; }
            set { lock (sync) velocity = value; }
        }
        public double[] DataArray
        {
            get
            {
                var result = new double[SendingData.SampleCount];
                CopyTo(result);
                return result;
            }
        }
        public void SetSample(Vector3 sampleAngles, Vector3 sampleVelocity)
        {
            lock (sync) { angles = sampleAngles; velocity = sampleVelocity; }
        }
        public void CopyTo(double[] destination)
        {
            if (destination == null || destination.Length < SendingData.SampleCount)
                throw new ArgumentException("A telemetry sample requires six doubles.", nameof(destination));
            lock (sync)
            {
                destination[0] = angles.x;
                destination[1] = angles.y;
                destination[2] = angles.z;
                destination[3] = velocity.x;
                destination[4] = velocity.y;
                destination[5] = velocity.z;
            }
        }
        public void Reset() => SetSample(Vector3.zero, Vector3.zero);
        public override string ToString() { lock (sync) return $"Angles: {angles}, Velocity: {velocity}"; }
    }
}
