using UnityEngine;

public class BossRAMDrop : MonoBehaviour
{
    [SerializeField] private GameObject ramPrefab;
    [SerializeField] private int ramDropCount = 3;

    [Header("Landing")]
    [SerializeField] private float landingY = -4f;

    public void DropRAM()
    {
        for (int i = 0; i < ramDropCount; i++)
        {
            GameObject ram = Instantiate(
                ramPrefab,
                transform.position,
                Quaternion.identity
            );

            RAMSpawn animation =
                ram.GetComponent<RAMSpawn>();

            Vector2 direction = new Vector2(
                Random.Range(-1f, 1f),
                Random.Range(0.5f, 1.5f)
            ).normalized;

            animation.Launch(direction, landingY);
        }
    }
}