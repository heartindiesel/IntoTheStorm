namespace UnityEngine.XR.Interaction.Toolkit.Samples.Hands
{



    public class ToggleGameObject : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The GameObject to toggle the active state for.")]
        GameObject m_ActivationGameObject;




        public GameObject activationGameObject
        {
            get => m_ActivationGameObject;
            set => m_ActivationGameObject = value;
        }

        [SerializeField]
        [Tooltip("Whether the GameObject is currently active.")]
        bool m_CurrentlyActive;




        public bool currentlyActive
        {
            get => m_CurrentlyActive;
            set
            {
                m_CurrentlyActive = value;
                activationGameObject.SetActive(m_CurrentlyActive);
            }
        }




        public void ToggleActiveState()
        {
            m_CurrentlyActive = !m_CurrentlyActive;
            activationGameObject.SetActive(m_CurrentlyActive);
        }
    }
}
