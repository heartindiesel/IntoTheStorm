namespace UnityEngine.XR.Interaction.Toolkit.SampleContent
{



    public class RotationOscillator : MonoBehaviour
    {



        [SerializeField]
        float m_Speed = 1f;




        [SerializeField]
        float m_Angle = 45f;

        float m_StartRotation;
        float m_TimeOffset;
        Transform m_Transform;

        void Start()
        {
            m_Transform = transform;
            m_StartRotation = m_Transform.eulerAngles.y;
            m_TimeOffset = Time.time;
        }

        void Update()
        {

            float centerRotation = m_StartRotation + (m_Angle);


            float oscillation = Mathf.Sin((Time.time - m_TimeOffset) * m_Speed) * Mathf.Abs(m_Angle);


            m_Transform.eulerAngles = new Vector3(m_Transform.eulerAngles.x, centerRotation + oscillation, m_Transform.eulerAngles.z);
        }
    }
}
