using TMPro;
using UnityEngine;

public class IslandMultiplierRoulette : MonoBehaviour
{
    [SerializeField] private RectTransform strip;
    [SerializeField] private TMP_Text[] labels;
    [SerializeField] private UnityEngine.UI.Image[] frames;
    [SerializeField] private TMP_Text result;
    [SerializeField, Min(0f)] private float islandHeight = 18f;
    [SerializeField, Min(0.1f)] private float slotSpacing = 140f;
    private int winner;
    private Transform viewer;
    private float multiplier;
    private bool docked;
    public float Multiplier => multiplier;

    public void Show(float value, Transform island, Transform fallbackViewer)
    {
        docked = false;
        multiplier = value;
        viewer = fallbackViewer;
        if (viewer == null && Camera.main != null)
            viewer = Camera.main.transform;

        Vector3 anchor = Vector3.zero;
        if (island != null)
            anchor = island.position;
        else if (viewer != null)
            anchor = viewer.position + viewer.forward * 18f;
        transform.position = anchor + Vector3.up * islandHeight;
        if (island == null && viewer != null) transform.position = anchor + Vector3.up * 4f;
        winner = Mathf.Max(0, labels.Length - 5);
        for (int i = 0; i < labels.Length; i++)
        {
            float displayed = i == winner ? value : UpgradeManager.SelectMultiplier(
                ((i * 137 + 11) % 1000 + .5f) / 1000f, new Vector4(8f, 80f, 10f, 2f));
            labels[i].text = Format(displayed);
            labels[i].color = ColorFor(displayed);
            if (i < frames.Length && frames[i] != null)
                frames[i].color = Color.Lerp(new Color(.035f, .055f, .12f, 1f), ColorFor(displayed), .22f);
        }
        result.text = "ISLAND BONUS";
        result.color = Color.white;
        SetProgress(0f);
        FaceViewer();
        gameObject.SetActive(true);
    }

    public void DockAbove(RectTransform rewardPanel, float gap)
    {
        if (rewardPanel == null) return;
        var rect = (RectTransform)transform;
        rect.SetParent(rewardPanel, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        rect.anchoredPosition3D = new Vector3(0f,
            (rewardPanel.rect.height + rect.rect.height) * .5f + Mathf.Max(0f, gap), 0f);
        docked = true;
    }

    public void SetProgress(float easedProgress)
    {
        if (strip == null) return;
        float start = -slotSpacing * Mathf.Min(3, winner);
        strip.anchoredPosition = new Vector2(Mathf.Lerp(start, -slotSpacing * winner, Mathf.Clamp01(easedProgress)), 0f);
    }

    public void Reveal()
    {
        SetProgress(1f);
        result.text = multiplier == UpgradeManager.JackpotMultiplier ? "JACKPOT!  " + Format(multiplier) : "UPGRADE POWER  " + Format(multiplier);
        result.color = ColorFor(multiplier);
    }

    private void LateUpdate() { if (!docked) FaceViewer(); }
    private void FaceViewer()
    {
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        if (viewer == null) return;
        Vector3 direction = transform.position - viewer.position;
        if (direction.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }
    public static string Format(float value) => value == .5f ? "0.5x" : value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "x";
    public static Color ColorFor(float value)
    {
        if (value == UpgradeManager.JackpotMultiplier) return new Color(1f, .78f, .15f);
        if (value == 10f) return new Color(1f, .49f, .76f);
        if (value == 5f) return new Color(1f, .83f, .42f);
        if (value == 3f) return new Color(.48f, 1f, .64f);
        if (value == 2f) return new Color(.8f, .42f, 1f);
        if (value == .5f) return new Color(1f, .53f, .32f);
        if (value == 0f) return new Color(.9f, .55f, .52f);
        return new Color(.35f, .9f, 1f);
    }
}
