
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SkillSelectionUI : MonoBehaviour
{
    [Header("Player References")]
    [SerializeField] private PlayerExperience playerExperience;
    [SerializeField] private PlayerSkillManager skillManager;
    [SerializeField] private WeaponShoot weaponShoot; // for skills selection based on weapon type

    [Header("UI References")]
    [SerializeField] private GameObject skillSelectionPanel;
    [SerializeField] private SkillChoiceButton[] skillButtons;
    [SerializeField] private Animator levelUpAnimator;
    [Tooltip("Shown under whichever skill card is hovered.")]
    [SerializeField] private RectTransform playstylesPanel;

    [Header("Audio")]
    [Tooltip("Plays when the game freezes for a level up (with the level-up animation).")]
    [SerializeField] private AudioClip levelUpSound;
    [Tooltip("Plays when the skill choice screen pops up.")]
    [SerializeField] private AudioClip panelOpenSound;
    [Tooltip("Plays when a skill is picked.")]
    [SerializeField] private AudioClip skillSelectedSound;
    [Tooltip("Mixer group for these sounds.")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    [Header("Available Skills")]
    [SerializeField] private List<SkillData> availableSkills = new();

    [Header("Level Up Transition")]
    [SerializeField, Min(0f)]
    private float slowDownDuration = 0.6f;

    [SerializeField, Min(0f)]
    private float selectionInputDelay = 0.2f;

    private int pendingSelections = 0;
    private bool selectionOpen = false;
    private bool transitioning = false;
    private bool buttonsReady = false;

    private float previousTimeScale = 1f;

    private Coroutine slowdownRoutine;
    private Coroutine unlockRoutine;
    private Coroutine selectRoutine;

    private PlaystylesPanel playstylesContent;
    private SkillChoiceButton shownPlaystyleFor;
    private SkillData shownPlaystyleSkill;
    private bool hasPlaystyle;

    private void Awake()
    {
        // Falls back to the "Playstyles" child of the panel prefab
        if (playstylesPanel == null && skillSelectionPanel != null)
            playstylesPanel = skillSelectionPanel.transform.Find("Playstyles") as RectTransform;

        if (skillSelectionPanel != null)
            skillSelectionPanel.SetActive(false);

        if (playstylesPanel != null)
        {
            playstylesContent = playstylesPanel.GetComponent<PlaystylesPanel>();
            playstylesPanel.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        UpdatePlaystylesPanel();
    }

    // Shows the playstyles panel under the hovered card, hides it otherwise
    private void UpdatePlaystylesPanel()
    {
        if (playstylesPanel == null)
            return;

        SkillChoiceButton highlighted = null;

        if (selectionOpen && skillButtons != null)
        {
            foreach (SkillChoiceButton choice in skillButtons)
            {
                if (choice != null &&
                    choice.gameObject.activeInHierarchy &&
                    choice.IsHighlighted)
                {
                    highlighted = choice;
                    break;
                }
            }
        }

        // Refill the squares only when the hovered card changes
        SkillData highlightedSkill =
            highlighted != null ? highlighted.AssignedSkill : null;

        if (highlighted != shownPlaystyleFor ||
            highlightedSkill != shownPlaystyleSkill)
        {
            shownPlaystyleFor = highlighted;
            shownPlaystyleSkill = highlightedSkill;
            hasPlaystyle = highlighted != null &&
                (playstylesContent == null ||
                 playstylesContent.Show(highlighted.AssignedSkill, skillManager));
        }

        bool show = highlighted != null && hasPlaystyle;

        if (playstylesPanel.gameObject.activeSelf != show)
            playstylesPanel.gameObject.SetActive(show);

        if (show)
        {
            // Line up horizontally with the hovered card
            Vector3 pos = playstylesPanel.position;
            pos.x = highlighted.transform.position.x;
            playstylesPanel.position = pos;
        }
    }

    private void OnEnable()
    {
        // Find the player in the current scene if not assigned
        if (playerExperience == null)
        {
            playerExperience =
                FindFirstObjectByType<PlayerExperience>();
        }

        if (weaponShoot == null)
{
    weaponShoot = FindFirstObjectByType<WeaponShoot>();
}

        if (skillManager == null)
        {
            skillManager =
                FindFirstObjectByType<PlayerSkillManager>();
        }

        if (playerExperience != null)
        {
            playerExperience.OnLevelUp.AddListener(HandleLevelUp);
        }
        else
        {
            Debug.LogError(
                "[SkillSelectionUI] PlayerExperience not found!"
            );
        }

        if (skillManager == null)
        {
            Debug.LogError(
                "[SkillSelectionUI] PlayerSkillManager not found!"
            );
        }
    }

    private void OnDisable()
    {
        if (selectRoutine != null)
        {
            StopCoroutine(selectRoutine);
            selectRoutine = null;
        }

        if (playerExperience != null)
        {
            playerExperience.OnLevelUp.RemoveListener(HandleLevelUp);
        }

        if (slowdownRoutine != null)
        {
            StopCoroutine(slowdownRoutine);
            slowdownRoutine = null;
        }

        if (unlockRoutine != null)
        {
            StopCoroutine(unlockRoutine);
            unlockRoutine = null;
        }

        if (selectionOpen || transitioning)
        {
            Time.timeScale = previousTimeScale;
        }

        selectionOpen = false;
        transitioning = false;
        buttonsReady = false;
        pendingSelections = 0;

        if (skillSelectionPanel != null)
            skillSelectionPanel.SetActive(false);
    }

    private void HandleLevelUp(int newLevel)
    {
        pendingSelections++;

        Debug.Log(
            $"[SkillSelection] Level {newLevel} reached."
        );

        // Prevent multiple slowdown coroutines
        if (!selectionOpen && !transitioning)
        {
            previousTimeScale = Time.timeScale;
            transitioning = true;

            slowdownRoutine = StartCoroutine(
                SlowDownAndShow()
            );
        }
    }

    private IEnumerator SlowDownAndShow()
    {
        float elapsed = 0f;
        float startingScale = Time.timeScale;

        // Gradually slow gameplay using unscaled time
        while (elapsed < slowDownDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                elapsed / Mathf.Max(0.001f, slowDownDuration)
            );

            // Smoothstep easing
            float smoothProgress =
                progress * progress * (3f - 2f * progress);

            Time.timeScale = Mathf.Lerp(
                startingScale,
                0f,
                smoothProgress
            );

            yield return null;
        }

        // Completely pause the game
        Time.timeScale = 0f;
        
        transitioning = false;
        slowdownRoutine = null;

        PlayUISound(levelUpSound);
        
        if (levelUpAnimator != null)
        {
            levelUpAnimator.gameObject.SetActive(true);
            
            levelUpAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            levelUpAnimator.Play("LevelUp_Animation", 0, 0f);
            
            yield return new WaitForSecondsRealtime(0.65f);
            
            levelUpAnimator.gameObject.SetActive(false);
        }
        
        selectionOpen = true;
        
        ShowNextSelection();
    }

    private void ShowNextSelection()
    {
        if (pendingSelections <= 0)
        {
            CloseSelection();
            return;
        }

        if (skillSelectionPanel == null ||
            skillManager == null ||
            skillButtons == null ||
            skillButtons.Length == 0)
        {
            Debug.LogError(
                "[SkillSelectionUI] Missing UI or SkillManager references!"
            );

            CloseSelection();
            return;
        }

        List<SkillData> eligibleSkills = GetEligibleSkills();

        if (eligibleSkills.Count == 0)
        {
            Debug.Log(
                "[SkillSelection] No eligible skills remain."
            );

            pendingSelections = 0;
            CloseSelection();
            return;
        }

        pendingSelections--;
        buttonsReady = false;

        skillSelectionPanel.SetActive(true);
        PlayUISound(panelOpenSound);

        int choiceCount = Mathf.Min(
            skillButtons.Length,
            eligibleSkills.Count
        );

        // Randomly select skills without duplicates
        for (int i = 0; i < choiceCount; i++)
        {
            int randomIndex = Random.Range(
                i,
                eligibleSkills.Count
            );

            // Swap a random skill into this position
            SkillData temp = eligibleSkills[i];
            eligibleSkills[i] = eligibleSkills[randomIndex];
            eligibleSkills[randomIndex] = temp;

            SkillData skill = eligibleSkills[i];
            SkillChoiceButton choiceButton = skillButtons[i];

            if (choiceButton == null)
                continue;

            choiceButton.gameObject.SetActive(true);

            choiceButton.Setup(
                skill,
                skillManager.GetSkillLevel(skill),
                SelectSkill
            );

            // Disable button until the input delay finishes
            Button button = choiceButton.GetComponent<Button>();

            if (button != null)
                button.interactable = false;
        }

        // Hide unused buttons
        for (int i = choiceCount; i < skillButtons.Length; i++)
        {
            if (skillButtons[i] != null)
                skillButtons[i].gameObject.SetActive(false);
        }

        if (unlockRoutine != null)
            StopCoroutine(unlockRoutine);

        unlockRoutine = StartCoroutine(
            EnableSkillButtonsAfterDelay()
        );
    }

    private IEnumerator EnableSkillButtonsAfterDelay()
    {
        // Wait in real time even while Time.timeScale is zero
        yield return new WaitForSecondsRealtime(
            selectionInputDelay
        );

        // Wait until the player releases left-click
        while (Mouse.current != null &&
               Mouse.current.leftButton.isPressed)
        {
            yield return null;
        }

        // Wait one extra frame after release
        yield return null;

        foreach (SkillChoiceButton choice in skillButtons)
        {
            if (choice == null || !choice.gameObject.activeSelf)
                continue;

            Button button = choice.GetComponent<Button>();

            if (button != null)
                button.interactable = true;
        }

        buttonsReady = true;
        unlockRoutine = null;
    }

    
    private List<SkillData> GetEligibleSkills() // new for weapon-based skill selection
{
    List<SkillData> eligible = new();
    HashSet<SkillData> seen = new();

    if (weaponShoot == null || weaponShoot.CurrentWeapon == null)
    {
        Debug.LogError("[SkillSelectionUI] WeaponShoot or CurrentWeapon missing!");
        return eligible;
    }

    // Determine the currently equipped weapon category.
    SkillCategory currentCategory =
        weaponShoot.IsRangedWeapon
            ? SkillCategory.Nailgun
            : SkillCategory.Wrench;

    foreach (SkillData skill in availableSkills)
    {
        if (skill == null || !seen.Add(skill))
            continue;

        // Always allow player skills.
        // Only allow weapon skills matching the equipped weapon.
        if (skill.skillCategory != SkillCategory.Player &&
            skill.skillCategory != currentCategory)
        {
            continue;
        }

        int currentLevel = skillManager.GetSkillLevel(skill);

        // Exclude maxed-out skills.
        if (currentLevel >= skill.maxLevel)
            continue;

        eligible.Add(skill);
    }

    return eligible;
}


    private void SelectSkill(SkillChoiceButton choice)
    {
        if (!selectionOpen ||
            !buttonsReady ||
            choice == null ||
            choice.AssignedSkill == null)
        {
            return;
        }

        // Prevent processing multiple selections
        buttonsReady = false;

        // Lock the other cards while the chosen one plays its shimmer
        foreach (SkillChoiceButton other in skillButtons)
        {
            if (other == null || other == choice)
                continue;

            Button otherButton = other.GetComponent<Button>();

            if (otherButton != null)
                otherButton.interactable = false;
        }

        selectRoutine = StartCoroutine(FinishSelection(choice));
    }

    private IEnumerator FinishSelection(SkillChoiceButton choice)
    {
        // Let the whole shimmer play before the panel closes
        yield return choice.PlaySelectEffect();

        selectRoutine = null;

        SkillData selectedSkill = choice.AssignedSkill;

        skillManager.UpgradeSkill(selectedSkill);
        PlayUISound(skillSelectedSound);

        Debug.Log(
            $"[SkillSelection] Selected {selectedSkill.skillName}"
        );

        skillSelectionPanel.SetActive(false);

        // Process queued level-ups
        if (pendingSelections > 0)
        {
            ShowNextSelection();
        }
        else
        {
            CloseSelection();
        }
    }

    // AudioSources ignore Time.timeScale, so these play fine while the game is frozen.
    private void PlayUISound(AudioClip clip)
    {
        SfxPlayer.Play(clip, transform.position, audioOutput);
    }

    private void CloseSelection()
    {
        if (selectRoutine != null)
        {
            StopCoroutine(selectRoutine);
            selectRoutine = null;
        }

        if (unlockRoutine != null)
        {
            StopCoroutine(unlockRoutine);
            unlockRoutine = null;
        }

        if (skillSelectionPanel != null)
            skillSelectionPanel.SetActive(false);

        if (selectionOpen || transitioning)
        {
            Time.timeScale = previousTimeScale;
        }

        selectionOpen = false;
        transitioning = false;
        buttonsReady = false;
        pendingSelections = 0;
    }
}
