using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The panel under a hovered skill card. Shows the skill's playstyle as up to
/// three squares joined by "+". Undiscovered skills show a "?" instead of their icon.
/// </summary>
public class PlaystylesPanel : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        public GameObject root;
        public Image icon;
        public TMP_Text unknownText;
    }

    [SerializeField] private Slot[] slots = new Slot[3];

    [Tooltip("The + between slots. Plus i sits between slot i and slot i+1.")]
    [SerializeField] private GameObject[] pluses = new GameObject[2];

    /// <summary>
    /// Fills the squares for this skill. A skill with no playstyle set up yet
    /// shows every square as "?". Returns true if any square is showing.
    /// </summary>
    public bool Show(SkillData hoveredSkill, PlayerSkillManager skillManager)
    {
        SkillData[] playstyle =
            hoveredSkill != null ? hoveredSkill.playstyleSkills : null;

        bool hasPlaystyle = false;
        if (playstyle != null)
            foreach (SkillData s in playstyle)
                if (s != null) { hasPlaystyle = true; break; }

        int count = 0;

        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i];
            if (slot == null || slot.root == null)
                continue;

            SkillData skill =
                playstyle != null && i < playstyle.Length ? playstyle[i] : null;

            // No playstyle data yet: show all squares as unknown
            bool used = skill != null || !hasPlaystyle;
            slot.root.SetActive(used);

            if (!used)
                continue;

            count++;

            bool hasIcon = skill != null &&
                skill.skillIcon != null &&
                IsDiscovered(skill, hoveredSkill, skillManager);

            if (slot.icon != null)
            {
                slot.icon.sprite = skill != null ? skill.skillIcon : null;
                slot.icon.enabled = hasIcon;
            }

            if (slot.unknownText != null)
                slot.unknownText.gameObject.SetActive(!hasIcon);
        }

        // A + only shows when there is a used slot on both sides of it
        for (int i = 0; i < pluses.Length; i++)
        {
            if (pluses[i] == null)
                continue;

            bool left = i < slots.Length && SlotActive(i);
            bool right = i + 1 < slots.Length && SlotActive(i + 1);
            pluses[i].SetActive(left && right);
        }

        return count > 0;
    }

    private bool SlotActive(int i) =>
        slots[i] != null && slots[i].root != null && slots[i].root.activeSelf;

    // Discovered = the player already owns it, or it's the card being looked at
    private static bool IsDiscovered(
        SkillData skill,
        SkillData hoveredSkill,
        PlayerSkillManager skillManager
    )
    {
        if (skill == hoveredSkill)
            return true;

        return skillManager != null && skillManager.GetSkillLevel(skill) > 0;
    }
}
