using UnityEngine;

[RequireComponent(typeof(UnityEngine.UI.Image))]
public sealed class MainMenuBackgroundAnimator : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 9.09f;

    private UnityEngine.UI.Image targetImage;
    private float elapsed;
    private int frameIndex;

    private void Awake()
    {
        targetImage = GetComponent<UnityEngine.UI.Image>();
    }

    private void OnEnable()
    {
        elapsed = 0f;
        frameIndex = 0;

        if (targetImage != null && frames is { Length: > 0 })
            targetImage.sprite = frames[0];
    }

    private void Update()
    {
        if (targetImage == null || frames == null || frames.Length < 2)
            return;

        elapsed += Time.unscaledDeltaTime;
        float frameDuration = 1f / framesPerSecond;

        while (elapsed >= frameDuration)
        {
            elapsed -= frameDuration;
            frameIndex = (frameIndex + 1) % frames.Length;
            targetImage.sprite = frames[frameIndex];
        }
    }
}
