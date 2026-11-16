using System;
using UnityEngine;

/// <summary>
/// ScriptableObject event channel: an event that lives in the Project as an asset.
/// Whoever has a reference to the asset can <see cref="Raise"/> it or listen to it, so the
/// raiser and the listeners never need to know about each other.
///
/// Use it for game-wide moments (room cleared, boss defeated). For things inside one room,
/// use direct references instead (see <see cref="RoomController"/>).
///
/// Generic types can't be assets, so make a small concrete subclass per payload type,
/// e.g. <see cref="RoomEvent"/>.
/// </summary>
public abstract class GameEvent<T> : ScriptableObject
{
    [TextArea, Tooltip("What raises this and who should listen. For humans only.")]
    [SerializeField] string description;

    [Tooltip("Log every Raise to the Console.")]
    [SerializeField] bool logRaises;

    event Action<T> listeners;

    public void Raise(T value)
    {
        if (logRaises) Debug.Log($"[Event] {name} raised: {value}", this);
        listeners?.Invoke(value);
    }

    /// <summary>Subscribe in OnEnable and always unsubscribe in OnDisable: the asset outlives scenes.</summary>
    public void Register(Action<T> listener) => listeners += listener;
    public void Unregister(Action<T> listener) => listeners -= listener;
}
