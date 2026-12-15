using UnityEngine;

public class AbilityPulse : MonoBehaviour
{
    public float radius = 10f;
    public float duration = 0.7f;
    private float age;
    private void Update()
    {
        if (!GameManager.CanPlay) return;
        age += Time.deltaTime;
        float t = age / Mathf.Max(0.01f, duration);
        transform.localScale = Vector3.one * Mathf.Lerp(0.2f, radius * 2f, t);
        if (t >= 1f) Destroy(gameObject);
    }
}
