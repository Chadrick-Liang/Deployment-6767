using System.Collections;
using UnityEngine;

/// <summary>
/// The phase 3 boss. Retracts when the fight starts and can't be hurt until phase 3, when he drops down and attacks.
/// Retracting and descending are Animator animations (triggers "Retract" and "Descend").
/// He doesn't move; his attacks are DirectorMissileAttack and DirectorLaserAttack on this object.
/// When defeated he plays the Die animation, then rises off the top of the screen and is removed.
/// </summary>
public class DirectorBoss : BossController
{
    [Header("Director")]
    [SerializeField] private string retractTrigger = "Retract";
    [SerializeField] private string descendTrigger = "Descend";
    [Tooltip("Length of the Descend animation. He can't be hurt and doesn't attack until it ends.")]
    [SerializeField, Min(0f)] private float descendTime = 2f;
    [SerializeField] private AudioClip retractSound;
    [SerializeField] private AudioClip descendSound;

    [Header("Defeat")]
    [Tooltip("Name of the death state in the Animator; he starts rising once it finishes (however long the clip is).")]
    [SerializeField] private string dieState = "Dying";
    [Tooltip("Top speed while rising off the screen after death.")]
    [SerializeField, Min(0.1f)] private float riseSpeed = 8f;
    [Tooltip("Seconds to reach top speed.")]
    [SerializeField, Min(0f)] private float riseAccelTime = 0.5f;
    [SerializeField] private AudioClip riseSound;

    public bool Descended { get; private set; }

    private bool descending;

    protected override void Start()
    {
        base.Start();
        Hide();
    }

    /// <summary>Plays the retract animation. Called by FinalBossEncounter when the fight starts.</summary>
    public void Retract()
    {
        Hide();
        PlayAnim(retractTrigger);
        PlaySfx(retractSound);
    }

    private void Hide()
    {
        Invulnerable = true;
        SetBodyColliders(false);
    }

    // Phase 3 turns the AI on: drop down first, then start the normal boss loop.
    protected override void HandleAI()
    {
        if (Descended) { base.HandleAI(); return; }
        if (descending) return;
        descending = true;
        StartCoroutine(Descend());
    }

    private IEnumerator Descend()
    {
        PlayAnim(descendTrigger);
        PlaySfx(descendSound);
        yield return new WaitForSeconds(descendTime);

        Invulnerable = false;
        SetBodyColliders(true);
        Descended = true;
    }

    // Stays where he is between attacks.
    protected override void WalkTowardPlayer(float minDistance = -1f) => Stop();

    // Defeated: play the Die animation, then rise until he's above the top of the screen, then remove him.
    protected override void RemoveAfterDeath() => StartCoroutine(RiseAway());

    private IEnumerator RiseAway()
    {
        yield return WaitForDieAnimation();

        Body.simulated = false;   // moved by hand from here
        PlaySfx(riseSound);
        Camera cam = Camera.main;
        float t = 0f;
        while (cam != null && spriteRenderer.bounds.min.y < cam.transform.position.y + cam.orthographicSize)
        {
            t += Time.deltaTime;
            float speed = riseSpeed * (riseAccelTime > 0f ? Mathf.Clamp01(t / riseAccelTime) : 1f);
            transform.position += Vector3.up * speed * Time.deltaTime;
            yield return null;
        }
        Destroy(gameObject);
    }

    // Waits for the Animator to enter the death state, then for it to play to the end.
    private IEnumerator WaitForDieAnimation()
    {
        Animator anim = GetComponentInChildren<Animator>();
        if (anim == null) yield break;

        float timeout = 0.5f;
        while (!anim.GetCurrentAnimatorStateInfo(0).IsName(dieState) && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        while (anim.GetCurrentAnimatorStateInfo(0).IsName(dieState) && anim.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
            yield return null;
    }
}
