using UnityEngine;
using UnityEngine.Audio;

public class RAMPickup : MonoBehaviour
{
    [SerializeField] private int ramAmount = 1;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private AudioMixerGroup audioOutput;

    private bool hasCollected = false;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasCollected)
            return;

        if (!other.CompareTag("Player"))
            return;

        hasCollected = true;

        RAMManager.Instance.AddRAM(ramAmount);
        SfxPlayer.Play(pickupSound, transform.position, audioOutput);

        Destroy(gameObject);
    }
}
