using System;
using System.Collections.Generic;
using UnityEngine;

public class BossRamDrop : MonoBehaviour
{
    public static event Action<BossController, RAMSpawn[]> RAMDropped;

    [SerializeField] private GameObject ramPrefab;
    [SerializeField] private int ramDropCount = 3;

    [Header("Landing")]
    [SerializeField] private float landingOffset = 1f;

    public void DropRAM(Vector2 origin)
    {
        float landingY = origin.y - landingOffset;
        var drops = new List<RAMSpawn>(ramDropCount);

        for (int i = 0; i < ramDropCount; i++)
        {
            GameObject ram = Instantiate(ramPrefab, origin, Quaternion.identity);

            RAMSpawn spawn = ram.GetComponent<RAMSpawn>();
            if (spawn == null)
            {
                Debug.LogError("[BossRamDrop] ramPrefab has no RAMSpawn component!");
                continue;
            }

            drops.Add(spawn);

            Vector2 direction = new Vector2(
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(0.5f, 1.5f)
            ).normalized;

            spawn.Launch(direction, landingY);
        }

        RAMDropped?.Invoke(GetComponent<BossController>(), drops.ToArray());
    }
}
