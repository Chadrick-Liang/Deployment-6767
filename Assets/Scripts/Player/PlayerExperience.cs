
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
    public UnityEvent<float, int> OnXPChanged = new();   // (current XP, XP needed for the next level)
    public UnityEvent<float> OnXPGained = new(); // for special attack

    public int Level { get; private set; }
    public float CurrentXP { get; private set; }
    public int XPToNextLevel { get; private set; }
    private PlayerSkillManager skillManager; // for XP multiplier skill
    private PlayerHealth playerHealth;


    void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();


        Level = Mathf.Max(1, startingLevel);
        CurrentXP = 0f;

        // Looped from a boss via "Next Stage": keep the previous stage's level and XP.
        RunState progress = CurrentRun.PlayerProgress;
        if (progress != null)
        {
            Level = Mathf.Max(1, progress.level);
            CurrentXP = Mathf.Max(0f, progress.currentXP);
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

    public void AddXP(float amount)
    {
        if (amount <= 0f)
            return;

        // Apply XP multiplier from skills if available (XP Boost).
        float multiplier = skillManager != null
            ? skillManager.XPMultiplier
            : 1f;

        float gained = amount * multiplier;
        CurrentXP += gained;
        OnXPGained.Invoke(gained);

        Debug.Log(
            $"[XP] +{amount:0.##} XP x{multiplier:0.##} = +{gained:0.##} | " +
            $"{CurrentXP:0.##}/{XPToNextLevel}"
        );

        // Allow multiple level-ups if enough XP is gained.
        // The epsilon stops float error (e.g. 19.99999 instead of 20) from leaving the bar one hair short.
        while (CurrentXP + 0.0001f >= XPToNextLevel)
        {
            CurrentXP = Mathf.Max(0f, CurrentXP - XPToNextLevel);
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
