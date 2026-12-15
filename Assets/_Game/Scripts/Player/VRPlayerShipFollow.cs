using UnityEngine;

public class VRPlayerShipFollow : MonoBehaviour
{
    [Header("References")]
    public Transform ship;
    public Transform player;

    [Header("Position")]
    public Vector3 localPosition = new Vector3(0f, 1.7f, 0f);

    [Header("Rotation")]
    [Range(0f, 1f)]
    public float yawFollow = 1f;

    [Range(0f, 1f)]
    public float pitchFollow = 0f;

    [Range(0f, 1f)]
    public float rollFollow = 0f;

    [Header("Smoothing")]
    public float positionSmooth = 10f;
    public float rotationSmooth = 8f;

    private Vector3 previousEuler;
    private Vector3 continuousEuler;
    private bool initialized;
    private Transform trackedShip;
    private Vector3 hitOffset;
    private float hitRemaining;
    private float hitStrength;
    private const float HitDuration = 0.22f;

    public void ShakeOnHit(float strength)
    {
        if (!isActiveAndEnabled || player == null || !GameManager.CanPlay) return;
        hitStrength = Mathf.Max(hitStrength, Mathf.Clamp01(strength));
        hitRemaining = HitDuration;
    }

    public void ClearHitShake()
    {
        if (player != null) player.position -= hitOffset;
        hitOffset = Vector3.zero;
        hitRemaining = hitStrength = 0f;
    }

    private void OnDisable() => ClearHitShake();

    private void Awake()
    {
        if (player == null)
            return;
        var playerCamera = player.GetComponentInChildren<Camera>(true);
        if (playerCamera != null && playerCamera.GetComponent<DesktopMapView>() == null)
            playerCamera.gameObject.AddComponent<DesktopMapView>();
    }

    private static Vector3 AccumulateEuler(Vector3 continuous, Vector3 previous, Vector3 next)
    {
        return continuous + new Vector3(Mathf.DeltaAngle(previous.x, next.x),
            Mathf.DeltaAngle(previous.y, next.y), Mathf.DeltaAngle(previous.z, next.z));
    }

    void LateUpdate()
    {
        if (!ship || !player)
            return;

        player.position -= hitOffset;
        hitOffset = Vector3.zero;


        Vector3 targetPosition =
            ship.TransformPoint(localPosition);

        player.position = Vector3.Lerp(
            player.position,
            targetPosition,
            positionSmooth * Time.deltaTime
        );



        Vector3 shipEuler = ship.eulerAngles;
        if (!initialized || trackedShip != ship)
        {
            previousEuler = shipEuler;
            continuousEuler = new Vector3(Mathf.DeltaAngle(0f, shipEuler.x),
                Mathf.DeltaAngle(0f, shipEuler.y), Mathf.DeltaAngle(0f, shipEuler.z));
            initialized = true;
            trackedShip = ship;
        }
        continuousEuler = AccumulateEuler(continuousEuler, previousEuler, shipEuler);
        previousEuler = shipEuler;

        float targetYaw = continuousEuler.y;
        float targetPitch = continuousEuler.x;
        float targetRoll = continuousEuler.z;

        targetPitch *= pitchFollow;
        targetRoll *= rollFollow;

        targetYaw *= yawFollow;

        Quaternion targetRotation =
            Quaternion.Euler(
                targetPitch,
                targetYaw,
                targetRoll
            );

        player.rotation = Quaternion.Slerp(
            player.rotation,
            targetRotation,
            rotationSmooth * Time.deltaTime
        );
        if (GameManager.CanPlay && hitRemaining > 0f)
        {
            hitRemaining = Mathf.Max(0f, hitRemaining - Time.deltaTime);
            float amplitude = 0.012f * hitStrength * hitRemaining / HitDuration;
            float phase = Time.time * 26f;
            hitOffset = player.right * (Mathf.Sin(phase) * amplitude) + player.up * (Mathf.Sin(phase * 1.37f) * amplitude * .5f);
            player.position += hitOffset;
            if (hitRemaining <= 0f) hitStrength = 0f;
        }
        else if (!GameManager.CanPlay)
            hitRemaining = hitStrength = 0f;
    }
}
