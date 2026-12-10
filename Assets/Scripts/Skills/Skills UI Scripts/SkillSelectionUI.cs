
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

    [Header("Audio")]
    [Tooltip("Plays when the game freezes for a level up (with the level-up animation).")]
    [SerializeField] private AudioClip levelUpSound;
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

    /// <summary>
    /// True from the moment a level-up starts the slowdown until the last queued skill has been picked.
    /// Scene loads (SceneTransition) and boss exits wait on this so the player always gets to choose.
    /// </summary>
    public static bool IsSelecting => selectingCount > 0;
    private static int selectingCount;
    private bool countedAsSelecting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => selectingCount = 0;

    private void SetSelecting(bool on)
    {
        if (countedAsSelecting == on) return;
        countedAsSelecting = on;
        selectingCount = Mathf.Max(0, selectingCount + (on ? 1 : -1));
    }

    // Other systems (room camera transition, scene fade, hit stop) also write timeScale;
    // keep the game frozen while the picker is up.
    private void LateUpdate()
    {
        // During the slowdown itself, SlowDownAndShow drives timeScale.
        if (countedAsSelecting && !transitioning && Time.timeScale != 0f)
            Time.timeScale = 0f;
    }

    private void Awake()
    {
        if (skillSelectionPanel != null)
            skillSelectionPanel.SetActive(false);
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
        SetSelecting(false);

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
            // A hit stop (boss part dying) can be mid-freeze on the same frame as the level-up;
            // don't restore to that slow-motion scale afterwards.
            previousTimeScale = Time.timeScale >= 0.5f ? Time.timeScale : 1f;
            transitioning = true;
            SetSelecting(true);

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
        CurrentRun.RecordSkillTaken(selectedSkill, skillManager.GetSkillLevel(selectedSkill));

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
        SetSelecting(false);
    }
}
