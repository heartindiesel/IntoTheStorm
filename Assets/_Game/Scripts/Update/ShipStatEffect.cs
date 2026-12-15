using UnityEngine;

public enum ShipStat
{
    MaxSpeed,
    ReverseSpeed,
    Acceleration,
    SteeringForce
}

[CreateAssetMenu(menuName = "Game/Upgrade Effects/Ship Stat")]
public class ShipStatEffect : UpgradeEffect
{
    public ShipStat stat;
    public float value;
    public bool percentage = true;

    public override void ApplyScaled(ShipController ship, Health health, float multiplier)
    {
        if (ship == null) return;
        float value = this.value * EffectMultiplier(multiplier, this.value < 0f);
        switch (stat)
        {
            case ShipStat.MaxSpeed:
                ship.ModifyMaxSpeed(value, percentage);
                break;

            case ShipStat.ReverseSpeed:
                ship.ModifyReverseSpeed(value, percentage);
                break;

            case ShipStat.Acceleration:
                ship.ModifyAcceleration(value, percentage);
                break;

            case ShipStat.SteeringForce:
                ship.ModifySteeringForce(value, percentage);
                break;
        }
    }
}
