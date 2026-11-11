
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SkillChoiceButton : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Button button;
    [SerializeField] private Image skillIcon;
    [SerializeField] private TMP_Text skillName;
    [SerializeField] private TMP_Text skillDescription;
    [SerializeField] private TMP_Text skillLevel;

    private SkillData assignedSkill;
    private Action<SkillData> onSelected;

    private void Awake()
    {
        if (button == null)
            button = GetComponent<Button>();

        button.onClick.AddListener(HandleClick);
    }

    public void Setup(
        SkillData skill,
        int currentLevel,
        Action<SkillData> selectionCallback
    )
    {
        assignedSkill = skill;
        onSelected = selectionCallback;

        skillName.text = skill.skillName;
        skillDescription.text = skill.description;

        skillIcon.sprite = skill.skillIcon;
        skillIcon.enabled = skill.skillIcon != null;

        int nextLevel = currentLevel + 1;

        skillLevel.text = currentLevel == 0
            ? "NEW SKILL"
            : $"LEVEL {currentLevel} → {nextLevel}";

        button.interactable = true;
    }

    private void HandleClick()
    {
        if (assignedSkill == null)
            return;

        button.interactable = false;
        onSelected?.Invoke(assignedSkill);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
    }
}
