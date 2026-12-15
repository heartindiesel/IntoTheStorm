using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FloatingObstacle : MonoBehaviour
{
    [Range(0f, 45f)] public float maximumTilt = 20f;

    private Rigidbody body;
    private WaveSystem waves;
    private Vector3 anchor;
    private Quaternion heading;

    private void Start()
    {
        body = GetComponent<Rigidbody>();
        waves = FindFirstObjectByType<WaveSystem>();
        anchor = body.position;
        heading = body.rotation;
        if (waves == null || !body.isKinematic)
            enabled = false;
    }

    private void FixedUpdate()
    {
        if (!GameManager.CanPlay || waves == null)
            return;

        waves.GetSurfaceSampler().GetHeightAndGradient(anchor, out float height, out Vector3 normal);
        Vector3 position = anchor;
        position.y = height;
        Quaternion tilt = Quaternion.RotateTowards(Quaternion.identity,
            Quaternion.FromToRotation(Vector3.up, normal), maximumTilt);
        body.MovePosition(position);
        body.MoveRotation(tilt * heading);
    }
}
