using UnityEngine;

public class MeleeMob : MobBase
{
    [Header("Melee")]
    [SerializeField] private float attackRange = 0.8f;
    [SerializeField] private float attackCooldown = 2f;
    [Tooltip("Safety net: the mob unlocks after this long even if the OnAttackEnd animation event is missing.")]
    [SerializeField] private float maxAttackTime = 1.5f;

    [Header("Swing Hitbox")]
    [Tooltip("Empty child object the swing rotates around. Moved to the body's center automatically.")]
    [SerializeField] private Transform hitboxPivot;

    private float nextAttackTime;
    private Animator anim;
    private SpriteRenderer sr;
    private GameObject hitboxObject;

    private bool attacking;
    private float attackEndTime;
    private bool facingLeft;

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
            if (Time.time >= attackEndTime) EndAttack();
            return;
        }

        Vector2 toPlayer = player.position - transform.position;
        bool moving = toPlayer.magnitude > attackRange;

        if (Mathf.Abs(toPlayer.x) > 0.01f)
            facingLeft = toPlayer.x < 0;
        ApplyFacing();

        if (anim != null) anim.SetBool("IsMoving", moving);
        SetMoveLoop(moving);

        if (moving)
        {
            rb.MovePosition(rb.position + toPlayer.normalized * moveSpeed * Time.fixedDeltaTime);
        }
        else if (Time.time >= nextAttackTime && anim != null)
        {
            attacking = true;
            attackEndTime = Time.time + maxAttackTime;
            nextAttackTime = Time.time + attackCooldown;

            anim.SetBool("IsMoving", false);
            anim.SetTrigger("Attack");
            SetMoveLoop(false);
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
