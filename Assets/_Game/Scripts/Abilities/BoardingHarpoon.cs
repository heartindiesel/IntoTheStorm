using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class BoardingHarpoon : MonoBehaviour
{
    [Min(0.1f)] public float duration = 5f;
    [Min(1f)] public float breakDistance = 110f;
    [Range(0.1f, 1f)] public float ropeLengthRatio = 0.65f;
    [Min(0f)] public float springStrength = 0.5f;
    [Min(0f)] public float damping = 0.8f;
    [Min(0f)] public float maxAcceleration = 3.5f;
    public Transform hookVisual;
    private PlayerHealth owner;
    private EnemyHealth target;
    private Rigidbody ownerBody, targetBody;
    private LineRenderer rope;
    private float remaining, restLength;
    public float Remaining => remaining;
    public EnemyHealth Target => target;

    public void Attach(PlayerHealth source, EnemyHealth destination)
    {
        owner = source; target = destination;
        ownerBody = source != null ? source.GetComponent<Rigidbody>() : null;
        targetBody = destination != null ? destination.GetComponent<Rigidbody>() : null;
        rope = GetComponent<LineRenderer>();
        remaining = Mathf.Max(0.1f, duration);
        restLength = source != null && destination != null ? Mathf.Max(6f,
            Vector3.ProjectOnPlane(source.transform.position - destination.transform.position, Vector3.up).magnitude
            * Mathf.Clamp(ropeLengthRatio, 0.1f, 1f)) : 6f;
        UpdateRope();
    }
    public static float CalculatePull(float distance, float length, float awaySpeed,
        float spring, float drag, float limit)
    {
        if (distance <= length) return 0f;
        return Mathf.Clamp((distance - length) * Mathf.Max(0f, spring) + awaySpeed * Mathf.Max(0f, drag),
            0f, Mathf.Max(0f, limit));
    }
    private bool IsValid()
    {
        return owner != null && owner.isActiveAndEnabled && !owner.IsDead &&
            target != null && target.isActiveAndEnabled && !target.IsDead && targetBody != null && !targetBody.isKinematic;
    }
    private void FixedUpdate()
    {
        if (!IsValid()) { Destroy(gameObject); return; }
        if (!GameManager.CanPlay) return;
        remaining -= Time.fixedDeltaTime;
        Vector3 offset = Vector3.ProjectOnPlane(owner.transform.position - target.transform.position, Vector3.up);
        float distance = offset.magnitude;
        if (remaining <= 0f || distance > Mathf.Max(1f, breakDistance)) { Destroy(gameObject); return; }
        if (distance < 0.01f) return;
        Vector3 towardOwner = offset / distance;
        Vector3 relative = targetBody.linearVelocity - (ownerBody != null ? ownerBody.linearVelocity : Vector3.zero);
        float acceleration = CalculatePull(distance, restLength, -Vector3.Dot(relative, towardOwner),
            springStrength, damping, maxAcceleration);
        targetBody.AddForce(towardOwner * acceleration, ForceMode.Acceleration);
    }
    private void LateUpdate()
    {
        if (!IsValid()) { Destroy(gameObject); return; }
        UpdateRope();
    }
    private void UpdateRope()
    {
        if (rope == null || owner == null || target == null) return;
        Vector3 from = owner.transform.position + Vector3.up * 2f;
        Vector3 to = target.transform.position + Vector3.up * 2f;
        int count = Mathf.Max(2, rope.positionCount);
        if (rope.positionCount != count) rope.positionCount = count;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            rope.SetPosition(i, Vector3.Lerp(from, to, t) - Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.5f));
        }
        if (hookVisual != null)
        {
            hookVisual.position = to;
            if ((to - from).sqrMagnitude > 0.01f) hookVisual.rotation = Quaternion.LookRotation(to - from);
        }
    }
}
