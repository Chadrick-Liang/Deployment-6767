using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws an unlit glow sprite on top of a sprite whenever it shows a frame that has a glow version
/// (matched by sprite name, e.g. Boss_Slash_2 -> the Boss_Slash_2 sprite in the glow sheet).
/// Used for Boss 1's slash arcs so they glow and bloom regardless of the room lighting.
/// </summary>
public class SpriteGlowOverlay : MonoBehaviour
{
    [Tooltip("The animated sprite to follow. Found on this object if empty.")]
    [SerializeField] private SpriteRenderer source;
    [Tooltip("Glow frames, named like the source frames they belong to.")]
    [SerializeField] private Sprite[] glowSprites;
    [Tooltip("Unlit sprite material (Sprite-Unlit-Default).")]
    [SerializeField] private Material glowMaterial;
    [SerializeField] private Color tint = Color.white;
    [SerializeField] private int sortingOffset = 1;

    private readonly Dictionary<string, Sprite> lookup = new Dictionary<string, Sprite>();
    private SpriteRenderer overlay;
    private Sprite lastSource;

    private void Awake()
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
        if (glowSprites != null)
            foreach (Sprite s in glowSprites)
                if (s != null) lookup[s.name] = s;

        var go = new GameObject("GlowOverlay");
        go.transform.SetParent(source.transform, false);
        overlay = go.AddComponent<SpriteRenderer>();
        overlay.sharedMaterial = glowMaterial != null ? glowMaterial : Telegraph.UnlitMaterial;
        overlay.color = tint;
        overlay.enabled = false;
    }

    private void LateUpdate()
    {
        if (source == null) return;
        Sprite s = source.sprite;
        if (s != lastSource)
        {
            lastSource = s;
            Sprite glow = null;
            if (s != null) lookup.TryGetValue(s.name, out glow);
            overlay.sprite = glow;
        }
        overlay.enabled = source.enabled && overlay.sprite != null;
        overlay.flipX = source.flipX;
        overlay.flipY = source.flipY;
        overlay.sortingLayerID = source.sortingLayerID;
        overlay.sortingOrder = source.sortingOrder + sortingOffset;
    }
}
