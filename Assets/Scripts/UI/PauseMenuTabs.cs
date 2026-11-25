using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tab buttons for the pause menu (Settings / Memories / Player Stats).
/// Clicking a tab shows its panel, hides the others, and swaps the button sprites:
/// active tab = activeSprite, the rest = inactiveSprite.
/// </summary>
public class PauseMenuTabs : MonoBehaviour
{
    [System.Serializable]
    public class Tab
    {
        public Button button;
        public GameObject panel;
        [Tooltip("Optional: label recoloured with the active / inactive text colour.")]
        public TMP_Text label;
    }

    [SerializeField] private Tab[] tabs;
    [Tooltip("Tab shown when the pause menu opens.")]
    [SerializeField] private int defaultTab = 0;

    [Header("Look")]
    [SerializeField] private Sprite activeSprite;
    [SerializeField] private Sprite inactiveSprite;
    [SerializeField] private Color activeTextColor = Color.white;
    [SerializeField] private Color inactiveTextColor = Color.black;

    public int CurrentTab { get; private set; } = -1;

    private void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i; // capture for the lambda
            if (tabs[i].button != null)
                tabs[i].button.onClick.AddListener(() => Select(index));
        }
    }

    // Every time the pause menu opens, start on the default tab.
    private void OnEnable() => Select(defaultTab);

    public void Select(int index)
    {
        if (tabs == null || tabs.Length == 0) return;
        index = Mathf.Clamp(index, 0, tabs.Length - 1);
        CurrentTab = index;

        for (int i = 0; i < tabs.Length; i++)
        {
            bool on = i == index;
            Tab t = tabs[i];

            if (t.panel != null) t.panel.SetActive(on);

            if (t.button != null && t.button.image != null)
                t.button.image.sprite = on ? activeSprite : inactiveSprite;

            if (t.label != null)
                t.label.color = on ? activeTextColor : inactiveTextColor;
        }
    }
}
