using System.Collections;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Video;

namespace UnityEngine.XR.Interaction.Toolkit.SampleContent
{



    public class TutorialVideoPlayer : MonoBehaviour
    {



        [SerializeField]
        TMP_Text m_HeaderText;




        [SerializeField]
        CanvasGroup m_VideoFadeGroup;




        [SerializeField]
        RawImage m_VideoImage;




        [SerializeField]
        VideoPlayer m_VideoPlayer;




        [SerializeField]
        GameObject m_UIContainer;




        [SerializeField]
        float m_FadeSpeedVideo = 1.0f;

        IEnumerator m_FadeEnumerator;

        void Start()
        {
            m_VideoFadeGroup.alpha = 0f;
            m_VideoImage.material.color = new Color(1f, 1f, 1f, 0f);

            StartCoroutine(DelayedStart());
        }

        IEnumerator DelayedStart()
        {
            yield return new WaitForSeconds(1.5f);

            StartCoroutine(FadeInVideo());
        }




        public void HideTutorial()
        {
            if (m_FadeEnumerator != null)
                StopCoroutine(m_FadeEnumerator);

            if (!gameObject.activeInHierarchy)
                return;

            m_FadeEnumerator = FadeOutVideo();
            StartCoroutine(m_FadeEnumerator);
        }

        IEnumerator FadeInVideo()
        {
            while (m_VideoFadeGroup.alpha < 1f)
            {
                m_VideoFadeGroup.alpha += Time.deltaTime * m_FadeSpeedVideo;
                m_VideoImage.material.color = new Color(1f, 1f, 1f, m_VideoFadeGroup.alpha);
                yield return null;
            }
        }

        IEnumerator FadeOutVideo()
        {
            while (m_VideoFadeGroup.alpha > 0f)
            {
                float fadeAmount = Time.deltaTime * m_FadeSpeedVideo;
                m_VideoFadeGroup.alpha -= fadeAmount;
                m_VideoImage.material.color = new Color(1f, 1f, 1f, m_VideoFadeGroup.alpha);

                yield return null;
            }

            m_VideoPlayer.targetTexture.Release();

            m_UIContainer.SetActive(false);
        }
    }
}
