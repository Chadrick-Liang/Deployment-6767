using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbyUpgrades
{
    /// <summary>
    /// Minimal UI graphic that draws a thick polyline through local-space points.
    /// Good for PCB-style traces with 90 and 45 degree bends. Keep it opaque:
    /// segment ends overlap slightly at corners.
    /// </summary>
    public class UIPolyline : MaskableGraphic
    {
        [SerializeField] float thickness = 3f;
        readonly List<Vector2> points = new();

        public void SetPoints(IList<Vector2> newPoints, float newThickness)
        {
            points.Clear();
            points.AddRange(newPoints);
            thickness = newThickness;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float half = thickness * 0.5f;

            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[i + 1];
                Vector2 dir = b - a;
                if (dir.sqrMagnitude < 0.0001f) continue;
                dir.Normalize();

                Vector2 normal = new Vector2(-dir.y, dir.x) * half;
                a -= dir * half;
                b += dir * half;

                int v = vh.currentVertCount;
                vh.AddVert(a - normal, color, Vector2.zero);
                vh.AddVert(a + normal, color, Vector2.zero);
                vh.AddVert(b + normal, color, Vector2.zero);
                vh.AddVert(b - normal, color, Vector2.zero);
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v + 2, v + 3, v);
            }
        }
    }
}
