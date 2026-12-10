using UnityEngine;
using UnityEngine.SceneManagement;

public class RestartButtoin : MonoBehaviour
{
    void Start()
    {
        
    }

    void Update()
    {
        
    }

    public void Restart()
    {
        // SceneTransition restores timeScale when the audio fade ends, so the game stays frozen until then.
        CurrentRun.StartNew();   // fresh progress, same weapon (the loop count is kept)
        SceneTransition.Load(SceneManager.GetActiveScene().buildIndex);
    }
}
