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
        if (sceneLoadDelay > 0f)
            yield return new WaitForSecondsRealtime(sceneLoadDelay);

        SceneManager.LoadScene(introSceneName);
    }
}
