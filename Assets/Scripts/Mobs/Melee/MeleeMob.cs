using UnityEngine;

public class MeleeMob : MobBase
{
    [Header("Melee")]
    [SerializeField] private float attackRange = 0.8f;
    [SerializeField] private float attackCooldown = 2f;
    [Tooltip("How far above/below the player the mob can be and still swing (the swing only hits left/right).")]
    [SerializeField] private float verticalTolerance = 0.35f;
    [Tooltip("Safety net: the mob unlocks after this long even if the OnAttackEnd animation event is missing.")]
    [SerializeField] private float maxAttackTime = 1.5f;

    [Header("Swing Hitbox")]
    [Tooltip("Empty child object the swing rotates around. Moved to the body's center automatically.")]
    [SerializeField] private Transform hitboxPivot;

    [Header("Melee Audio")]
    [Tooltip("Played as the arm swings (like the other mobs' attack sounds).")]
    [SerializeField] private AudioClip attackSound;
    [Tooltip("Seconds into the Attack animation before the swing sound plays (the arm swings at 0.25s).")]
    [SerializeField, Min(0f)] private float attackSoundDelay = 0.25f;

    private float nextAttackTime;
    private Animator anim;
    private SpriteRenderer sr;
    private GameObject hitboxObject;

    private bool attacking;
    private float attackEndTime;
    private bool facingLeft;
    private float attackSoundTime;
    private bool attackSoundPending;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        if (hitboxPivot != null)
        {
            MeleeHitbox hitbox = hitboxPivot.GetComponentInChildren<MeleeHitbox>(true);
            if (hitbox != null)
            {
                hitbox.Init(damage, transform);
                hitboxObject = hitbox.gameObject;
            }
        }
    }

    // The Attack clip switches the arm hitbox on and off. Make sure it can never stay on
    // outside an attack (e.g. if the swing was cut short).
    private void LateUpdate()
    {
        if (!attacking && hitboxObject != null && hitboxObject.activeSelf)
            hitboxObject.SetActive(false);
    }

    protected override void HandleAI()
    {
        if (attacking)
        {
            // Only reached while the swing is still going, so a stun / knockback cancels the sound too.
            if (attackSoundPending && Time.time >= attackSoundTime)
            {
                attackSoundPending = false;
                PlaySfx(attackSound);
            }

            if (Time.time >= attackEndTime) EndAttack();
            return;
        }

        Vector2 toPlayer = player.position - transform.position;

        // The swing only reaches left/right, so line up beside the player (same height,
        // on whichever side the mob is already on) instead of walking straight at them.
        float side = toPlayer.x > 0f ? -1f : 1f;
        Vector2 standSpot = (Vector2)player.position + new Vector2(side * attackRange * 0.7f, 0f);
        Vector2 toSpot = standSpot - rb.position;

        bool inSwingZone = Mathf.Abs(toPlayer.x) <= attackRange && Mathf.Abs(toPlayer.y) <= verticalTolerance;
        bool moving = !inSwingZone;

        if (Mathf.Abs(toPlayer.x) > 0.01f)
            facingLeft = toPlayer.x < 0;
        ApplyFacing();

        if (anim != null) anim.SetBool("IsMoving", moving);
        SetMoveLoop(moving);

        if (moving)
        {
            Vector2 step = Vector2.ClampMagnitude(toSpot, moveSpeed * Time.fixedDeltaTime);
            rb.MovePosition(rb.position + step);
        }
        else if (Time.time >= nextAttackTime && anim != null)
        {
            attacking = true;
            attackEndTime = Time.time + maxAttackTime;
            nextAttackTime = Time.time + attackCooldown;

            anim.SetBool("IsMoving", false);
            anim.SetTrigger("Attack");
            SetMoveLoop(false);

            attackSoundPending = attackSound != null;
            attackSoundTime = Time.time + attackSoundDelay;
        }
    }

    private void ApplyFacing()
    {
        if (sr != null) sr.flipX = facingLeft;

        if (hitboxPivot != null)
            hitboxPivot.localScale = new Vector3(facingLeft ? -1f : 1f, 1f, 1f);
    }

    public void OnAttackEnd()
    {
        EndAttack();
    }

    private void EndAttack()
    {
        attacking = false;
        attackSoundPending = false;
        if (hitboxObject != null) hitboxObject.SetActive(false);
    }

    // Being stunned or knocked back interrupts the swing: without this the Attack animation
    // kept playing (and the hitbox kept sweeping) while the mob was stunned / sliding back.
    private void CancelSwing()
    {
        if (!attacking) return;

        EndAttack();
        if (anim != null)
        {
            anim.ResetTrigger("Attack");
            anim.Play("Idle", 0, 0f);
        }
    }

    protected override void OnStunStarted() => CancelSwing();
    protected override void OnKnockbackStarted() => CancelSwing();
}
