using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// TEMPORARY end screen shown after the final boss is defeated, with a button back to the lobby.
/// Placeholder until the ending cutscene is added (then point Lobby Scene Name at the cutscene, or remove this).
///
/// Beating the final boss also clears the player's collected memories (saved), so they have to find all of
/// them again to reach the final boss next time.
///
/// Setup: add this to any object in the FinalBoss scene (e.g. FinalBossEncounter). It finds the
/// FinalBossEncounter and shows itself when the fight is completed; nothing needs wiring.
///
/// Template: with no Panel assigned it builds a simple screen in code (dark backdrop, title, subtitle,
/// "Return to Lobby" button). To use your own design, build a panel in the scene (keep it inactive),
/// assign it to Panel, and hook its button's OnClick to VictoryScreenUI.ReturnToLobby().
/// </summary>
public class VictoryScreenUI : MonoBehaviour
{
    [Header("Trigger")]
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private FinalBossEncounter encounter;
    [Tooltip("Real seconds after the last boss dies before the screen appears (lets the death play out).")]
    [SerializeField, Min(0f)] private float showDelay = 2.5f;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.6f;
    [Tooltip("Freeze the game while the screen is up (this also stops the pause menu opening).")]
    [SerializeField] private bool freezeGame = true;
    [Tooltip("Wipe the player's collected memories (and save) when the final boss is beaten.")]
    [SerializeField] private bool clearMemories = true;

    [Header("Your own panel (optional)")]
    [Tooltip("Leave empty to use the built-in template.")]
    [SerializeField] private GameObject panel;

    [Header("Template text")]
    [SerializeField] private string title = "VICTORY (temp screen)";
    [SerializeField, TextArea] private string subtitle = "The Director has been shut down.";
    [SerializeField] private string buttonText = "Return to Lobby";
    [SerializeField] private string lobbySceneName = "Lobby";
    [Tooltip("Font for the template text (e.g. the game's Conthrax font). Empty = TextMeshPro's default.")]
    [SerializeField] private TMP_FontAsset font;

    private static TMP_FontAsset templateFont;
    private CanvasGroup group;
    private bool shown;

    private void Start()
    {
        if (encounter == null) encounter = FindFirstObjectByType<FinalBossEncounter>();
        if (encounter != null) encounter.onFightCompleted.AddListener(Show);
        else Debug.LogWarning("[VictoryScreenUI] No FinalBossEncounter in the scene; call Show() yourself.", this);

        if (panel != null) panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (encounter != null) encounter.onFightCompleted.RemoveListener(Show);
    }

    /// <summary>Shows the end screen (once).</summary>
    public void Show()
    {
        if (shown) return;
        shown = true;

        // Cleared as soon as the fight is won (and saved), so quitting from the end screen still counts.
        if (clearMemories)
        {
            MemoryCollection.ResetAll();
            Debug.Log("[VictoryScreenUI] Final boss beaten: collected memories cleared.", this);
        }

        StartCoroutine(ShowRoutine());
    }

    /// <summary>Ends the run and loads the lobby. Hook your own button's OnClick here.</summary>
    public void ReturnToLobby()
    {
        // SceneTransition restores timeScale when the audio fade ends, so the game stays frozen until then.
        CurrentRun.End();      // the run is over; the next one starts fresh from the lobby
        SceneTransition.Load(lobbySceneName);
    }

    // ---------------------------------------------------------------- showing

    private IEnumerator ShowRoutine()
    {
        yield return new WaitForSecondsRealtime(showDelay);

        GameObject root = panel != null ? panel : BuildTemplate();
        root.SetActive(true);
        group = root.GetComponent<CanvasGroup>();
        if (group == null) group = root.AddComponent<CanvasGroup>();
        EnsureEventSystem();

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        group.alpha = 0f;
        group.interactable = false;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / fadeTime;
            yield return null;
        }
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        if (freezeGame) Time.timeScale = 0f;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.transform.SetParent(null);
    }

    // ---------------------------------------------------------------- built-in template

    private GameObject BuildTemplate()
    {
        templateFont = font;

        // Own overlay canvas, drawn above everything else.
        var canvasGo = new GameObject("VictoryScreen", typeof(RectTransform), typeof(Canvas),
                                      typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Dark backdrop.
        Image backdrop = NewImage("Backdrop", canvasGo.transform, new Color(0f, 0f, 0f, 0.8f));
        Stretch(backdrop.rectTransform);

        NewText("Title", canvasGo.transform, title, 110, FontStyles.Bold, new Vector2(0f, 160f), new Vector2(1400f, 160f));
        NewText("Subtitle", canvasGo.transform, subtitle, 40, FontStyles.Normal, new Vector2(0f, 50f), new Vector2(1400f, 120f));

        // Button.
        Image buttonImage = NewImage("ReturnButton", canvasGo.transform, new Color(0.15f, 0.55f, 0.95f, 1f));
        RectTransform br = buttonImage.rectTransform;
        br.anchoredPosition = new Vector2(0f, -120f);
        br.sizeDelta = new Vector2(460f, 100f);
        var button = buttonImage.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.8f, 0.9f, 1f);
        colors.pressedColor = new Color(0.6f, 0.7f, 0.8f);
        button.colors = colors;
        button.onClick.AddListener(ReturnToLobby);

        TMP_Text label = NewText("Label", buttonImage.transform, buttonText, 40, FontStyles.Bold, Vector2.zero, Vector2.zero);
        Stretch(label.rectTransform);

        return canvasGo;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static TMP_Text NewText(string name, Transform parent, string text, float size, FontStyles style,
                                    Vector2 position, Vector2 boxSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (templateFont != null) tmp.font = templateFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        RectTransform rt = tmp.rectTransform;
        rt.anchoredPosition = position;
        rt.sizeDelta = boxSize;
        return tmp;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
