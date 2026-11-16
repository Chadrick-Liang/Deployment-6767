using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One image on the minimap: a wall/floor tile, or an overlay (door, room icon).
/// No logic; <see cref="MinimapView"/> tells it what to show. Built in code, so there's no prefab to set up.
/// </summary>
public sealed class MinimapCell : MonoBehaviour
{
    Image image;

    public static MinimapCell Create(RectTransform parent, string name, Vector2 anchoredPos, int size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = anchoredPos;

        var cell = go.AddComponent<MinimapCell>();
        cell.image = go.AddComponent<Image>();
        cell.image.raycastTarget = false; // the minimap never blocks clicks on other UI
        return cell;
    }

    public void MoveTo(Vector2 anchoredPos) => ((RectTransform)transform).anchoredPosition = anchoredPos;

    public void Apply(Sprite sprite, Color color)
    {
        bool visible = sprite != null;
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if (!visible) return;
        image.sprite = sprite;
        image.color = color;
    }
}
