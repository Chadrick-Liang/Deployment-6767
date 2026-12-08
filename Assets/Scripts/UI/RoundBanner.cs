using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Floating "DEPLOYMENT 6768 -> 6769" text above the player's head at the start of a round that was
/// entered straight from the previous MainMap (every round after the second; the first round change is
/// shown by the Ending cutscene instead).
///
/// BossRoomExit queues it (CurrentRun.QueueRoundBanner) when it loads a new MainMap directly; this
/// component consumes it in Start, so it never shows in the FinalBoss scene or on a fresh run.
///
/// Setup: on the Player prefab. Assign the Conthrax font and the Conthrax glow material.
/// </summary>
public class RoundBanner : MonoBehaviour
{
    [Header("Look")]
    [SerializeField] private TMP_FontAsset font;
    [Tooltip("TMP material with Glow enabled (Conthrax-SemiBold SDF Glow).")]
    [SerializeField] private Material glowMaterial;
    [SerializeField] private Color color = new Color(0.345f, 0.922f, 1f, 1f);
    [Tooltip("World-space font size of the number. The DEPLOYMENT label is half this.")]
    [SerializeField] private float fontSize = 4f;
    [SerializeField] private int sortingOrder = 500;

    [Header("Placement")]
    [Tooltip("Gap between the top of the player's sprite and the bottom of the text (world units).")]
    [SerializeField] private float heightAbovePlayer = 0.3f;
    [Tooltip("How far the text drifts upward over its lifetime.")]
    [SerializeField] private float floatDistance = 0.2f;

    [Header("Numbers")]
    [Tooltip("Keep in step with the Ending cutscene's First Deployment Number.")]
    [SerializeField] private int firstDeploymentNumber = 6767;

    [Header("Timing")]
    [SerializeField] private float startDelay = 0.9f;
    [SerializeField] private float fadeInDuration = 0.35f;
    [SerializeField] private float pauseBeforeChange = 0.9f;
    [SerializeField] private float holdAfterChange = 1.4f;
    [SerializeField] private float fadeOutDuration = 0.5f;

    private TextMeshPro text;
    private float offsetY;
    private float floatOffset;

    private void Start()
    {
        if (!CurrentRun.ConsumeRoundBanner())
        {
            enabled = false;
            return;
        }

        StartCoroutine(Play());
    }

    private void LateUpdate()
    {
        // Not parented to the player, so sprite flipping / scaling never mirrors the text.
        if (text != null)
            text.transform.position = transform.position + new Vector3(0f, offsetY + floatOffset, 0f);
    }

    private void OnDestroy()
    {
        if (text != null) Destroy(text.gameObject);
    }

    private IEnumerator Play()
    {
        yield return new WaitForSeconds(startDelay);

        int to = firstDeploymentNumber + CurrentRun.LoopCount;   // round 3 = loop 2 -> 6769
        int from = to - 1;
        Build(from);

        yield return Fade(0f, 1f, fadeInDuration, 0f, 0.35f);
        yield return new WaitForSeconds(pauseBeforeChange);
        yield return DeploymentNumberFx.Change(text, Format, from, to, color);
        yield return new WaitForSeconds(holdAfterChange);
        yield return Fade(1f, 0f, fadeOutDuration, 0.35f, 1f);

        Destroy(text.gameObject);
        text = null;
    }

    private IEnumerator Fade(float fromAlpha, float toAlpha, float duration, float floatFrom, float floatTo)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float k = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            text.alpha = Mathf.Lerp(fromAlpha, toAlpha, k);
            floatOffset = floatDistance * Mathf.Lerp(floatFrom, floatTo, k);
            elapsed += Time.deltaTime;
            yield return null;
        }
        text.alpha = toAlpha;
        floatOffset = floatDistance * floatTo;
    }

    private string Format(string number) => $"<size=50%>DEPLOYMENT</size>\n{number}";

    private void Build(int number)
    {
        // Height of the player's sprite above its pivot, measured once so animation doesn't make it bob.
        // Uses the highest visible sprite (the body), not just the first one found (that's the weapon).
        float top = float.NegativeInfinity;
        SpriteRenderer body = null;
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sr.enabled || sr.sprite == null) continue;
            if (sr.bounds.max.y > top) { top = sr.bounds.max.y; body = sr; }
        }
        top = body != null ? top - transform.position.y : 0.5f;
        offsetY = top + heightAbovePlayer;

        var go = new GameObject("RoundBanner");
        text = go.AddComponent<TextMeshPro>();
        if (font != null) text.font = font;
        if (glowMaterial != null) text.fontSharedMaterial = glowMaterial;
        text.fontSize = fontSize;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.alignment = TextAlignmentOptions.Bottom;
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.sizeDelta = new Vector2(10f, 2f);
        text.color = color;
        text.alpha = 0f;
        text.text = Format(number.ToString());

        MeshRenderer mr = text.GetComponent<MeshRenderer>();
        if (body != null) mr.sortingLayerID = body.sortingLayerID;
        mr.sortingOrder = sortingOrder;

        LateUpdate();
    }
}
