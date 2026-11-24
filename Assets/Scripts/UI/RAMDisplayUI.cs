using TMPro;
using UnityEngine;

public class RAMDisplayUI : MonoBehaviour
{
    [SerializeField] private TMP_Text ramText;

    private bool subscribed;

    private void OnEnable()
    {
        Subscribe();
    }

    private void Start()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        if (subscribed && RAMManager.Instance != null)
        {
            RAMManager.Instance.OnRAMChanged -= UpdateRAMDisplay;
        }

        subscribed = false;
    }

    private void Subscribe()
    {
        if (subscribed || RAMManager.Instance == null)
            return;

        RAMManager.Instance.OnRAMChanged += UpdateRAMDisplay;

        UpdateRAMDisplay(RAMManager.Instance.CurrentRAM);

        subscribed = true;
    }

    private void UpdateRAMDisplay(int amount)
    {
        if (ramText != null)
        {
            ramText.text = $"RAM: {amount}";
        }
    }
}