using TMPro;
using UnityEngine;

public class ReplayTutorialTipsButton : MonoBehaviour
{
    private TMP_Text label;
    private void OnEnable()
    {
        label = GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "Replay Tutorial Tips";
    }
    public void Replay()
    {
        GameplayHints.ReplayAll();
        if (label != null) label.text = "Tutorial Tips Enabled";
    }
}
