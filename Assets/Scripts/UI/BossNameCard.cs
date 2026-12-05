using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss title card in the bottom-left corner, styled like Boss 1 / Boss 2's name (BossName in their prefabs:
/// white text, 72pt, at 70,60 on a 1920x1080 canvas). Slides in, holds, fades out, removes itself.
/// Built in code so it needs no setup. Call BossNameCard.Show(...) with the bosses' font (Conthrax-SemiBold SDF).
/// </summary>
public class BossNameCard : MonoBehaviour
{
    private CanvasGroup group;
    private RectTransform panel;
    private Vector2 restPos;

    public static BossNameCard Show(string title, float holdTime, TMP_FontAsset font)
    {
        var go = new GameObject("BossNameCard", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var card = go.AddComponent<BossNameCard>();
        card.group = go.GetComponent<CanvasGroup>();
        card.group.alpha = 0f;
        card.group.blocksRaycasts = false;
        card.group.interactable = false;

        // Same box as the other bosses' name text, anchored to the bottom-left corner.
        card.panel = NewRect("Panel", go.transform);
        card.panel.anchorMin = card.panel.anchorMax = card.panel.pivot = Vector2.zero;
        card.panel.sizeDelta = new Vector2(1000f, 120f);
        card.restPos = new Vector2(70f, 60f);
        card.panel.anchoredPosition = card.restPos;

        TextMeshProUGUI name = NewText("Title", card.panel, title, 72f, Color.white, font);
        RectTransform nameRt = name.rectTransform;
        nameRt.anchorMin = Vector2.zero;
        nameRt.anchorMax = Vector2.one;
        nameRt.pivot = Vector2.zero;
        nameRt.offsetMin = nameRt.offsetMax = Vector2.zero;

        card.StartCoroutine(card.Run(holdTime));
        return card;
    }

    private IEnumerator Run(float holdTime)
    {
        const float inTime = 0.45f, outTime = 0.6f;

        for (float t = 0f; t < inTime; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / inTime, 3f);
            group.alpha = k;
            panel.anchoredPosition = restPos + new Vector2(-70f * (1f - k), 0f);
            yield return null;
        }
        group.alpha = 1f;
        panel.anchoredPosition = restPos;

        yield return new WaitForSeconds(holdTime);

        for (float t = 0f; t < outTime; t += Time.deltaTime)
        {
            float k = t / outTime;
            group.alpha = 1f - k;
            panel.anchoredPosition = restPos + new Vector2(25f * k, 0f);
            yield return null;
        }
        Destroy(gameObject);
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color, TMP_FontAsset font)
    {
        RectTransform rt = NewRect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.BottomLeft;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }
}
