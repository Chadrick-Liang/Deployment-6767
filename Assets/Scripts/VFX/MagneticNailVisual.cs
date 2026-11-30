using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Magnetic Nails look: the nail's flight is simulated every frame with its own homing rules (fly
/// straight until an enemy is in range, then turn toward it). Only if that predicted path actually
/// reaches an enemy does a white dotted line show the path and the enemy get a crosshair marker;
/// a nail that would miss (or isn't magnetic) shows nothing. Enemies are assumed to stay where they
/// are, but re-simulating every frame follows them as they move.
/// </summary>
[RequireComponent(typeof(Bullet))]
public class MagneticNailVisual : MonoBehaviour
{
    [Header("Shared")]
    [Tooltip("Unlit sprite material so the marker and line stay readable in dark rooms.")]
    [SerializeField] private Material material;

    [Header("Target Marker")]
    [SerializeField] private Sprite markerSprite;
    [SerializeField] private Color markerColor = Color.white;
    [Tooltip("Marker size as a fraction of the enemy's sprite (its smaller side), so the enemy stays visible.")]
    [SerializeField, Range(0.1f, 1.5f)] private float markerSizeOfEnemy = 0.6f;
    [SerializeField] private int markerSortingOrderAboveTarget = 10;

    [Header("Predicted Path")]
    [SerializeField] private bool showPath = true;
    [SerializeField] private Color pathColor = new Color(1f, 1f, 1f, 0.85f);
    [Tooltip("Line thickness in world units (0.03 = one nail pixel).")]
    [SerializeField, Min(0.005f)] private float pathWidth = 0.03f;
    [Tooltip("Dots per world unit.")]
    [SerializeField, Min(0.5f)] private float dotsPerUnit = 6f;
    [Tooltip("Stop drawing the path after this many units (in case the nail can't reach the target).")]
    [SerializeField, Min(0.5f)] private float maxPathLength = 8f;
    [Tooltip("The path also ends (as a hit) this close to the enemy's centre, even outside its hitbox.")]
    [SerializeField, Min(0f)] private float hitDistance = 0.25f;
    [SerializeField] private int pathSortingOrderOffset = -3;

    private Bullet bullet;
    private SpriteRenderer nailRenderer;
    private Transform lockedTarget;   // enemy currently showing the marker (predicted hit)
    private LineRenderer line;
    private readonly List<Vector3> points = new();

    private static Material dottedMaterial;
    private static float dottedMaterialScale;

    private void Awake()
    {
        bullet = GetComponent<Bullet>();
        nailRenderer = GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        // Predict the flight; only a predicted hit shows the line and the marker.
        Transform hitTarget = bullet.IsHoming ? SimulatePath() : null;

        if (hitTarget != lockedTarget)
        {
            if (lockedTarget != null) TargetLockMarker.Release(lockedTarget);
            lockedTarget = hitTarget;
            if (lockedTarget != null)
                TargetLockMarker.Acquire(lockedTarget, markerSprite, markerColor, markerSizeOfEnemy,
                    material, markerSortingOrderAboveTarget);
        }

        if (showPath && hitTarget != null && points.Count > 1)
        {
            DrawLine();
            line.enabled = true;
        }
        else if (line != null)
        {
            line.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (lockedTarget != null) TargetLockMarker.Release(lockedTarget);
    }

    // Steps the nail forward with the same rules as Bullet's homing: fly straight until an enemy is
    // within the homing radius, then turn toward its centre by at most turnSpeed * dt per physics
    // step. Returns the enemy the nail would hit (and fills the line), or null if it would miss: hit
    // a wall, run out of path, or never find a target.
    private Transform SimulatePath()
    {
        float speed = bullet.Speed;
        float turn = bullet.HomingTurnSpeed;
        float dt = Time.fixedDeltaTime;
        points.Clear();
        if (speed <= 0f || dt <= 0f)
            return null;

        Vector2 pos = transform.position;
        Vector2 dir = bullet.Direction.sqrMagnitude > 0f ? bullet.Direction.normalized : (Vector2)transform.right;
        float stepLength = speed * dt;
        int maxSteps = Mathf.CeilToInt(maxPathLength / stepLength);
        LayerMask walls = bullet.WallLayer;

        Transform simTarget = bullet.HomingTarget;
        Vector2 aim = simTarget != null ? bullet.HomingAimPoint : Vector2.zero;
        Collider2D[] targetColliders = simTarget != null ? simTarget.GetComponentsInChildren<Collider2D>() : null;

        points.Add(pos);

        for (int i = 0; i < maxSteps; i++)
        {
            // Not locked yet: would an enemy come into range here? (checked every other step)
            if (simTarget == null && (i & 1) == 0)
            {
                simTarget = bullet.FindHomingTargetFrom(pos, dir);
                if (simTarget != null)
                {
                    aim = Bullet.SpriteCentreOf(simTarget);
                    targetColliders = simTarget.GetComponentsInChildren<Collider2D>();
                }
            }

            if (simTarget != null)
            {
                // Reached the enemy (its centre, or inside its hitbox): a successful hit.
                Vector2 toTarget = aim - pos;
                float dist = toTarget.magnitude;
                if (dist <= hitDistance || Touches(targetColliders, pos))
                {
                    points.Add(pos);
                    return simTarget;
                }

                float angle = Vector2.SignedAngle(dir, toTarget / Mathf.Max(0.0001f, dist));
                float maxTurn = turn * dt;
                dir = (Vector2)(Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -maxTurn, maxTurn)) * dir);
                dir.Normalize();
            }

            if (Physics2D.Raycast(pos, dir, stepLength, walls).collider != null)
                return null; // would hit a wall first

            pos += dir * stepLength;
            points.Add(pos);
        }

        return null; // never reached an enemy within maxPathLength
    }

    private void DrawLine()
    {
        EnsureLine();
        line.positionCount = points.Count;
        line.SetPositions(points.ToArray());
    }

    private static bool Touches(Collider2D[] colliders, Vector2 point)
    {
        if (colliders == null) return false;
        foreach (Collider2D c in colliders)
            if (c != null && c.enabled && !c.isTrigger && c.OverlapPoint(point))
                return true;
        return false;
    }

    private void EnsureLine()
    {
        if (line != null) return;

        GameObject go = new GameObject("Predicted Path");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.widthMultiplier = pathWidth;
        line.numCapVertices = 0;
        line.numCornerVertices = 0;
        line.textureMode = LineTextureMode.Tile;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.startColor = pathColor;
        line.endColor = pathColor;
        line.sharedMaterial = GetDottedMaterial(material, dotsPerUnit);
        if (nailRenderer != null)
        {
            line.sortingLayerID = nailRenderer.sortingLayerID;
            line.sortingOrder = nailRenderer.sortingOrder + pathSortingOrderOffset;
        }
    }

    // Material whose texture holds dotsPerUnit dot+gap pairs. In Tile mode the line maps one texture
    // width per world unit (sprite shaders ignore texture tiling), so the dots are baked in.
    private static Material GetDottedMaterial(Material baseMaterial, float dotsPerUnit)
    {
        if (dottedMaterial != null && Mathf.Approximately(dottedMaterialScale, dotsPerUnit))
            return dottedMaterial;
        if (baseMaterial == null) return null;

        int pairs = Mathf.Max(1, Mathf.RoundToInt(dotsPerUnit));
        Texture2D tex = new Texture2D(pairs * 2, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
            name = "DottedLine"
        };
        for (int i = 0; i < pairs; i++)
        {
            tex.SetPixel(i * 2, 0, Color.white);
            tex.SetPixel(i * 2 + 1, 0, new Color(1f, 1f, 1f, 0f));
        }
        tex.Apply();

        dottedMaterial = new Material(baseMaterial)
        {
            name = "MagneticPathDotted",
            mainTexture = tex
        };
        dottedMaterialScale = dotsPerUnit;
        return dottedMaterial;
    }
}
