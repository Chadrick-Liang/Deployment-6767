using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Inspector hook for the pause event: drag in the OnPauseChanged asset, then wire
/// what should happen On Paused and On Resumed (e.g. hide the minimap canvas).
/// Keep this on an object that stays active while paused, otherwise it stops listening.
/// </summary>
public class PauseEventListener : MonoBehaviour
{
    [SerializeField] private BoolEvent pauseChanged;
    [SerializeField] private UnityEvent onPaused = new UnityEvent();
    [SerializeField] private UnityEvent onResumed = new UnityEvent();

    private void OnEnable()
    {
        if (pauseChanged != null) pauseChanged.Register(OnPauseChanged);
    }

    private void OnDisable()
    {
        if (pauseChanged != null) pauseChanged.Unregister(OnPauseChanged);
    }

    private void OnPauseChanged(bool paused)
    {
        if (paused) onPaused.Invoke();
        else onResumed.Invoke();
    }
}
