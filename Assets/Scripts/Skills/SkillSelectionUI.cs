
using System.Collections.Generic;
using UnityEngine;

public class SkillSelectionUI : MonoBehaviour
{
    [Header("Player References")]
    [SerializeField] private PlayerExperience playerExperience;
    [SerializeField] private PlayerSkillManager skillManager;

    [Header("UI References")]
    [SerializeField] private GameObject skillSelectionPanel;
    [SerializeField] private SkillChoiceButton[] skillButtons;

    [Header("Available Skills")]
    [SerializeField] private List<SkillData> availableSkills = new();

    private int pendingSelections = 0;
    private bool selectionOpen = false;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        if (skillSelectionPanel != null)
            skillSelectionPanel.SetActive(false);
    }

    private void OnEnable()
    {
        if (playerExperience != null)
            playerExperience.OnLevelUp.AddListener(HandleLevelUp);
    }

    private void OnDisable()
    {
        if (playerExperience != null)
            playerExperience.OnLevelUp.RemoveListener(HandleLevelUp);

        if (selectionOpen)
        {
            Time.timeScale = previousTimeScale;
            selectionOpen = false;
        }
    }

    private void HandleLevelUp(int newLevel)
    {
        pendingSelections++;

        Debug.Log(
            $"[SkillSelection] Level {newLevel} reached."
        );

        if (!selectionOpen)
            ShowNextSelection();
    }

    private void ShowNextSelection()
    {
        if (pendingSelections <= 0)
        {
            CloseSelection();
            return;
        }

        List<SkillData> eligibleSkills =
            GetEligibleSkills();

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

        // Pause only when opening the first selection
        if (!selectionOpen)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            selectionOpen = true;
        }

        skillSelectionPanel.SetActive(true);

        // Randomly select skills without duplicates
        int choiceCount = Mathf.Min(
            skillButtons.Length,
            eligibleSkills.Count
        );

        for (int i = 0; i < choiceCount; i++)
        {
            int randomIndex = Random.Range(
                i,
                eligibleSkills.Count
            );

            // Swap a random skill into the current position
            SkillData temp = eligibleSkills[i];
            eligibleSkills[i] = eligibleSkills[randomIndex];
            eligibleSkills[randomIndex] = temp;

            SkillData skill = eligibleSkills[i];

            skillButtons[i].gameObject.SetActive(true);

            skillButtons[i].Setup(
                skill,
                skillManager.GetSkillLevel(skill),
                SelectSkill
            );
        }

        // Hide unused buttons when fewer than 3 remain
        for (int i = choiceCount;
             i < skillButtons.Length;
             i++)
        {
            skillButtons[i].gameObject.SetActive(false);
        }
    }

    private List<SkillData> GetEligibleSkills()
    {
        List<SkillData> eligible = new();
        HashSet<SkillData> seen = new();

        foreach (SkillData skill in availableSkills)
        {
            if (skill == null || !seen.Add(skill))
                continue;

            int currentLevel =
                skillManager.GetSkillLevel(skill);

            // Exclude skills that are already max level
            if (currentLevel >= skill.maxLevel)
                continue;

            eligible.Add(skill);
        }

        return eligible;
    }

    private void SelectSkill(SkillData selectedSkill)
    {
        if (!selectionOpen || selectedSkill == null)
            return;

        skillManager.UpgradeSkill(selectedSkill);

        Debug.Log(
            $"[SkillSelection] Selected {selectedSkill.skillName}"
        );

        skillSelectionPanel.SetActive(false);

        // Handle multiple queued level-ups
        if (pendingSelections > 0)
        {
            ShowNextSelection();
        }
        else
        {
            CloseSelection();
        }
    }

    private void CloseSelection()
    {
        if (skillSelectionPanel != null)
            skillSelectionPanel.SetActive(false);

        if (selectionOpen)
        {
            Time.timeScale = previousTimeScale;
            selectionOpen = false;
        }
    }
}
