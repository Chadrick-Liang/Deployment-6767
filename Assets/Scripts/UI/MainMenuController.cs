using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button playButton;
    [SerializeField] private string introSceneName = "IntroCutscene";
    [SerializeField, Min(0f)] private float sceneLoadDelay = 0.08f;

    private bool isStarting;

    // The click beep's main hit is in its first ~quarter second; the rest is tail that the fade covers.
    private const float MinClickTime = 0.25f;

    private void Awake()
    {
        Time.timeScale = 1f;

        if (playButton != null)
            playButton.onClick.AddListener(Play);
    }

    private void Start()
    {
        if (playButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
    }

    private void OnDestroy()
    {
        if (playButton != null)
            playButton.onClick.RemoveListener(Play);
    }

    public void Play()
    {
        if (isStarting)
            return;

        isStarting = true;

        if (playButton != null)
            playButton.interactable = false;

        StartCoroutine(LoadIntro());
    }

    private IEnumerator LoadIntro()
    {
        // Let the button click be heard before the audio fades out for the scene change.
        float delay = Mathf.Max(sceneLoadDelay, MinClickTime);
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        SceneTransition.Load(introSceneName);
    }
}
