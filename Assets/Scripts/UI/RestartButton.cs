using UnityEngine;
using UnityEngine.SceneManagement;

public class RestartButtoin : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void Restart()
    {
        // timeScale persists across scene loads, so restore it before reloading.
        Time.timeScale = 1f;
        CurrentRun.StartNew();   // fresh progress and loop count, same weapon
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
