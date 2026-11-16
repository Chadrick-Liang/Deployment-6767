using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Inspector-only way to react to a <see cref="GameEvent{T}"/>: drag in the event asset and
/// hook up the response, no code needed. Code can also call event.Register directly instead.
/// Make a concrete subclass per payload type, e.g. <see cref="RoomEventListener"/>.
/// </summary>
public abstract class GameEventListener<T> : MonoBehaviour
{
    [SerializeField] GameEvent<T> gameEvent;
    [SerializeField] UnityEvent<T> response = new UnityEvent<T>();

    void OnEnable()
    {
        if (gameEvent != null) gameEvent.Register(OnRaised);
    }

    void OnDisable()
    {
        if (gameEvent != null) gameEvent.Unregister(OnRaised);
    }

    void OnRaised(T value) => response.Invoke(value);
}
