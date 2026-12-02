using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fills the pause menu's Stats panel with the player's live stats and skills.
/// Put it on "Stats Panel". Every field finds itself by the child names below if left empty:
///
///   Attributes/Attributes Box/Health Row/Health Value            current / max HP
///   Attributes/Attributes Box/Attack Row/Attack Value            damage per hit
///   Attributes/Attributes Box/AttackSpeed Row/AttackSpeed Value  attacks per second
///   Attributes/Attributes Box/Defense Row/Defense Value          % of damage blocked
///   Attributes/Attributes Box/MovementSpeed Row/MovementSpeed Value  % of base move speed
///   Attributes/Attributes Box/Ammo Row/Ammo Value                (no ammo system yet: shows Ammo Text)
///   Skills/Skills Grid                                            one card per skill the player owns
///
/// Skill cards: the first child of the Skills Grid is used as the template (needs an "Icon" Image and a
/// "Level" TMP text). The placeholder cards are hidden and the grid is rebuilt from the player's skills.
/// It refreshes when the panel opens and a few times a second while it's open (works while paused).
/// </summary>
public class StatsPanelUI : MonoBehaviour
{
    [Header("Player")]
    [Tooltip("The player's PlayerStats (drag the Player in). Its PlayerHealth and PlayerSkillManager are taken from " +
             "the same player. Leave empty to find the player automatically; this lives in the GameUI prefab, which " +
             "can't keep a link to a scene's Player, so a link set here only applies to that scene.")]
    [SerializeField] private PlayerStats playerStats;

    [Header("Attribute values (found by name if empty)")]
    [SerializeField] private TMP_Text healthValue;
    [SerializeField] private TMP_Text attackValue;
    [SerializeField] private TMP_Text attackSpeedValue;
    [SerializeField] private TMP_Text defenseValue;
    [SerializeField] private TMP_Text movementSpeedValue;
    [SerializeField] private TMP_Text ammoValue;
    [Tooltip("Shown in the Ammo row (there's no ammo system yet).")]
    [SerializeField] private string ammoText = "∞";

    [Tooltip("Add each stat's upgrade level after its value, e.g. \"57 / 57  Lv 2\".")]
    [SerializeField] private bool showStatLevels = true;

    [Header("Skills (found by name if empty)")]
    [SerializeField] private Transform skillsGrid;
    [Tooltip("Shown when the player has no skills yet. Optional.")]
    [SerializeField] private GameObject noSkillsMessage;
    [Tooltip("Show \"Lv 2/3\" instead of \"Lv 2\".")]
    [SerializeField] private bool showMaxSkillLevel = true;

    [Header("Refresh")]
    [Tooltip("Seconds between refreshes while the panel is open (real time, so it works while paused).")]
    [SerializeField, Min(0.05f)] private float refreshInterval = 0.25f;

    private PlayerStats stats;
    private PlayerHealth health;
    private PlayerSkillManager skills;

    private GameObject cardTemplate;
    private readonly List<GameObject> cards = new List<GameObject>();
    private float nextRefresh;
    private bool setUp;

    // ---------------------------------------------------------------- setup

    private void Awake() => SetUp();

    private void SetUp()
    {
        if (setUp) return;
        setUp = true;

        const string box = "Attributes/Attributes Box/";
        // Plain == null checks: Unity's "empty field" objects aren't C# null, so ??= would skip them.
        if (healthValue == null) healthValue = FindText(box + "Health Row/Health Value");
        if (attackValue == null) attackValue = FindText(box + "Attack Row/Attack Value");
        if (attackSpeedValue == null) attackSpeedValue = FindText(box + "AttackSpeed Row/AttackSpeed Value");
        if (defenseValue == null) defenseValue = FindText(box + "Defense Row/Defense Value");
        if (movementSpeedValue == null) movementSpeedValue = FindText(box + "MovementSpeed Row/MovementSpeed Value");
        if (ammoValue == null) ammoValue = FindText(box + "Ammo Row/Ammo Value");
        if (skillsGrid == null) skillsGrid = transform.Find("Skills/Skills Grid");

        // The first card becomes the template; all the placeholder cards are hidden.
        if (skillsGrid != null && skillsGrid.childCount > 0)
        {
            cardTemplate = skillsGrid.GetChild(0).gameObject;
            foreach (Transform card in skillsGrid) card.gameObject.SetActive(false);
        }
    }

    private TMP_Text FindText(string path)
    {
        Transform t = transform.Find(path);
        if (t == null)
        {
            Debug.LogWarning($"[StatsPanelUI] Couldn't find '{path}' under {name}. Assign it in the Inspector.", this);
            return null;
        }
        return t.GetComponent<TMP_Text>();
    }

    private bool FindPlayer()
    {
        // The linked player first; otherwise find it in the scene.
        if (stats == null) stats = playerStats != null ? playerStats : FindFirstObjectByType<PlayerStats>();
        if (stats != null)
        {
            Transform root = stats.transform.root;
            if (health == null) health = root.GetComponentInChildren<PlayerHealth>();
            if (skills == null) skills = root.GetComponentInChildren<PlayerSkillManager>();
        }
        if (health == null) health = FindFirstObjectByType<PlayerHealth>();
        if (skills == null) skills = FindFirstObjectByType<PlayerSkillManager>();
        return stats != null || health != null || skills != null;
    }

    // ---------------------------------------------------------------- refresh

    private void OnEnable()
    {
        SetUp();
        Refresh();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        Refresh();
    }

    /// <summary>Re-reads the player's stats and skills.</summary>
    public void Refresh()
    {
        nextRefresh = Time.unscaledTime + refreshInterval;
        if (!FindPlayer()) return;

        RefreshAttributes();
        RefreshSkills();
    }

    private void RefreshAttributes()
    {
        if (health != null)
            Set(healthValue, $"{Mathf.Max(0, health.Current)} / {health.Max}", PlayerStatType.Health);

        if (stats != null)
        {
            Set(attackValue, stats.AttackDamage.ToString("0.#"), PlayerStatType.AttackDamage);
            Set(attackSpeedValue, $"{stats.AttackSpeed:0.#}/s", PlayerStatType.AttackSpeed);
            Set(movementSpeedValue, $"{Mathf.RoundToInt(stats.MovementSpeed * 100f)}%", PlayerStatType.MovementSpeed);
        }

        // Defense: the real share of damage blocked (includes skill multipliers).
        if (health != null)
            Set(defenseValue, $"{Mathf.RoundToInt(health.DamageReduction * 100f)}%", PlayerStatType.Defense);

        if (ammoValue != null) ammoValue.text = ammoText;
    }

    private void Set(TMP_Text label, string value, PlayerStatType stat)
    {
        if (label == null) return;
        if (showStatLevels && stats != null)
            value += $"  <size=70%>Lv {stats.GetLevel(stat)}</size>";
        label.text = value;
    }

    private void RefreshSkills()
    {
        if (skills == null || skillsGrid == null || cardTemplate == null) return;

        int shown = 0;
        foreach (KeyValuePair<SkillData, int> pair in skills.SkillLevels)
        {
            SkillData skill = pair.Key;
            if (skill == null || pair.Value <= 0) continue;

            GameObject card = GetCard(shown++);
            card.name = (string.IsNullOrEmpty(skill.skillName) ? skill.name : skill.skillName) + " Card";

            Image icon = card.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null)
            {
                icon.sprite = skill.skillIcon;
                icon.enabled = skill.skillIcon != null;
            }

            TMP_Text level = card.transform.Find("Level")?.GetComponent<TMP_Text>();
            if (level != null)
                level.text = showMaxSkillLevel ? $"Lv {pair.Value}/{skill.maxLevel}" : $"Lv {pair.Value}";
        }

        for (int i = shown; i < cards.Count; i++) cards[i].SetActive(false);
        if (noSkillsMessage != null) noSkillsMessage.SetActive(shown == 0);
    }

    // Reuses the template for the first card, then clones it for the rest.
    private GameObject GetCard(int index)
    {
        while (cards.Count <= index)
            cards.Add(cards.Count == 0 ? cardTemplate : Instantiate(cardTemplate, skillsGrid));

        GameObject card = cards[index];
        card.SetActive(true);
        return card;
    }
}
