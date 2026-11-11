
using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class SkillTestUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerSkillManager skillManager;
    [SerializeField] private SkillData[] skills;

    [Header("UI")]
    [SerializeField] private TMP_Dropdown skillDropdown;
    [SerializeField] private TMP_Text levelText;

    private SkillData selectedSkill;

    void Start()
    {
        if (skillManager == null ||
            skillDropdown == null ||
            skills == null)
            return;

        skillDropdown.ClearOptions();

        List<string> options = new List<string>();

        foreach (SkillData skill in skills)
        {
            options.Add(
                skill != null ? skill.skillName : "Missing Skill"
            );
        }

        skillDropdown.AddOptions(options);

        if (skills.Length > 0)
        {
            skillDropdown.SetValueWithoutNotify(0);
            SelectSkill(0);
        }
    }

    public void SelectSkill(int index)
    {
        if (skills == null ||
            index < 0 ||
            index >= skills.Length)
            return;

        selectedSkill = skills[index];
        UpdateLevelText();
    }

    public void DisableSkill()
    {
        SetLevel(0);
    }

    public void SetLevel1()
    {
        SetLevel(1);
    }

    public void SetLevel2()
    {
        SetLevel(2);
    }

    public void SetLevel3()
    {
        SetLevel(3);
    }

    private void SetLevel(int level)
    {
        if (skillManager == null || selectedSkill == null)
            return;

        skillManager.SetSkillLevel(selectedSkill, level);

        UpdateLevelText();
    }

    private void UpdateLevelText()
    {
        if (selectedSkill == null ||
            skillManager == null ||
            levelText == null)
            return;

        int level =
            skillManager.GetSkillLevel(selectedSkill);

        levelText.text = level == 0
            ? $"{selectedSkill.skillName}: OFF"
            : $"{selectedSkill.skillName}: Level {level}";
    }
}
