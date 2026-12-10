using UnityEngine;

public class AccessInstructions : MonoBehaviour
{
    public GameObject instructions;
    public GameObject player; 
    private bool playerInRange;
    void Start()
    {
        instructions.SetActive(false);
    }

    void Update()
    {
        if (playerInRange)
        {
            instructions.SetActive(true);
        } else
        {
            instructions.SetActive(false);
        }
        
    }

        private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerInRange = true;
        Debug.Log("Player in range");
    }

        private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerInRange = false;
        Debug.Log("Player out of range");
    }
}
