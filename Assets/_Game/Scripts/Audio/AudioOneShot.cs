using System.Collections;
using UnityEngine;

public class AudioOneShot : MonoBehaviour
{
    public void ReleaseAfter(float seconds)
    {
        StartCoroutine(Release(seconds));
    }

    private IEnumerator Release(float seconds)
    {
        var source = GetComponent<AudioSource>();
        bool paused = false;
        while (seconds > 0f)
        {
            GameManager manager = GameManager.Instance;
            if (manager != null && (manager.CurrentState == GameManager.GameState.Preparing ||
                manager.CurrentState == GameManager.GameState.MainMenu))
                break;
            if (manager != null && (manager.CurrentState == GameManager.GameState.Paused ||
                manager.CurrentState == GameManager.GameState.Upgrading))
            {
                if (!paused && source != null) source.Pause();
                paused = true;
            }
            else
            {
                if (paused && source != null) source.UnPause();
                paused = false;
                seconds -= Time.unscaledDeltaTime;
            }
            yield return null;
        }
        Destroy(gameObject);
    }
}
