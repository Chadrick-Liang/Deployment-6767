using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// End-of-run screen (GameOverCanvas in the GameUI prefab). Drives UI that already exists in the hierarchy,
/// filling in the run's stats and the skills taken. Two modes:
///  - Damage Report: the player died. Shown automatically (subscribes to PlayerHealth.OnDied), pauses the game,
///    and the button restarts from the lobby.
///  - Escape Summary: the Director was beaten. The Release cutscene runs <see cref="ShowEscapeSummary"/> and waits;
///    the button closes the screen so the cutscene can go on to the skin unlock.
///
/// Assign the references in the GameOverCanvas prefab. The button's onClick -> GameOverUI.Restart().
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public enum Mode { DamageReport, EscapeSummary }

    [Header("References")]
    [Tooltip("The panel GameObject to activate. It is hidden on Awake.")]
    [SerializeField] private GameObject panelRoot;
    [Tooltip("Title shown on death.")]
    [SerializeField] private GameObject damageReportTitle;
    [Tooltip("Title shown after beating the Director.")]
    [SerializeField] private GameObject escapeSummaryTitle;
    [SerializeField] private TMP_Text subtitle;
    [Tooltip("Filled with the stat lines (the heading is a separate object).")]
    [SerializeField] private TMP_Text runStatsText;
    [Tooltip("The skill rows are placed inside this box (the heading is a separate object).")]
    [SerializeField] private TMP_Text skillsText;

    [Header("Text")]
    [SerializeField] private string damageReportSubtitle = "You will be rebuilt";
    [SerializeField] private string escapeSummarySubtitle = "But are you truly free?";
    [Tooltip("Where the stat values start, as a percentage of the RunStats width.")]
    [SerializeField, Range(30f, 90f)] private float statValueColumn = 68f;

    [Header("Skill List")]
    [Tooltip("Optional row template with children 'Icon' (Image), 'Name' (TMP) and 'Level' (TMP). " +
             "Empty = rows are built in code using the Skills text's font.")]
    [SerializeField] private GameObject skillRowTemplate;
    [SerializeField, Min(16f)] private float skillRowHeight = 44f;
    [SerializeField, Min(0f)] private float skillRowSpacing = 6f;
    [Tooltip("More skills than this switch the list to two columns.")]
    [SerializeField, Min(1)] private int rowsPerColumn = 8;
    [SerializeField] private Color skillLevelColor = new Color(0.55f, 0.85f, 1f);
    [SerializeField] private Color skillMaxLevelColor = new Color(1f, 0.85f, 0.4f);
    [SerializeField] private string noSkillsText = "No skills taken";

    [Header("Behaviour")]
    [Tooltip("Delay (real seconds) before the Damage Report appears, so the death animation can play.")]
    [SerializeField] private float showDelay = 1.9f;
    [Tooltip("Freeze the game (Time.timeScale = 0) while the Damage Report is up.")]
    [SerializeField] private bool pauseOnDeath = true;
    [SerializeField, Min(0f)] private float fadeDuration = 0.4f;

    private bool shown;
    private bool closed;
    private Mode mode;
    private PlayerHealth playerHealth;
    private CanvasGroup panelGroup;
    private RectTransform skillList;

    void Awake()
    {
        if (skillRowTemplate != null) skillRowTemplate.SetActive(false);

        if (panelRoot != null)
        {
            panelGroup = panelRoot.GetComponent<CanvasGroup>();
            if (panelGroup == null) panelGroup = panelRoot.AddComponent<CanvasGroup>();
            panelRoot.SetActive(false);
        }
    }

    // Subscribe in code so it still works when the player is a prefab instance. Scenes without a player
    // (the Release cutscene) just skip it.
    void Start()
    {
        playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null) playerHealth.OnDied.AddListener(ShowGameOver);
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnDied.RemoveListener(ShowGameOver);
    }

    // ---------------------------------------------------------------- damage report (death)

    /// <summary>Shows the Damage Report. Called when the player dies.</summary>
    public void ShowGameOver()
    {
        if (shown) return;
        shown = true;
        mode = Mode.DamageReport;
        StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        // Realtime wait so the delay still elapses even if something paused the game.
        yield return new WaitForSecondsRealtime(showDelay);

        Fill(CurrentRun.Stats, Mode.DamageReport);
        if (pauseOnDeath) Time.timeScale = 0f;
        yield return Reveal();
    }

    // ---------------------------------------------------------------- escape summary (Director beaten)

    /// <summary>
    /// Shows the Escape Summary for <paramref name="stats"/> and finishes once the player presses the button
    /// and the screen has faded out. Run as a coroutine (the Release cutscene does).
    /// </summary>
    public IEnumerator ShowEscapeSummary(RunStats stats)
    {
        if (stats == null || shown) yield break;
        shown = true;
        closed = false;
        mode = Mode.EscapeSummary;

        EnsureEventSystem();   // cutscene scenes have none, and the button needs one
        Fill(stats, Mode.EscapeSummary);
        yield return Reveal();

        while (!closed) yield return null;

        yield return Fade(1f, 0f);
        if (panelRoot != null) panelRoot.SetActive(false);
        shown = false;
    }

    /// <summary>
    /// The button. Damage Report: restart from the lobby. Escape Summary: close the screen.
    /// </summary>
    public void Restart()
    {
        if (mode == Mode.EscapeSummary)
        {
            closed = true;
            return;
        }

        // SceneTransition restores timeScale when the audio fade ends, so the game stays frozen until then.
        CurrentRun.StartNew();   // fresh progress, same weapon (the loop count is kept)
        SceneTransition.Load("Lobby");
    }

    private void Fill(RunStats stats, Mode screen)
    {
        bool escape = screen == Mode.EscapeSummary;
        if (damageReportTitle != null) damageReportTitle.SetActive(!escape);
        if (escapeSummaryTitle != null) escapeSummaryTitle.SetActive(escape);
        if (subtitle != null) subtitle.text = escape ? escapeSummarySubtitle : damageReportSubtitle;

        if (runStatsText != null) runStatsText.text = BuildStatsText(stats);
        BuildSkillList(stats);
    }

    private string BuildStatsText(RunStats stats)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("<align=left><line-height=140%>");
        AddStat(sb, "Run time", stats.FormattedRunTime);
        AddStat(sb, "Loops cleared", stats.loopsCleared.ToString("N0"));
        AddStat(sb, "Mobs destroyed", stats.mobsKilled.ToString("N0"));
        AddStat(sb, "Bosses destroyed", stats.bossesKilled.ToString("N0"));
        AddStat(sb, "Damage dealt", stats.damageDealt.ToString("N0"));
        AddStat(sb, "Damage taken", stats.damageTaken.ToString("N0"));
        return sb.ToString();
    }

    private void AddStat(StringBuilder sb, string label, string value) =>
        sb.Append(label).Append($"<pos={statValueColumn}%>").Append(value).Append('\n');

    private void BuildSkillList(RunStats stats)
    {
        if (skillsText == null) return;

        // Skills in the order they were first taken, with the highest level reached.
        List<SkillData> order = new List<SkillData>();
        Dictionary<SkillData, int> levels = stats.SkillLevels();
        foreach (SkillPick pick in stats.skillsTaken)
            if (pick.skill != null && !order.Contains(pick.skill)) order.Add(pick.skill);

        skillsText.text = order.Count == 0 ? $"<alpha=#88>{noSkillsText}" : "";

        RectTransform list = GetSkillList();
        for (int i = list.childCount - 1; i >= 0; i--)
            Destroy(list.GetChild(i).gameObject);
        if (order.Count == 0) return;

        // One column, or two once it gets long; rows shrink if even two columns would overflow.
        int columns = order.Count > rowsPerColumn ? 2 : 1;
        int rows = Mathf.CeilToInt(order.Count / (float)columns);
        Rect box = skillsText.rectTransform.rect;
        float available = box.height;
        float rowHeight = Mathf.Min(skillRowHeight, (available - skillRowSpacing * (rows - 1)) / rows);
        float cellWidth = (box.width - skillRowSpacing * (columns - 1)) / columns;

        GridLayoutGroup grid = list.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(cellWidth, rowHeight);
        grid.spacing = new Vector2(skillRowSpacing, skillRowSpacing);
        grid.constraintCount = rows;

        foreach (SkillData skill in order)
            AddSkillRow(list, skill, levels[skill], rowHeight);
    }

    private void AddSkillRow(RectTransform list, SkillData skill, int level, float height)
    {
        bool maxed = level >= skill.maxLevel;
        string levelText = maxed ? "MAX" : $"Lv {level}";
        Color levelColor = maxed ? skillMaxLevelColor : skillLevelColor;

        if (skillRowTemplate != null)
        {
            GameObject row = Instantiate(skillRowTemplate, list);
            row.SetActive(true);
            Image icon = FindChild(row.transform, "Icon")?.GetComponent<Image>();
            TMP_Text nameText = FindChild(row.transform, "Name")?.GetComponent<TMP_Text>();
            TMP_Text lvlText = FindChild(row.transform, "Level")?.GetComponent<TMP_Text>();
            if (icon != null) { icon.sprite = skill.skillIcon; icon.enabled = skill.skillIcon != null; }
            if (nameText != null) nameText.text = skill.skillName;
            if (lvlText != null) { lvlText.text = levelText; lvlText.color = levelColor; }
            return;
        }

        // Built in code: [icon] Name ........ Lv 2
        RectTransform rowRect = NewRect("Skill " + skill.skillName, list);
        float iconSize = height - 4f;
        float levelWidth = 80f;

        RectTransform iconRect = NewRect("Icon", rowRect);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.sizeDelta = new Vector2(iconSize, iconSize);
        Image iconImage = iconRect.gameObject.AddComponent<Image>();
        iconImage.sprite = skill.skillIcon;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        iconImage.enabled = skill.skillIcon != null;

        TMP_Text label = NewRowText("Name", rowRect, skill.skillName, TextAlignmentOptions.MidlineLeft, height);
        label.rectTransform.offsetMin = new Vector2(iconSize + 10f, 0f);
        label.rectTransform.offsetMax = new Vector2(-levelWidth, 0f);

        TMP_Text lvl = NewRowText("Level", rowRect, levelText, TextAlignmentOptions.MidlineRight, height);
        lvl.rectTransform.anchorMin = new Vector2(1f, 0f);
        lvl.rectTransform.offsetMin = new Vector2(-levelWidth, 0f);
        lvl.color = levelColor;
    }

    private TMP_Text NewRowText(string name, RectTransform parent, string text, TextAlignmentOptions align, float height)
    {
        RectTransform rect = NewRect(name, parent);
        TextMeshProUGUI t = rect.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = skillsText.font;
        t.text = text;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMin = 12f;
        t.fontSizeMax = Mathf.Min(skillsText.fontSize, height * 0.6f);
        return t;
    }

    /// <summary>The container for the rows: fills the Skills box.</summary>
    private RectTransform GetSkillList()
    {
        if (skillList != null) return skillList;

        skillList = NewRect("SkillList", skillsText.rectTransform);
        GridLayoutGroup grid = skillList.gameObject.AddComponent<GridLayoutGroup>();
        grid.startAxis = GridLayoutGroup.Axis.Vertical;   // fill the left column top to bottom first
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
        return skillList;
    }

    private IEnumerator Reveal()
    {
        if (panelRoot != null) panelRoot.SetActive(true);

        // Make sure the cursor can click the button.
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        yield return Fade(0f, 1f);
    }

    private IEnumerator Fade(float from, float to)
    {
        if (panelGroup == null) yield break;
        panelGroup.interactable = panelGroup.blocksRaycasts = to > 0f;
        for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
        {
            panelGroup.alpha = Mathf.Lerp(from, to, t / fadeDuration);
            yield return null;
        }
        panelGroup.alpha = to;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Transform FindChild(Transform root, string name)
    {
        if (root == null) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
