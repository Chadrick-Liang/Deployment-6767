
using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponAim : MonoBehaviour
{
    [Header("Weapon Presentation")]
    [SerializeField] private SpriteRenderer weaponRenderer;
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField, Range(0f, 1f)] private float sortingDirectionThreshold = 0.05f;

    private Camera mainCamera;

    void Awake()
    {
        mainCamera = Camera.main;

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

        if (weaponRenderer != null && bodyRenderer != null)
        {
            weaponRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;
        }
    }

    void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        Vector3 mouseWorldPosition =
            mainCamera.ScreenToWorldPoint(
                new Vector3(
                    mousePosition.x,
                    mousePosition.y,
                    transform.position.z -
                    mainCamera.transform.position.z
                )
            );

        Vector2 direction =
            mouseWorldPosition - transform.position;

        if (direction.sqrMagnitude < 0.0001f)
            return;

        float angle = Mathf.Atan2(direction.y, direction.x)
            * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        ApplyWeaponPresentation(direction);
    }

    private void ApplyWeaponPresentation(Vector2 direction)
    {
        if (weaponRenderer == null)
            return;

        // Rotating past 90 degrees turns the gun upside down. Flip only the
        // weapon sprite so its grip remains below the barrel when aiming left.
        weaponRenderer.flipY = direction.x < 0f;

        if (bodyRenderer == null || direction.sqrMagnitude < 0.0001f)
            return;

        float verticalDirection = direction.normalized.y;

        if (verticalDirection > sortingDirectionThreshold)
        {
            // The character's hands pass behind their head while aiming upward.
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder - 1;
        }
        else if (verticalDirection < -sortingDirectionThreshold)
        {
            // Downward aiming keeps the weapon visibly in front of the body.
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;
        }
        else
        {
            // Keep horizontal aiming deterministic instead of retaining the
            // sorting order from the player's previous aim direction.
            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;
        }
    }
}
