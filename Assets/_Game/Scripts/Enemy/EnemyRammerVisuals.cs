using UnityEngine;

public class EnemyRammerVisuals : MonoBehaviour
{
    [SerializeField] private Renderer[] hiddenRenderers;
    [SerializeField] private Transform prow;
    [SerializeField] private Vector3 prowScaleMultiplier = new Vector3(1.6f, 1.6f, 1.4f);
    [SerializeField] private Color prowColor = new Color(.24f, .27f, .3f, 1f);
    private bool applied;

    public void Apply()
    {
        if (applied) return;
        applied = true;
        if (hiddenRenderers != null)
            foreach (var renderer in hiddenRenderers)
                if (renderer != null) renderer.enabled = false;
        if (prow == null) return;
        prow.localScale = Vector3.Scale(prow.localScale, prowScaleMultiplier);
        if (!prow.TryGetComponent<Renderer>(out var prowRenderer)) return;
        var block = new MaterialPropertyBlock();
        prowRenderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor", prowColor);
        prowRenderer.SetPropertyBlock(block);
    }
}
