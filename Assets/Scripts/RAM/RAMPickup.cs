using UnityEngine;

public class RAMPickup : MonoBehaviour
{
    [SerializeField] private int ramAmount = 1;

    private bool hasCollected = false;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasCollected)
            return;

        if (!other.CompareTag("Player"))
            return;

        hasCollected = true;

        RAMManager.Instance.AddRAM(ramAmount);

        Destroy(gameObject);
    }
}