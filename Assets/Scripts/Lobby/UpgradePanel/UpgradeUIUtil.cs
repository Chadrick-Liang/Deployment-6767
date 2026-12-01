using UnityEngine;
using UnityEngine.UI;

namespace LobbyUpgrades
{
    /// <summary>
    /// Adds sensible layout components only if the prefab doesn't already have them,
    /// so you can override any of this by adding your own in the editor.
    /// </summary>
    internal static class UpgradeUIUtil
    {
        public static void EnsureVertical(GameObject go, float spacing, bool expandWidth)
        {
            if (go.GetComponent<LayoutGroup>() != null) return;
            var g = go.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = TextAnchor.UpperLeft;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = expandWidth;
            g.childForceExpandHeight = false;
        }

        public static void EnsureHorizontal(GameObject go)
        {
            if (go.GetComponent<LayoutGroup>() != null) return;
            var g = go.AddComponent<HorizontalLayoutGroup>();
            g.spacing = 0f;
            g.childAlignment = TextAnchor.MiddleLeft;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
        }

        public static void EnsurePreferred(GameObject go, float width, float height)
        {
            if (go.GetComponent<LayoutElement>() != null) return;
            var le = go.AddComponent<LayoutElement>();
            if (width >= 0f) le.preferredWidth = width;
            if (height >= 0f) le.preferredHeight = height;
        }
    }
}
