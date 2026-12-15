using UnityEngine;

[CreateAssetMenu(fileName = "ShipData", menuName = "Ship/Ship Data")]
public class ShipData : ScriptableObject
{
    [Header("Health")]
    public float maxHealth = 100f;
}
