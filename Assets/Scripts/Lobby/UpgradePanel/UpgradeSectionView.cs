using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LobbyUpgrades
{
    /// <summary>One upgrade group: coloured tag on top, trace rows underneath.</summary>
    public class UpgradeSectionView : MonoBehaviour
    {
        [SerializeField] Image tagBackground;
        [SerializeField] TMP_Text tagLabel;
        [SerializeField] RectTransform rowsRoot;
        [SerializeField, Range(0f, 1f)] float tagBackgroundAlpha = 0.18f;
        [SerializeField] float spacing = 6f;

        public RectTransform RowsRoot => rowsRoot;

        public void Setup(UpgradeGroupDefinition group)
        {
            tagLabel.text = group.displayName;
            tagLabel.color = group.accent;
            var c = group.accent;
            tagBackground.color = new Color(c.r, c.g, c.b, tagBackgroundAlpha);

            UpgradeUIUtil.EnsureVertical(gameObject, spacing, true);
            UpgradeUIUtil.EnsureVertical(rowsRoot.gameObject, 0f, true);
        }
    }
}
