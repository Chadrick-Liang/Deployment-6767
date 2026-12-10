
using UnityEngine;
using UnityEngine.Events;

public class PlayerExperience : MonoBehaviour
{
    [Header("Level Settings")]
    [SerializeField] private int startingLevel = 1;
    [SerializeField] private int startingXPRequirement = 5;
    [SerializeField] private int xpIncreasePerLevel = 2;
    [SerializeField] private float percentageHealthIncreasePerLevel = 0.2f;


    [Header("Events")]
    public UnityEvent<int> OnLevelUp = new();
    public UnityEvent<int, int> OnXPChanged = new();
    public UnityEvent<int> OnXPGained = new(); // for special attack

    public int Level { get; private set; }
    public int CurrentXP { get; private set; }
    public int XPToNextLevel { get; private set; }
    private PlayerSkillManager skillManager; // for XP multiplier skill
    private PlayerHealth playerHealth;


    void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();


        Level = Mathf.Max(1, startingLevel);
        CurrentXP = 0;

        // Looped from a boss via "Next Stage": keep the previous stage's level and XP.
        RunState progress = CurrentRun.PlayerProgress;
        if (progress != null)
        {
            Level = Mathf.Max(1, progress.level);
            CurrentXP = Mathf.Max(0, progress.currentXP);
        }

        XPToNextLevel = Mathf.Max(1,
            startingXPRequirement +
            (Level - 1) * xpIncreasePerLevel);
        
        skillManager = GetComponent<PlayerSkillManager>();
    }

    void Start()
    {
        OnXPChanged.Invoke(CurrentXP, XPToNextLevel);
    }

    public void AddXP(int amount)
    {
        if (amount <= 0)
            return;

        // Apply XP multiplier from skills if available
        float multiplier = skillManager != null
    ? skillManager.XPMultiplier
    : 1f;

int bonusXP = Mathf.RoundToInt(amount * multiplier);

CurrentXP += bonusXP;
OnXPGained.Invoke(bonusXP);

Debug.Log(
    $"[XP Boost] Base XP: {amount} | " +
    $"Multiplier: x{multiplier:0.##} | " +
    $"Final XP: {bonusXP}"
);

        Debug.Log(
            $"[XP] +{amount} XP | " +
            $"{CurrentXP}/{XPToNextLevel}"
        );

        // Allow multiple level-ups if enough XP is gained
        while (CurrentXP >= XPToNextLevel)
        {
            CurrentXP -= XPToNextLevel;
            Level++;

            // Level-up heal: a percentage of max HP, plus the Health Boost skill's bonus.
            int levelUpHeal = (int)(playerHealth.Max * percentageHealthIncreasePerLevel); // explicit cast drops the decimal
            int healthBoostBonus = skillManager != null ? skillManager.LevelUpHealBonus : 0;
            Debug.Log($"[XP] Level-up heal: {levelUpHeal} + Health Boost {healthBoostBonus} (max HP {playerHealth.Max})");
            playerHealth.Heal(levelUpHeal + healthBoostBonus);

            XPToNextLevel = Mathf.Max(
                1,
                startingXPRequirement +
                (Level - 1) * xpIncreasePerLevel
            );

            Debug.Log($"[XP] Level Up! Level {Level}");

            OnLevelUp.Invoke(Level);
        }

        OnXPChanged.Invoke(CurrentXP, XPToNextLevel);
    }

    [ContextMenu("Test: Gain Enough XP To Level Up")]
    private void TestLevelUp()
    {
        AddXP(XPToNextLevel - CurrentXP);
    }
}
