using UnityEngine;

public class MeleeMob : MobBase
{
    public AudioSource audioSource;
    [Header("Melee")]
    [SerializeField] private float attackRange = 0.8f;
    [SerializeField] private float attackCooldown = 2f;
    [Tooltip("Safety net: the mob unlocks after this long even if the OnAttackEnd animation event is missing.")]
    [SerializeField] private float maxAttackTime = 1.5f;

    [Header("Melee Audio")]
    [Tooltip("Plays when the attack starts (wind-up).")]
    [SerializeField] private AudioClip attackSound;
    [Tooltip("Optional. Played by a 'PlaySwingSound' animation event on the swing frame.")]
    [SerializeField] private AudioClip swingSound;

    [Header("Swing Hitbox")]
    [Tooltip("Empty child object the swing rotates around. Moved to the body's center automatically.")]
    [SerializeField] private Transform hitboxPivot;

    private float nextAttackTime;
    private Animator anim;
    private SpriteRenderer sr;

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
            hitbox.Init(damage, transform);
        }
    }

    protected override void HandleAI()
    {
        if (attacking)
        {
            if (Time.time >= attackEndTime) attacking = false;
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
            PlaySfx(attackSound);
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
        attacking = false;
    }

    /// <summary>Animation event: put it on the swing frame of the attack clip.</summary>
    public void PlaySwingSound()
    {
        PlaySfx(swingSound);
    }    
}
