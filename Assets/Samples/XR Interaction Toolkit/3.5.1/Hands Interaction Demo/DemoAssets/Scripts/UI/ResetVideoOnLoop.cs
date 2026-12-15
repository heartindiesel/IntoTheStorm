using UnityEngine.Video;

namespace UnityEngine.XR.Interaction.Toolkit.SampleContent
{



    public class ResetVideoOnLoop : MonoBehaviour
    {



        [SerializeField]
        VideoPlayer m_VideoPlayer;

        void Start()
        {
            m_VideoPlayer.loopPointReached += OnLoopPointReached;
        }

        void OnDestroy()
        {
            m_VideoPlayer.loopPointReached -= OnLoopPointReached;
        }





        void OnLoopPointReached(VideoPlayer source)
        {
            source.enabled = false;
            source.enabled = true;
        }
    }
}
