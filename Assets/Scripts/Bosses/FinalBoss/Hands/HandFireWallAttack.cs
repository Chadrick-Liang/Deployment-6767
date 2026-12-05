using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire wall (Fire hand): a short horizontal line is marked on the player while the hand draws back in place,
/// then it slams down and the line becomes a wall of fire that burns for a while.
/// </summary>
public class HandFireWallAttack : HandAttack
{
    [Header("Fire Wall")]
    [Tooltip("Length of the wall, centred on the player.")]
    [SerializeField, Min(0.5f)] private float shortWallLength = 5f;
    [Tooltip("The wall is made of pieces about this long.")]
    [SerializeField, Min(0.5f)] private float segmentLength = 1.5f;
    [SerializeField, Min(0.2f)] private float wallThickness = 1f;
    [SerializeField, Min(0f)] private float telegraphTime = 1.1f;
    [SerializeField, Min(0.1f)] private float burnTime = 4f;
    [SerializeField, Min(0)] private int damagePerTick = 1;
    [SerializeField, Min(0.05f)] private float tickInterval = 0.4f;
    [SerializeField] private Color telegraphColor = new Color(1f, 0.4f, 0.1f, 0.45f);
    [Tooltip("How quickly the hand draws back during the warning (lower = calmer).")]
    [SerializeField, Min(0.5f)] private float drawBackSharpness = 4f;
    [SerializeField, Min(0.02f)] private float slamTime = 0.2f;
    [Tooltip("Camera shake when the hand comes down (0 = none).")]
    [SerializeField, Range(0f, 1f)] private float impactShake = 0.1f;

    [Header("Visuals / Audio")]
    [Tooltip("Played once on each piece as it lights (only if Play Ignition is on).")]
    [SerializeField] private Sprite[] ignitionFrames;
    [Tooltip("Off: the flames rise straight from the line, without the round ignition burst on the floor.")]
    [SerializeField] private bool playIgnition = false;
    [Tooltip("Looped on each piece while it burns.")]
    [SerializeField] private Sprite[] wallFrames;
    [SerializeField] private float fps = 12f;
    [Tooltip("How tall the flames look.")]
    [SerializeField, Min(0.2f)] private float flameHeight = 1.8f;
    [Tooltip("Width / height / bottom edge of the flame artwork, as fractions of its frame.")]
    [SerializeField, Range(0.05f, 1f)] private float wallArtWidth = 0.86f;
    [SerializeField, Range(0.05f, 1f)] private float wallArtHeight = 0.65f;
    [SerializeField, Range(0f, 1f)] private float wallArtBottom = 0.2f;
    [Tooltip("The attack's one sound: plays when the hand slams down and the wall ignites (not during the warning line) and is cut when the fire goes out (Burn Time).")]
    [SerializeField] private AudioClip attackSound;

    protected override void Reset()
    {
        base.Reset();
        cooldown = 7f;
    }

    protected override IEnumerator Perform()
    {
        Hand.SetPose(HandBoss.HandPose.Fist);
        Hand.AimAt(Vector2.down);

        // Split the wall into equal pieces centred on the player.
        Vector2 center = PlayerPos;
        int count = Mathf.Max(1, Mathf.RoundToInt(shortWallLength / segmentLength));
        float piece = shortWallLength / count;

        var pieces = new List<HazardArea>();
        var telegraphs = new List<ShapeTelegraph>();
        for (int i = 0; i < count; i++)
        {
            Vector2 start = center + Vector2.right * (-shortWallLength * 0.5f + i * piece);
            HazardArea area = HazardArea.Box(start, Vector2.right, piece, wallThickness);
            pieces.Add(area);
            telegraphs.Add(SpawnShapeTelegraph(area, telegraphColor));
        }

        // 1. Warning: the hand draws back a little where it is.
        Vector2 home = Hand.Wrist;
        float t = 0f;
        while (t < telegraphTime)
        {
            t += Time.deltaTime;
            GlideWrist(home + Vector2.up * 0.8f, drawBackSharpness);
            foreach (ShapeTelegraph tel in telegraphs) tel.SetProgress(t / telegraphTime);
            yield return null;
        }

        // 2. Slam down; the wall ignites.
        yield return MoveWrist(home, slamTime, easeIn: true);
        CloseShapeTelegraphs();
        Boss.PlaySfxFor(attackSound, burnTime);   // the wall keeps burning after the attack: stops when it goes out
        Hand.Impact(Hand.PalmCenter, impactShake);

        foreach (HazardArea area in pieces)
        {
            FireZone zone = FireZone.Spawn(area, damagePerTick, tickInterval, burnTime, Boss.DamageLayers, null,
                                           NotifyHit, tickImmediately: true);
            Vector2 mid = area.origin + area.direction * (area.length * 0.5f);
            if (playIgnition) PlayFx(ignitionFrames, mid, 0f, Vector2.one * piece * 1.5f, fps * 1.5f);

            // Flames standing up on the line, removed with the fire zone.
            SpriteFx wall = PlayFx(wallFrames, mid, 0f, Vector2.one, fps, loop: true, parent: zone.transform);
            Vector2 frame = wall.Renderer.sprite.bounds.size;
            float sx = piece * 1.08f / (frame.x * wallArtWidth);
            float sy = flameHeight / (frame.y * wallArtHeight);
            wall.transform.localScale = new Vector3(sx, sy, 1f);
            float baseY = mid.y - wallThickness * 0.5f;
            wall.transform.position = new Vector2(mid.x, baseY + (0.5f - wallArtBottom) * frame.y * sy);
            wall.StopAfter(burnTime, 0.3f);
        }

        // The wall keeps burning even if the hand dies.
        KeepEffectsAfterAttack();
    }
}
