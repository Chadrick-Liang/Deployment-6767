using UnityEngine;

public class AccessInstructions : MonoBehaviour
{
    public GameObject instructions;
    public GameObject player; 
    private bool playerInRange;  
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        instructions.SetActive(false);
    }

    // Update is called once per frame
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
