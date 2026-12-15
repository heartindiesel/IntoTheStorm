using UnityEngine;

public class EnemyCannonTargeting : MonoBehaviour
{
    public CannonController cannon;
    public Transform target;
    public Rigidbody targetRigidbody;

    public float maxRange = 150f;
    public float fireDelay = 2f;
    [Min(0f)] public float aimSpread = 6f;
    [Range(0f, 1f)] public float predictionAccuracy = 0.65f;
    [Min(0f)] public float firstShotDelay = 2.5f;

    private float nextFireTime;
    private Transform aimedTarget;
    private Vector3 aimOffset;

    private void OnEnable()
    {
        aimedTarget = null;
    }

    private void PrepareShot()
    {
        Vector2 offset = Random.insideUnitCircle * Mathf.Max(0f, aimSpread);
        aimOffset = new Vector3(offset.x, 0f, offset.y);
    }

    private void Update()
    {
        if (cannon == null || cannon.muzzle == null || target == null || !GameManager.CanPlay)
            return;

        if (aimedTarget != target)
        {
            aimedTarget = target;
            PrepareShot();
            nextFireTime = Time.time + Mathf.Max(0f, firstShotDelay);
        }

        Vector3 velocity = Vector3.zero;

        if (targetRigidbody != null)
            velocity = targetRigidbody.linearVelocity * Mathf.Clamp01(predictionAccuracy);

        float distance = Vector3.Distance(
            cannon.muzzle.position,
            target.position
        );

        if (distance > maxRange)
            return;

        bool aimed = cannon.AimAtBallisticTarget(
            target.position + aimOffset,
            velocity
        );

        if (!aimed)
            return;

        if (Time.time >= nextFireTime && cannon.CanFire())
        {
            cannon.Fire();
            nextFireTime = Time.time + fireDelay;
            PrepareShot();
        }
    }
}
