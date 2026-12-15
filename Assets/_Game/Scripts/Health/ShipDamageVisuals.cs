using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class ShipDamageVisuals : MonoBehaviour
{
    private struct Part { public Renderer renderer; public float threshold; public bool hiddenByDamage; }
    private readonly List<Part> parts = new();
    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            float threshold;
            switch (renderer.name)
            {
                case "StylShip_Flag1": case "StylShip_Flag2": case "StylShip_Box3": threshold = .75f; break;
                case "StylShip_SailBack": case "StylShip_Barrel2": case "StylShip_FencingBack": threshold = .5f; break;
                case "StylShip_SailFront": case "StylShip_FencingFront": case "StylShip_Ropes": threshold = .25f; break;
                default: continue;
            }
            parts.Add(new Part { renderer = renderer, threshold = threshold });
        }
    }

    private void LateUpdate()
    {
        if (health == null || health.MaxHealth <= 0f) return;
        float ratio = health.CurrentHealth / health.MaxHealth;
        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            if (part.renderer == null) continue;
            if (ratio <= part.threshold && !part.hiddenByDamage && part.renderer.enabled)
            {
                part.renderer.enabled = false;
                part.hiddenByDamage = true;
            }
            else if (ratio > part.threshold && part.hiddenByDamage)
            {
                part.renderer.enabled = true;
                part.hiddenByDamage = false;
            }
            parts[i] = part;
        }
    }
}
