using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class QuitButton : MonoBehaviour
{
    [Tooltip("Seconds to wait before quitting so the button click sound is heard.")]
    [SerializeField, Min(0f)] private float quitDelay = 0.3f;

    private bool quitting;

    public void Quit()
    {
        if (quitting) return;
        quitting = true;
        StartCoroutine(QuitAfterClick());
    }

    private IEnumerator QuitAfterClick()
    {
        if (quitDelay > 0f)
            yield return new WaitForSecondsRealtime(quitDelay);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
