using UnityEngine;

[CreateAssetMenu(menuName = "Game/Upgrade")]
public class UpgradeData : ScriptableObject
{
    public string upgradeName;
    [TextArea] public string description;
    public Sprite icon;

    [Min(0f)]
    public float weight = 1f;

    public bool rare;
    public UpgradeEffect[] effects;
}
