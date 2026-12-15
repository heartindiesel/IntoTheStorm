using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UpgradeCard : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;

    public void Setup(UpgradeData upgrade)
    {
        title.text = upgrade.upgradeName;
        description.text = upgrade.description;

        if (icon != null)
        {
            icon.sprite = upgrade.icon;
            icon.enabled = upgrade.icon != null;
        }
    }
}
