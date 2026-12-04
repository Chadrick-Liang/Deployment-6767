using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gives the hands' arm pieces a material finish, like the Defense Boost plate on the HUD:
/// each listed sprite gets an unlit overlay copy drawn with a Metal FX material (Custom/Sprite Metal FX:
/// chrome sheen + a shine sweeping along the arm + optional prism rainbow), plus the same neon outline the
/// player uses for special attacks (SpriteOutlineGlow), kept in flame mode with this hand's palette.
/// The overlay follows animated sprites and flips. Put it on the hand root and list the arm's sprites.
/// </summary>
public class ArmMetalFinish : MonoBehaviour
{
    [Tooltip("The arm's sprites (upper arm, elbow, forearm, wrist, hand). Not the attack effects.")]
    [SerializeField] private SpriteRenderer[] pieces = new SpriteRenderer[0];
    [Tooltip("Material using Custom/Sprite Metal FX (e.g. LightHand_Metal / VoidHand_Metal).")]
    [SerializeField] private Material metalMaterial;

    [Header("Outline (special-attack style)")]
    [SerializeField] private bool outline = true;
    [Tooltip("Solid-colour unlit material (Assets/Materials/SpriteGlowOutline.mat).")]
    [SerializeField] private Material outlineMaterial;
    [SerializeField] private Color outlineColor = new Color(0.9f, 0.95f, 1f, 0.8f);
    [SerializeField] private Color[] outlinePalette =
    {
        new Color(1f, 0.35f, 0.35f, 1f), new Color(1f, 0.75f, 0.3f, 1f), new Color(1f, 1f, 0.45f, 1f),
        new Color(0.45f, 1f, 0.55f, 1f), new Color(0.4f, 0.9f, 1f, 1f), new Color(0.5f, 0.55f, 1f, 1f), new Color(0.85f, 0.5f, 1f, 1f),
    };
    [Range(0.5f, 4f)] [SerializeField] private float outlinePixels = 1f;
    [Range(0f, 1f)] [SerializeField] private float outlineAlpha = 0.85f;
    [Tooltip("How much the outline copies sway (sprite pixels).")]
    [SerializeField] private float outlineSway = 0.5f;

    private readonly List<SpriteRenderer> overlays = new List<SpriteRenderer>();

    private void Start()
    {
        foreach (SpriteRenderer src in pieces)
        {
            if (src == null) continue;
            if (metalMaterial != null)
            {
                var go = new GameObject(src.name + " Metal");
                go.layer = src.gameObject.layer;
                go.transform.SetParent(src.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, -0.001f);   // just in front of its piece (same sorting order)
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sharedMaterial = metalMaterial;
                sr.sortingLayerID = src.sortingLayerID;
                sr.sortingOrder = src.sortingOrder;
                overlays.Add(sr);
            }
            else overlays.Add(null);

            if (outline && outlineMaterial != null && src.GetComponent<SpriteOutlineGlow>() == null)
            {
                SpriteOutlineGlow g = src.gameObject.AddComponent<SpriteOutlineGlow>();
                g.source = src;
                g.glowMaterial = outlineMaterial;
                g.color = outlineColor;
                g.thicknessPixels = outlinePixels;
                g.flameThicknessPixels = outlinePixels * 1.4f;
                g.flameSwayPixels = outlineSway;
                g.flameRisePixels = 0f;
                g.flamePalette = outlinePalette;
                g.flameAlpha = outlineAlpha;
                g.outerRing = false;
                g.pulseAmount = 0.2f;
                g.SetFlame(true);
                g.enabled = false; g.enabled = true;   // rebuild with these settings
            }
        }
    }

    private void LateUpdate()
    {
        for (int i = 0; i < pieces.Length && i < overlays.Count; i++)
        {
            SpriteRenderer src = pieces[i], o = overlays[i];
            if (src == null || o == null) continue;
            o.enabled = src.enabled && src.gameObject.activeInHierarchy;
            o.sprite = src.sprite;
            o.flipX = src.flipX;
            o.flipY = src.flipY;
            o.color = src.color;   // damage flashes and tints show on the finish too
        }
    }
}
