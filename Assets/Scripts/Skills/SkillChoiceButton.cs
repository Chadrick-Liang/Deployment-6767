
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SkillChoiceButton : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler
{
    [Header("UI References")]
    [SerializeField] private Button button;
    [SerializeField] private Image skillIcon;
    [SerializeField] private TMP_Text skillName;
    [SerializeField] private TMP_Text skillDescription;
    [SerializeField] private TMP_Text skillLevel;

    [Header("Upgrade Styling")]
    [Tooltip("Card background Image. Defaults to the Image on this object.")]
    [SerializeField] private Image cardImage;
    [Tooltip("Card sprite used when an already-owned skill is being upgraded.")]
    [SerializeField] private Sprite upgradeCardSprite;
    [Tooltip("Level text colour used when an already-owned skill is being upgraded.")]
    [SerializeField] private Color upgradeLevelColor = Color.red;

    [Header("Hover")]
    [Tooltip("Scale of the card while hovered.")]
    [SerializeField, Min(1f)] private float hoverScale = 1.08f;
    [Tooltip("How quickly the card grows/shrinks (higher = snappier).")]
    [SerializeField, Min(0.1f)] private float scaleSpeed = 14f;
    [Tooltip("Soft glow drawn around the card while hovered.")]
    [SerializeField] private Image glowImage;
    [SerializeField] private Color glowColor = new Color(0.909f, 0.945f, 0.357f, 0.9f);
    [Tooltip("How quickly the glow fades in/out (higher = snappier).")]
    [SerializeField, Min(0.1f)] private float glowFadeSpeed = 12f;

    [Header("Selection Shimmer")]
    [Tooltip("Masks the shimmer to the card's shape. Its sprite follows the card sprite.")]
    [SerializeField] private Image shimmerMask;
    [Tooltip("The diagonal streak that sweeps across the card.")]
    [SerializeField] private RectTransform shimmer;
    [SerializeField, Min(0.05f)] private float shimmerDuration = 0.45f;
    [Tooltip("Small pause after the shimmer before the panel closes.")]
    [SerializeField, Min(0f)] private float postShimmerHold = 0.08f;

    [Header("Audio")]
    [Tooltip("AudioSource routed to the UI mixer group.")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip hoverSound;
    [SerializeField] private AudioClip clickSound;

    private Sprite defaultCardSprite;
    private Color defaultLevelColor;

    private SkillData assignedSkill;
    private Action<SkillChoiceButton> onSelected;

    private bool hovered;
    private bool selecting;
    private float glowAlpha;
    private Image shimmerImage;

    public SkillData AssignedSkill => assignedSkill;

    /// <summary>True while the card is hovered (and clickable) or playing its selection effect.</summary>
    public bool IsHighlighted =>
        selecting || (hovered && button != null && button.interactable);

    private void Awake()
    {
        if (button == null)
            button = GetComponent<Button>();

        button.onClick.AddListener(HandleClick);

        if (cardImage == null)
            cardImage = GetComponent<Image>();

        // Remember the "new skill" look so cards can switch back between level-ups
        if (cardImage != null)
            defaultCardSprite = cardImage.sprite;

        if (skillLevel != null)
            defaultLevelColor = skillLevel.color;

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (shimmer != null)
            shimmerImage = shimmer.GetComponent<Image>();

        ResetVisuals();
    }

    private void OnDisable()
    {
        // Pointer-exit doesn't fire when the panel is hidden, so reset here
        ResetVisuals();
    }

    public void Setup(
        SkillData skill,
        int currentLevel,
        Action<SkillChoiceButton> selectionCallback
    )
    {
        assignedSkill = skill;
        onSelected = selectionCallback;
        selecting = false;

        skillName.text = skill.skillName;
        skillDescription.text = skill.description;

        skillIcon.sprite = skill.skillIcon;
        skillIcon.enabled = skill.skillIcon != null;

        int nextLevel = currentLevel + 1;

        skillLevel.text = currentLevel == 0
            ? "NEW SKILL"
            : $"LEVEL {currentLevel} → {nextLevel}";

        bool isUpgrade = currentLevel > 0;

        if (cardImage != null)
        {
            cardImage.sprite = isUpgrade && upgradeCardSprite != null
                ? upgradeCardSprite
                : defaultCardSprite;
        }

        // Keep the shimmer clipped to whichever card sprite is showing
        if (shimmerMask != null && cardImage != null)
            shimmerMask.sprite = cardImage.sprite;

        skillLevel.color = isUpgrade ? upgradeLevelColor : defaultLevelColor;

        button.interactable = true;
    }

    private void Update()
    {
        // Unscaled time: the game is frozen (timeScale 0) while this panel is open
        float dt = Time.unscaledDeltaTime;

        bool active = IsHighlighted;

        float targetScale = active ? hoverScale : 1f;
        float s = Mathf.Lerp(
            transform.localScale.x,
            targetScale,
            1f - Mathf.Exp(-scaleSpeed * dt)
        );
        transform.localScale = new Vector3(s, s, 1f);

        float targetGlow = active ? 1f : 0f;
        glowAlpha = Mathf.Lerp(
            glowAlpha,
            targetGlow,
            1f - Mathf.Exp(-glowFadeSpeed * dt)
        );
        ApplyGlow();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;

        if (!selecting && button != null && button.interactable)
            PlaySound(hoverSound);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
    }

    private void HandleClick()
    {
        if (assignedSkill == null || selecting)
            return;

        selecting = true;
        PlaySound(clickSound);
        onSelected?.Invoke(this);
    }

    /// <summary>
    /// Sweeps the shimmer diagonally across the card. Runs on unscaled time.
    /// SkillSelectionUI waits for this before closing the panel.
    /// </summary>
    public IEnumerator PlaySelectEffect()
    {
        if (shimmer != null && shimmerMask != null)
        {
            RectTransform maskRect = shimmerMask.rectTransform;
            float travel = maskRect.rect.width * 0.5f + shimmer.rect.width * 1.5f;

            if (shimmerImage != null)
                shimmerImage.enabled = true;

            float t = 0f;
            while (t < shimmerDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / shimmerDuration);
                // Ease in-out so it whips across the middle of the card
                float e = p * p * (3f - 2f * p);
                shimmer.anchoredPosition = new Vector2(
                    Mathf.Lerp(-travel, travel, e),
                    0f
                );
                yield return null;
            }

            if (shimmerImage != null)
                shimmerImage.enabled = false;
        }

        if (postShimmerHold > 0f)
            yield return new WaitForSecondsRealtime(postShimmerHold);
    }

    private void ResetVisuals()
    {
        hovered = false;
        selecting = false;
        glowAlpha = 0f;
        transform.localScale = Vector3.one;
        ApplyGlow();

        if (shimmerImage != null)
            shimmerImage.enabled = false;
    }

    private void ApplyGlow()
    {
        if (glowImage == null)
            return;

        Color c = glowColor;
        c.a *= glowAlpha;
        glowImage.color = c;
        glowImage.enabled = glowAlpha > 0.001f;
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
    }
}
