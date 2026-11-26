using System.Collections;
using UnityEngine;

public class RoomEntryPush : MonoBehaviour
{
    public bool IsPushing { get; private set; }

    Rigidbody2D rb;

    void Awake() => rb = GetComponent<Rigidbody2D>();

    public void Push(Vector2 destination, float duration)
    {
        StopAllCoroutines();
        StartCoroutine(PushRoutine(destination, duration));
    }

    IEnumerator PushRoutine(Vector2 dest, float duration)
    {
        Debug.Log("push routine started");
        IsPushing = true;
        Vector2 start = transform.position;

        if (rb) rb.linearVelocity = Vector2.zero; 

        for (float t = 0f; t < 1f; )
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.0001f, duration);
            Vector2 p = Vector2.Lerp(start, dest, Mathf.SmoothStep(0f, 1f, t));
            // Set the position directly: MovePosition won't run when timeScale is 0.
            if (rb) rb.position = p;
            transform.position = p;
            yield return null;
        }

        if (rb) rb.linearVelocity = Vector2.zero;
        IsPushing = false;
    }
}