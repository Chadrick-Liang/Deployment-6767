using UnityEngine;
public class ExploderMob : MobBase
{
    [Header("Explosion")]
    [SerializeField] private float triggerRange = 0.8f;
    [SerializeField, Min(0.01f)] private float explosionSize = 1f;
    private float fuseTime = 1.2f; // fallback incase onFuseEnd has issue
    [SerializeField] private bool explodeWhenKilled = false;
    [SerializeField] private Explosion explosionPrefab;

    [Header("Exploder Audio")]
    [Tooltip("Loop while the fuse burns (beeping / hiss). Its pitch rises as the fuse runs out. The blast sound is on the Explosion prefab.")]
    [SerializeField] private AudioClip fuseLoopSound;
    [SerializeField, Min(0.1f)] private float fuseEndPitch = 2f;
    private AudioSource fuseLoop;

    private Animator anim;
    private SpriteRenderer sr;

    private bool fuseLit;
    private bool exploded;
    private float explodeAt;
    private float fuseRemaining;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
{
    if (IsStunned)
        return;

    if (fuseLit && !exploded)
    {
        fuseRemaining -= Time.deltaTime;

        if (fuseLoop != null)
        {
            float progress = 1f - Mathf.Clamp01(fuseRemaining / fuseTime);
            fuseLoop.pitch = Mathf.Lerp(1f, fuseEndPitch, progress);
        }

        if (fuseRemaining <= 0f)
            Explode();
    }
}

    protected override void HandleAI()
    {
        if (fuseLit) return;   // standing still while the fuse burns

        Vector2 toPlayer = PlayerCenter() - BodyCenter();
        Face(toPlayer.x);

        if (toPlayer.magnitude <= triggerRange)
        {
            LightFuse();
            return;
        }

        SetMoving(true);
        rb.MovePosition(rb.position + toPlayer.normalized * moveSpeed * Time.fixedDeltaTime);
    }

    private void LightFuse()
    {
        if (fuseLit) return;

        fuseLit = true;
        fuseRemaining = fuseTime;
        rb.linearVelocity = Vector2.zero;

        SetMoving(false);
        if (anim != null) anim.SetTrigger("Explode");
        fuseLoop = StartLoopSfx(fuseLoopSound);
    }

    public void OnFuseEnd()
    {
        if (fuseLit && !exploded && !IsStunned)
            Explode();
    }

    private void Explode()
    {
        if (exploded) return;
        exploded = true;
        StopLoopSfx(ref fuseLoop);

        // The explosion prefab handles the blast
        if (explosionPrefab != null)
            Explosion.Spawn(explosionPrefab, BodyCenter(), damage, explosionSize);
        else
            Debug.LogWarning($"{name}: no Explosion prefab assigned, so the blast deals no damage.");

        // Blowing up counts as dying
        if (!isDead) Die();

        Destroy(gameObject);
    }

    protected override void OnDeath()
    {
        if (exploded) return;

        if (explodeWhenKilled)
        {
            LightFuse();
            return;
        }

        base.OnDeath();   // regular death animation
    }

    private void SetMoving(bool moving)
    {
        if (anim != null) anim.SetBool("IsMoving", moving);
        SetMoveLoop(moving);
    }

    private void Face(float xDir)
    {
        if (sr != null && Mathf.Abs(xDir) > 0.01f) sr.flipX = xDir < 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = BodyCenter();

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(center, triggerRange);

        // Blast radius of the assigned explosion prefab at this mob's explosionSize.
        if (explosionPrefab != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(center, explosionPrefab.WorldRadiusAtSize(explosionSize));
        }
    }

    // for getting stunned skill
    protected override void OnStunStarted()
{
    SetMoving(false);
}

protected override void OnStunEnded()
{
    // AI will resume automatically through MobBase.FixedUpdate().
}

    protected override void OnKnockbackStarted()
{
    SetMoving(false);
}

}
