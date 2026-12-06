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
        // SceneTransition restores timeScale when the audio fade ends, so the game stays frozen until then.
        CurrentRun.StartNew();   // fresh progress and loop count, same weapon
        SceneTransition.Load(SceneManager.GetActiveScene().buildIndex);
    }
}
