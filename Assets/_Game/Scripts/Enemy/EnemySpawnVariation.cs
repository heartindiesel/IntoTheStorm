using System;
using UnityEngine;

[Serializable]
public class EnemySpawnVariation
{
    public bool randomizeStats = true;
    public Vector2 health = new Vector2(0.8f, 1.15f);
    public Vector2 speed = new Vector2(0.85f, 1.15f);
    public Vector2 engine = new Vector2(0.85f, 1.15f);
    public Vector2 steering = new Vector2(0.8f, 1.2f);
    public Vector2 incomingDamage = new Vector2(0.9f, 1.1f);
    public Vector2 damage = new Vector2(0.75f, 1.1f);
    public Vector2 reload = new Vector2(0.9f, 1.3f);
    public Vector2 projectileSpeed = new Vector2(0.9f, 1.1f);
    public Vector2 aimSpeed = new Vector2(0.85f, 1.15f);
    public Vector2 aimSpread = new Vector2(0.9f, 1.35f);
    public Vector2 prediction = new Vector2(0.8f, 1.05f);
    public Vector2 range = new Vector2(0.85f, 1.1f);
    public Vector2 combatDistance = new Vector2(0.8f, 1.2f);
    public Vector2 ramImpact = new Vector2(0.8f, 1.15f);
    public Vector2 ramDamageCap = new Vector2(18f, 25f);
    public Vector2 ramLeadTime = new Vector2(0.3f, 0.8f);
    public Vector2 ramRecoveryTime = new Vector2(2.5f, 4f);
    public Vector2 ramRecoveryDistance = new Vector2(22f, 32f);

    public static float Sample(Vector2 bounds)
    {
        float min = Mathf.Max(0.01f, Mathf.Min(bounds.x, bounds.y));
        float max = Mathf.Max(min, Mathf.Max(bounds.x, bounds.y));
        return UnityEngine.Random.Range(min, max);
    }

    private float Factor(Vector2 bounds)
    {
        return randomizeStats ? Sample(bounds) : 1f;
    }

    public void Apply(GameObject enemy, bool rammer)
    {
        EnemyShipController movement = enemy.GetComponent<EnemyShipController>();
        EnemyHealth enemyHealth = enemy.GetComponent<EnemyHealth>();
        movement.isRammer = rammer;
        enemy.name = rammer ? "Enemy Rammer" : "Enemy Gunship";
        enemyHealth.SetMaxHealth(enemyHealth.MaxHealth * Factor(health), true);
        enemyHealth.incomingDamageMultiplier = Mathf.Clamp(
            enemyHealth.incomingDamageMultiplier * Factor(incomingDamage), 0.2f, 2f);
        float speedFactor = Factor(speed) * (rammer ? 1.15f : 1f);
        movement.maxSpeed *= speedFactor;
        movement.reverseSpeed *= speedFactor;
        movement.engineForce *= Factor(engine) * (rammer ? 1.15f : 1f);
        movement.steeringForce *= Factor(steering);
        movement.impactDamageMultiplier = Factor(ramImpact);
        movement.maxImpactDamage = randomizeStats ? Sample(ramDamageCap) : 25f;

        float damageFactor = Factor(damage);
        float reloadFactor = Factor(reload);
        float projectileFactor = Factor(projectileSpeed);
        float aimFactor = Factor(aimSpeed);
        foreach (CannonController cannon in enemy.GetComponentsInChildren<CannonController>(true))
        {
            cannon.damageMultiplier *= damageFactor;
            cannon.reloadTime = Mathf.Max(0.1f, cannon.reloadTime * reloadFactor);
            cannon.projectileSpeed *= projectileFactor;
            cannon.yawSpeed *= aimFactor;
            cannon.pitchSpeed *= aimFactor;
            if (rammer)
                cannon.enabled = false;
        }
        foreach (EnemyCannonTargeting targeting in enemy.GetComponentsInChildren<EnemyCannonTargeting>(true))
        {
            targeting.fireDelay = Mathf.Max(0.1f, targeting.fireDelay * reloadFactor);
            targeting.firstShotDelay *= Factor(reload);
            targeting.aimSpread *= Factor(aimSpread);
            targeting.predictionAccuracy = Mathf.Clamp01(targeting.predictionAccuracy * Factor(prediction));
            targeting.maxRange *= Factor(range);
            if (rammer)
                targeting.enabled = false;
        }
        foreach (EnemyShipNavigation navigation in enemy.GetComponentsInChildren<EnemyShipNavigation>(true))
        {
            navigation.desiredDistance *= Factor(combatDistance);
            navigation.ramLeadTime = randomizeStats ? Sample(ramLeadTime) : 0.6f;
            navigation.ramRecoveryTime = randomizeStats ? Sample(ramRecoveryTime) : 3f;
            navigation.ramRecoveryDistance = randomizeStats ? Sample(ramRecoveryDistance) : 25f;
        }
        if (rammer)
        {
            TintSails(enemy);
            enemy.GetComponent<EnemyRammerVisuals>()?.Apply();
        }
    }

    private static void TintSails(GameObject enemy)
    {
        var properties = new MaterialPropertyBlock();
        foreach (Renderer renderer in enemy.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null || material.name.IndexOf("sail", StringComparison.OrdinalIgnoreCase) < 0 ||
                    !material.HasProperty("_BaseColor"))
                    continue;
                renderer.GetPropertyBlock(properties, i);
                properties.SetColor("_BaseColor", new Color(0.85f, 0.2f, 0.12f, 1f));
                renderer.SetPropertyBlock(properties, i);
                properties.Clear();
            }
        }
    }
}
