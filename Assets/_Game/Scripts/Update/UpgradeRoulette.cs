using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class UpgradeRoulette : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject upgradeCardPrefab;
    [SerializeField] private RectTransform centerMarker;
    [SerializeField] private ParticleSystem confetti;
    [SerializeField] private IslandMultiplierRoulette multiplierRoulettePrefab;
    [SerializeField, Min(0f)] private float multiplierPanelGap = 35f;
    private IslandMultiplierRoulette multiplierRoulette;
    private float selectedMultiplier = 1f;

    [Header("Animation")]
    [SerializeField, Min(0.1f)] private float spinDuration = 5f;
    [SerializeField, Min(0f)] private float resultDisplayDuration = 2.5f;

    [Header("Settings")]
    [SerializeField, Min(10)] private int cardCount = 60;

    private readonly List<GameObject> spawnedCards = new();

    private UpgradeData selectedUpgrade;
    private Coroutine spinRoutine;
    [SerializeField] private UpgradeResultDisplay resultDisplay;
    [SerializeField] private GameObject captureIntro;

    public bool Open(
        UpgradeData winningUpgrade,
        List<UpgradeData> upgradePool,
        float multiplier = 1f,
        Transform island = null
    )
    {
        if (spinRoutine != null || winningUpgrade == null || upgradePool == null || upgradePool.Count == 0 ||
            content == null || centerMarker == null || !(content.parent is RectTransform) ||
            upgradeCardPrefab == null || upgradeCardPrefab.GetComponent<UpgradeCard>() == null ||
            upgradeCardPrefab.GetComponent<RectTransform>() == null)
            return false;

        selectedUpgrade = winningUpgrade;
        selectedMultiplier = multiplier;
        if (multiplierRoulettePrefab != null)
        {
            if (multiplierRoulette == null) multiplierRoulette = Instantiate(multiplierRoulettePrefab);
            multiplierRoulette.Show(multiplier, island, Camera.main != null ? Camera.main.transform : null);
            multiplierRoulette.DockAbove(transform as RectTransform, multiplierPanelGap);
        }

        gameObject.SetActive(true);

        ClearCards();

        spinRoutine = StartCoroutine(Spin(winningUpgrade, upgradePool));
        return true;
    }

    private IEnumerator Spin(
        UpgradeData winningUpgrade,
        List<UpgradeData> upgradePool
    )
    {
        ShowCaptureIntro();
        float introTime = 0f;
        while (introTime < 1.4f)
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Upgrading)
                introTime += Time.unscaledDeltaTime;
            else if (GameManager.Instance.CurrentState != GameManager.GameState.Paused)
            {
                FinishSpin();
                yield break;
            }
            yield return null;
        }
        if (captureIntro != null) captureIntro.SetActive(false);

        int count = Mathf.Max(10, cardCount);
        int winningIndex = Random.Range(count / 2, count - 2);
        RectTransform winningCard = null;

        for (int i = 0; i < count; i++)
        {
            UpgradeData upgrade;

            if (i == winningIndex)
            {
                upgrade = winningUpgrade;
            }
            else
            {
                upgrade = GetValidRandomUpgrade(upgradePool);
            }

            GameObject card = CreateCard(upgrade);

            if (i == winningIndex)
                winningCard = card.GetComponent<RectTransform>();
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        yield return null;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        RectTransform parent = content.parent as RectTransform;
        if (winningCard == null || centerMarker == null || parent == null)
        {
            FinishSpin();
            yield break;
        }




        float markerX = GetCenterInParent(centerMarker, parent).x;
        float winnerX = GetCenterInParent(winningCard, parent).x;

        float startX = content.anchoredPosition.x;
        float targetX = startX + markerX - winnerX;

        float elapsed = 0f;

        while (elapsed < spinDuration)
        {
            if (GameManager.Instance != null &&
                GameManager.Instance.CurrentState != GameManager.GameState.Upgrading)
            {
                if (GameManager.Instance.CurrentState == GameManager.GameState.Paused)
                {
                    yield return null;
                    continue;
                }
                FinishSpin();
                yield break;
            }
            elapsed += Time.unscaledDeltaTime;

            float t =
                Mathf.Clamp01(
                    elapsed / spinDuration
                );

            float eased =
                1f - Mathf.Pow(1f - t, 4f);

            float x =
                Mathf.Lerp(
                    startX,
                    targetX,
                    eased
                );
            if (multiplierRoulette != null) multiplierRoulette.SetProgress(eased);

            content.anchoredPosition =
                new Vector2(
                    x,
                    content.anchoredPosition.y
                );

            yield return null;
        }

        content.anchoredPosition =
            new Vector2(
                targetX,
                content.anchoredPosition.y
            );

        while (GameManager.Instance != null &&
            GameManager.Instance.CurrentState == GameManager.GameState.Paused)
            yield return null;

        if (GameManager.Instance != null &&
            GameManager.Instance.CurrentState != GameManager.GameState.Upgrading)
        {
            FinishSpin();
            yield break;
        }

        var manager = UpgradeManager.Instance;
        if (manager != null)
        {
            if (resultDisplay != null)
                resultDisplay.Capture(selectedUpgrade, manager, selectedMultiplier);
            manager.ApplyUpgrade(selectedUpgrade, selectedMultiplier);
        }
        if (multiplierRoulette != null) multiplierRoulette.Reveal();

        if (confetti != null && selectedMultiplier > 0f)
            confetti.Play(true);

        elapsed = 0f;
        while (elapsed < resultDisplayDuration)
        {
            if (GameManager.Instance == null ||
                GameManager.Instance.CurrentState == GameManager.GameState.Upgrading)
                elapsed += Time.unscaledDeltaTime;
            else if (GameManager.Instance.CurrentState != GameManager.GameState.Paused)
                break;
            yield return null;
        }
        if (resultDisplay != null && manager != null &&
            (GameManager.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Upgrading ||
             GameManager.Instance.CurrentState == GameManager.GameState.Paused))
        {
            resultDisplay.Reveal(selectedUpgrade);
            elapsed = 0f;
            const float animationDuration = 1.5f;
            const float totalDuration = 5f;
            while (elapsed < totalDuration)
            {
                if (GameManager.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Upgrading)
                {
                    elapsed += Time.unscaledDeltaTime;
                    resultDisplay.Animate(elapsed / animationDuration);
                }
                else if (GameManager.Instance.CurrentState != GameManager.GameState.Paused)
                    break;
                yield return null;
            }
        }
        FinishSpin();
    }

    private void ShowCaptureIntro()
    {
        if (captureIntro == null) return;
        captureIntro.transform.SetAsLastSibling();
        captureIntro.SetActive(true);
    }

    private UpgradeData GetValidRandomUpgrade(List<UpgradeData> upgradePool)
    {
        for (int attempt = 0; attempt < upgradePool.Count; attempt++)
        {
            UpgradeData upgrade = upgradePool[Random.Range(0, upgradePool.Count)];
            if (upgrade != null)
                return upgrade;
        }

        return selectedUpgrade;
    }

    private static Vector2 GetCenterInParent(RectTransform rect, RectTransform parent)
    {
        Vector3 worldCenter = rect.TransformPoint(rect.rect.center);
        return parent.InverseTransformPoint(worldCenter);
    }

    private GameObject CreateCard(UpgradeData upgrade)
    {
        GameObject card = Instantiate(upgradeCardPrefab, content);
        UpgradeCard cardUI = card.GetComponent<UpgradeCard>();

        cardUI.Setup(upgrade);

        spawnedCards.Add(card);

        return card;
    }

    private void FinishSpin()
    {
        spinRoutine = null;
        gameObject.SetActive(false);
        if (GameManager.Instance != null &&
            GameManager.Instance.CurrentState == GameManager.GameState.Upgrading)
            GameManager.Instance.FinishUpgrade();
    }

    private void OnDisable()
    {
        if (captureIntro != null) captureIntro.SetActive(false);
        if (resultDisplay != null) resultDisplay.Hide();
        if (multiplierRoulette != null) multiplierRoulette.gameObject.SetActive(false);
        if (spinRoutine != null)
            StopCoroutine(spinRoutine);
        if (confetti != null)
            confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        spinRoutine = null;
        if (GameManager.Instance != null &&
            GameManager.Instance.CurrentState == GameManager.GameState.Upgrading)
            GameManager.Instance.FinishUpgrade();
    }

    private void OnDestroy()
    {
        if (multiplierRoulette != null) Destroy(multiplierRoulette.gameObject);
    }

    private void ClearCards()
    {
        foreach (GameObject card in spawnedCards)
        {
            if (card != null)
                Destroy(card);
        }

        spawnedCards.Clear();

        content.anchoredPosition = Vector2.zero;
    }
}
