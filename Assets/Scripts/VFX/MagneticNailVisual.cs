using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Magnetic Nails look: while a nail is homing, its target gets a crosshair marker and a white
/// dotted line shows the path the nail is predicted to fly. The path is re-simulated every frame
/// with the nail's own turning rules, aimed at where the enemy is now, so it bends to follow a
/// moving enemy as the nail chases it.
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
    [Tooltip("Distance from the enemy's centre at which the path ends (roughly where the nail hits).")]
    [SerializeField, Min(0f)] private float hitDistance = 0.25f;
    [SerializeField] private int pathSortingOrderOffset = -3;

    private Bullet bullet;
    private SpriteRenderer nailRenderer;
    private Transform lockedTarget;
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
        Transform target = bullet.HomingTarget;

        if (target != lockedTarget)
        {
            if (lockedTarget != null) TargetLockMarker.Release(lockedTarget);
            lockedTarget = target;
            if (lockedTarget != null)
                TargetLockMarker.Acquire(lockedTarget, markerSprite, markerColor, markerSizeOfEnemy,
                    material, markerSortingOrderAboveTarget);
        }

        // The path shows whenever the skill is active: straight until an enemy would come into
        // range, then turning toward it (or turning already, if the nail has locked on).
        if (showPath && bullet.IsHoming)
            DrawPath();
        else if (line != null)
            line.enabled = false;
    }

    private void OnDestroy()
    {
        if (lockedTarget != null) TargetLockMarker.Release(lockedTarget);
    }

    // Steps the nail forward with the same rules as Bullet's homing: fly straight until an enemy is
    // within the homing radius, then turn toward its centre by at most turnSpeed * dt per physics
    // step. Stops at the enemy, a wall, or maxPathLength. Enemies are assumed to stay where they are.
    private void DrawPath()
    {
        EnsureLine();

        float speed = bullet.Speed;
        float turn = bullet.HomingTurnSpeed;
        float dt = Time.fixedDeltaTime;
        if (speed <= 0f || dt <= 0f)
        {
            line.enabled = false;
            return;
        }

        Vector2 pos = transform.position;
        Vector2 dir = bullet.Direction.sqrMagnitude > 0f ? bullet.Direction.normalized : (Vector2)transform.right;
        float stepLength = speed * dt;
        int maxSteps = Mathf.CeilToInt(maxPathLength / stepLength);
        LayerMask walls = bullet.WallLayer;

        Transform simTarget = bullet.HomingTarget;
        Vector2 aim = simTarget != null ? bullet.HomingAimPoint : Vector2.zero;

        points.Clear();
        points.Add(pos);

        for (int i = 0; i < maxSteps; i++)
        {
            // Not locked yet: would an enemy come into range here? (checked every other step)
            if (simTarget == null && (i & 1) == 0)
            {
                simTarget = bullet.FindHomingTargetFrom(pos);
                if (simTarget != null) aim = Bullet.SpriteCentreOf(simTarget);
            }

            if (simTarget != null)
            {
                Vector2 toTarget = aim - pos;
                float dist = toTarget.magnitude;
                if (dist <= hitDistance + stepLength)
                {
                    points.Add(pos + toTarget.normalized * Mathf.Max(0f, dist - hitDistance));
                    break;
                }

                float angle = Vector2.SignedAngle(dir, toTarget / dist);
                float maxTurn = turn * dt;
                dir = (Vector2)(Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -maxTurn, maxTurn)) * dir);
                dir.Normalize();
            }

            RaycastHit2D wall = Physics2D.Raycast(pos, dir, stepLength, walls);
            if (wall.collider != null)
            {
                points.Add(wall.point);
                break;
            }

            pos += dir * stepLength;
            points.Add(pos);
        }

        line.enabled = points.Count > 1;
        line.positionCount = points.Count;
        line.SetPositions(points.ToArray());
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
