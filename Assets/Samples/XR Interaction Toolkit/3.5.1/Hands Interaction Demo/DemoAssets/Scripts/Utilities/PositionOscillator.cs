namespace UnityEngine.XR.Interaction.Toolkit.SampleContent
{



    public class PositionOscillator : MonoBehaviour
    {



        [SerializeField]
        float m_Speed = 1f;




        [SerializeField]
        float m_Distance = 1f;

        Vector3 m_StartPosition;
        float m_TimeOffset;
        Transform m_Transform;

        void Start()
        {
            m_Transform = transform;
            m_StartPosition = m_Transform.position;
            m_TimeOffset = Time.time;
        }

        void Update()
        {

            var offsetDirection = Vector3.up * (m_Distance);
            var oscillation = Mathf.Sin((Time.time - m_TimeOffset) * m_Speed) * Mathf.Abs(m_Distance);
            m_Transform.position = m_StartPosition + offsetDirection + (Vector3.up * oscillation);
        }
    }
}
