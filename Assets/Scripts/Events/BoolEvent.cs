using UnityEngine;

/// <summary>An event channel that carries a bool (e.g. OnPauseChanged: true = paused).</summary>
[CreateAssetMenu(
    fileName = "NewBoolEvent",
    menuName = "Events/Bool Event"
)]
public class BoolEvent : GameEvent<bool> { }
