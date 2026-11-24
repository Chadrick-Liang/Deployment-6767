using UnityEngine;
using UnityEngine.Events;

public class SpecialAttackCharge : MonoBehaviour // number of XP gained and charge (currently 10) for one charge
{
    [Header("Charge Settings")]
    [SerializeField, Min(1)]
    private int requiredCharge = 10;

    private int currentCharge;

    [Header("Events")]
    public UnityEvent<int, int> OnChargeChanged = new();

    public int CurrentCharge => currentCharge;
    public int RequiredCharge => requiredCharge;

    public bool IsReady => currentCharge >= requiredCharge;

    private PlayerExperience playerExperience;

    private void Awake()
    {
        playerExperience = GetComponent<PlayerExperience>();

        if (playerExperience == null)
        {
            Debug.LogError(
                "[SpecialAttackCharge] PlayerExperience not found!"
            );
        }
    }

    private void OnEnable()
    {
        if (playerExperience != null)
        {
            playerExperience.OnXPGained.AddListener(AddCharge);
        }
    }

    private void OnDisable()
    {
        if (playerExperience != null)
        {
            playerExperience.OnXPGained.RemoveListener(AddCharge);
        }
    }

    private void Start()
    {
        OnChargeChanged.Invoke(currentCharge, requiredCharge);
    }

    private void AddCharge(int amount)
    {
        if (amount <= 0)
            return;

        currentCharge += amount;

        Debug.Log(
            $"[Special Charge] +{amount} | " +
            $"{currentCharge}/{requiredCharge}"
        );

        OnChargeChanged.Invoke(currentCharge, requiredCharge);
    }

    public bool TryConsumeCharge()
    {
        if (!IsReady)
            return false;

        currentCharge -= requiredCharge;

        Debug.Log(
            $"[Special Charge] Used! " +
            $"{currentCharge}/{requiredCharge} remaining."
        );

        OnChargeChanged.Invoke(currentCharge, requiredCharge);

        return true;
    }
}
