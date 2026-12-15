namespace UnityEngine.XR.Interaction.Toolkit.Samples.Hands
{


















    public class OneEuroFilterVector3
    {
        const float k_DeltaTimeThreshold = 0.001f;
        const float k_TwoPi = 2f * Mathf.PI;

        Vector3 m_LastRawValue;
        Vector3 m_LastFilteredValue;
        readonly float m_MinCutoff;
        readonly float m_Beta;































        public OneEuroFilterVector3(Vector3 initialRawValue, float minCutoff = 50f, float beta = 10f)
        {
            m_LastRawValue = initialRawValue;
            m_LastFilteredValue = initialRawValue;
            m_MinCutoff = minCutoff;
            m_Beta = beta;
        }





        public void Initialize(Vector3 initialRawValue)
        {
            m_LastRawValue = initialRawValue;
            m_LastFilteredValue = initialRawValue;
        }







        public Vector3 Filter(Vector3 rawValue, float deltaTime)
        {
            return Filter(rawValue, deltaTime, m_MinCutoff, m_Beta);
        }











        public Vector3 Filter(Vector3 rawValue, float deltaTime, float minCutoff, float beta)
        {

            if (deltaTime < k_DeltaTimeThreshold || minCutoff < 0f || beta < 0f)
                return m_LastFilteredValue;




            float speed = ((rawValue - m_LastRawValue) / deltaTime).magnitude;



            float alpha = ComputeAlpha(minCutoff + beta * speed, deltaTime);


            Vector3 filteredValue = Vector3.Lerp(m_LastFilteredValue, rawValue, alpha);

            m_LastRawValue = rawValue;
            m_LastFilteredValue = filteredValue;

            return filteredValue;
        }

        static float ComputeAlpha(float cutoffFrequency, float deltaTime)
        {


            if (cutoffFrequency <= 0f)
                return 0f;

            float tau = 1f / (k_TwoPi * cutoffFrequency);
            return 1f / (1f + tau / deltaTime);
        }
    }
}
