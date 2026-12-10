
using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponAim : MonoBehaviour
{
    [Header("Weapon Presentation")]
    [SerializeField] private SpriteRenderer weaponRenderer;
    [Tooltip("Standalone offhand wrench used by the Dual Wrench skill.")]
    [SerializeField] private Transform secondaryWeaponTransform;
    [SerializeField] private SpriteRenderer secondaryWeaponRenderer;
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField, Range(0f, 1f)] private float sortingDirectionThreshold = 0.05f;

    [Tooltip("Off (default): the gun is always drawn over the player sprite. " +
             "On: the gun goes behind the body while aiming upward, as if the hands pass behind the head.")]
    [SerializeField] private bool drawBehindWhenAimingUp = false;

    [Header("Hand")]
    [Tooltip("Mirror the gun to the other side when the player faces left, so it stays in the same hand " +
             "as the animation (the Body sprite flips with flipX, which swaps which side that hand is on). " +
             "Place this Weapon object on the gun hand as seen facing RIGHT; that position is mirrored for left.")]
    [SerializeField] private bool followGunHand = true;

    private Vector2 gunHandOffset; // starting local position = gun hand position when facing right
    private float weaponSpriteOffsetY; // sprite's local Y when aiming right (puts the muzzle on the aim line)
    private Transform firePoint;       // child of the weapon sprite; mirrored with it so bullets leave the nozzle
    private float firePointOffsetY;
    private WeaponSwing weaponSwing;

    private Camera mainCamera;

    void Awake()
    {
        mainCamera = Camera.main;
        weaponSwing = GetComponent<WeaponSwing>();
        gunHandOffset = new Vector2(Mathf.Abs(transform.localPosition.x), transform.localPosition.y);

        if (weaponRenderer == null)
        {
            Transform weaponSprite = transform.Find("Weapon Sprite");
            weaponRenderer = weaponSprite != null
                ? weaponSprite.GetComponent<SpriteRenderer>()
                : GetComponentInChildren<SpriteRenderer>();
        }

        if (bodyRenderer == null)
        {
            Transform body = transform.root.Find("Body");
            if (body != null)
                bodyRenderer = body.GetComponent<SpriteRenderer>();
        }

        if (secondaryWeaponTransform == null)
            secondaryWeaponTransform = transform.root.Find("Offhand Wrench");

        if (secondaryWeaponRenderer == null && secondaryWeaponTransform != null)
            secondaryWeaponRenderer = secondaryWeaponTransform.GetComponent<SpriteRenderer>();

        if (weaponRenderer != null)
        {
            weaponSpriteOffsetY = weaponRenderer.transform.localPosition.y;
            firePoint = weaponRenderer.transform.Find("FirePoint");
            if (firePoint != null)
                firePointOffsetY = firePoint.localPosition.y;
        }

        if (weaponRenderer != null && bodyRenderer != null)
        {
            weaponRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;

            if (secondaryWeaponRenderer != null)
            {
                secondaryWeaponRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
                secondaryWeaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 2;
            }
        }
    }

    void Update()
    {
        if (weaponSwing == null)
            weaponSwing = GetComponent<WeaponSwing>();

        // Don't re-aim during a melee swing, so the mouse can't steer an attack
        // that already started.
        if (weaponSwing != null && weaponSwing.IsSwinging)
            return;

        if (!TryGetPointerWorldPosition(out Vector3 mouseWorldPosition))
            return;

        if (followGunHand)
            PlaceAtGunHand(mouseWorldPosition);

        Vector2 direction =
            mouseWorldPosition - transform.position;

        if (direction.sqrMagnitude < 0.0001f)
            return;

        float angle = Mathf.Atan2(direction.y, direction.x)
            * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        ApplySecondaryIdlePose(mouseWorldPosition, angle);

        // Flip based on the cursor's side of the body, not the aim direction from the hand.
        // The hand is off to one side, so aiming straight down could flip the gun the wrong way.
        ApplyWeaponPresentation(direction, IsCursorLeftOfBody(mouseWorldPosition));
    }

    private bool IsCursorLeftOfBody(Vector3 mouseWorldPosition)
    {
        Transform facingFrom = bodyRenderer != null ? bodyRenderer.transform : transform.parent;
        return facingFrom != null ? mouseWorldPosition.x < facingFrom.position.x : mouseWorldPosition.x < transform.position.x;
    }

    /// <summary>
    /// Direction from the given point (e.g. the player's centre) to the cursor.
    /// Use this when a hit check is made from that point, since aiming from the
    /// weapon (which sits off to the side) would tilt the swing.
    /// </summary>
    public bool TryGetPointerDirectionFrom(Vector3 from, out Vector2 direction)
    {
        direction = Vector2.zero;

        if (!TryGetPointerWorldPosition(out Vector3 mouseWorldPosition))
            return false;

        direction = mouseWorldPosition - from;
        if (direction.sqrMagnitude < 0.0001f)
            return false;

        direction.Normalize();
        return true;
    }

    public bool TryGetPointerDirection(out Vector2 direction)
    {
        direction = Vector2.zero;

        if (!TryGetPointerWorldPosition(out Vector3 mouseWorldPosition))
            return false;

        direction = mouseWorldPosition - transform.position;
        if (direction.sqrMagnitude < 0.0001f)
            return false;

        direction.Normalize();
        return true;
    }

    private bool TryGetPointerWorldPosition(out Vector3 mouseWorldPosition)
    {
        mouseWorldPosition = Vector3.zero;

        if (PauseController.BlockGameplayInput)
            return false;

        if (Mouse.current == null || mainCamera == null)
            return false;

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        mouseWorldPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(
                mousePosition.x,
                mousePosition.y,
                transform.position.z - mainCamera.transform.position.z));
        return true;
    }

    // Same facing rule as PlayerFacing (cursor left of the body = face left). Worked out here instead of
    // reading flipX so the gun and body always flip on the same frame.
    private void PlaceAtGunHand(Vector3 mouseWorldPosition)
    {
        Transform facingFrom = bodyRenderer != null ? bodyRenderer.transform : transform.parent;
        if (facingFrom == null)
            return;

        bool facingLeft = mouseWorldPosition.x < facingFrom.position.x;
        float x = facingLeft ? -gunHandOffset.x : gunHandOffset.x;
        transform.localPosition = new Vector3(x, gunHandOffset.y, transform.localPosition.z);
    }

    private void ApplySecondaryIdlePose(Vector3 mouseWorldPosition, float angle)
    {
        if (secondaryWeaponTransform == null)
            return;

        Transform facingFrom = bodyRenderer != null ? bodyRenderer.transform : transform.parent;
        if (facingFrom == null)
            return;

        bool facingLeft = mouseWorldPosition.x < facingFrom.position.x;
        float primaryX = facingLeft ? -gunHandOffset.x : gunHandOffset.x;
        Vector3 position = secondaryWeaponTransform.localPosition;
        position.x = -primaryX;
        position.y = gunHandOffset.y;
        secondaryWeaponTransform.localPosition = position;
        secondaryWeaponTransform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void ConfigureSecondaryWeapon(
        Transform weaponTransform,
        SpriteRenderer weaponSpriteRenderer)
    {
        secondaryWeaponTransform = weaponTransform;
        secondaryWeaponRenderer = weaponSpriteRenderer;

        if (secondaryWeaponRenderer != null && bodyRenderer != null)
        {
            secondaryWeaponRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
            secondaryWeaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 2;
        }
    }

    public void ApplyWeaponPresentation(Vector2 direction) => ApplyWeaponPresentation(direction, direction.x < 0f);

    /// <param name="aimingLeft">True when the player faces left (the sprite is flipped to match).</param>
    public void ApplyWeaponPresentation(Vector2 direction, bool aimingLeft)
    {
        if (weaponRenderer == null)
            return;

        // Aiming left turns the gun upside down, so flip the sprite to keep
        // the grip below the barrel.
        weaponRenderer.flipY = aimingLeft;

        if (secondaryWeaponRenderer != null)
            secondaryWeaponRenderer.flipY = aimingLeft;

        // flipY mirrors around the sprite's pivot, so mirror the sprite's Y offset
        // (and the FirePoint) too, or the nozzle drifts off the aim line.
        // Melee weapons have no offset and are skipped.
        Transform spriteTransform = weaponRenderer.transform;
        Vector3 spritePos = spriteTransform.localPosition;
        if (Mathf.Abs(weaponSpriteOffsetY) > 0.0001f &&
            Mathf.Abs(Mathf.Abs(spritePos.y) - Mathf.Abs(weaponSpriteOffsetY)) < 0.0001f)
        {
            spritePos.y = aimingLeft ? -weaponSpriteOffsetY : weaponSpriteOffsetY;
            spriteTransform.localPosition = spritePos;

            if (firePoint != null)
            {
                Vector3 fp = firePoint.localPosition;
                fp.y = aimingLeft ? -firePointOffsetY : firePointOffsetY;
                firePoint.localPosition = fp;
            }
        }

        if (bodyRenderer == null || direction.sqrMagnitude < 0.0001f)
            return;

        float verticalDirection = direction.normalized.y;

        if (drawBehindWhenAimingUp && verticalDirection > sortingDirectionThreshold)
        {
            // Hands pass behind the head when aiming up.
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder - 1;
        }
        else if (verticalDirection < -sortingDirectionThreshold)
        {
            // In front of the body when aiming down.
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;
        }
        else
        {
            // Also in front otherwise, so the order never sticks from a previous aim.
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;
        }


        if (secondaryWeaponRenderer != null)
        {
            secondaryWeaponRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
            secondaryWeaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 2;
        }
    }
}
