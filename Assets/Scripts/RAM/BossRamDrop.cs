using UnityEngine;

public class BossRamDrop : MonoBehaviour
{
    [SerializeField] private GameObject ramPrefab;
    [SerializeField] private int ramDropCount = 3;

    [Header("Landing")]
    [SerializeField] private float landingOffset = 1f;

    public void DropRAM(Vector2 origin)
    {
        float landingY = origin.y - landingOffset;

        for (int i = 0; i < ramDropCount; i++)
        {
            GameObject ram = Instantiate(ramPrefab, origin, Quaternion.identity);

            RAMSpawn spawn = ram.GetComponent<RAMSpawn>();
            if (spawn == null)
            {
                Debug.LogError("[BossRamDrop] ramPrefab has no RAMSpawn component!");
                continue;
            }

            Vector2 direction = new Vector2(
                Random.Range(-1f, 1f),
                Random.Range(0.5f, 1.5f)
            ).normalized;

            spawn.Launch(direction, landingY);
        }
    }
}