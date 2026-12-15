using UnityEngine;

public class IslandCapture : MonoBehaviour
{
    [SerializeField] private float maxCaptureSpeed = 2f;

    private bool captured;
    public bool IsCaptured => captured;

    private void Awake()
    {
        var zone = GetComponent<Collider>();
        if (zone != null)
            zone.isTrigger = true;
    }

    private void OnTriggerStay(Collider other)
    {
        if (captured || !GameManager.CanPlay || GameManager.Instance == null)
            return;

        Rigidbody rb = other.attachedRigidbody;

        if (rb == null)
            return;

        if (!rb.CompareTag("Player"))
            return;

        if (rb.linearVelocity.magnitude > maxCaptureSpeed)
        {
            rb.GetComponent<GameplayHints>()?.WarnSlowDown();
            return;
        }

        captured = true;

        rb.GetComponent<GameplayHints>()?.ClearSlowDown();
        IslandCaptureFeedback.Play(transform.position, GetComponent<Collider>());

        UpgradeManager.Instance?.SetRewardIsland(transform);
        GameManager.Instance.ReachIsland();
    }
}
