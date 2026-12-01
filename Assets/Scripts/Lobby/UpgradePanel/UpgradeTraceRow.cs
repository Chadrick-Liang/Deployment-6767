using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LobbyUpgrades
{
    /// <summary>
    /// One upgrade trace: [segment][node1][segment][node2]... Segments stretch to fill
    /// the row, so the same prefab works at any panel width. Segment i feeds node i+1
    /// and lights up once that tier is owned.
    /// </summary>
    public class UpgradeTraceRow : MonoBehaviour
    {
        [SerializeField] TMP_Text label;
        [SerializeField] RectTransform trace;
        [SerializeField] UpgradeNodeView nodePrefab;
        [SerializeField] float rowHeight = 52f;
        [SerializeField] float nodeSize = 26f;
        [SerializeField] float lineThickness = 3f;
        [SerializeField] float minSegmentLength = 8f;

        readonly List<UpgradeNodeView> nodes = new();
        readonly List<Image> segments = new();

        public UpgradeDefinition Definition { get; private set; }
        public RectTransform TraceRect => trace;

        public void Build(UpgradeDefinition def, Action<UpgradeTraceRow, UpgradeNodeView> onNodeClicked)
        {
            Definition = def;
            label.text = def.TraceLabel;

            UpgradeUIUtil.EnsurePreferred(gameObject, -1f, rowHeight);
            UpgradeUIUtil.EnsureHorizontal(trace.gameObject);

            for (int tier = 1; tier <= def.MaxTier; tier++)
            {
                segments.Add(CreateSegment());

                var node = Instantiate(nodePrefab, trace);
                UpgradeUIUtil.EnsurePreferred(node.gameObject, nodeSize, nodeSize);
                node.Init(tier);
                node.Clicked += n => onNodeClicked(this, n);
                nodes.Add(node);
            }
        }

        Image CreateSegment()
        {
            var go = new GameObject("Segment", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(trace, false);

            var le = go.GetComponent<LayoutElement>();
            le.minWidth = minSegmentLength;
            le.flexibleWidth = 1f;
            le.minHeight = lineThickness;
            le.preferredHeight = lineThickness;

            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        public void Refresh(int ownedTier, Color accent, UpgradeTreeStyle style)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                int tier = i + 1;
                segments[i].color = ownedTier >= tier ? accent : style.lockedLine;

                NodeState state = tier <= ownedTier ? NodeState.Purchased
                                : tier == ownedTier + 1 ? NodeState.Available
                                : NodeState.Locked;
                nodes[i].Refresh(state, accent, style);
            }
        }

        public void SetSelectedTier(int tier)
        {
            for (int i = 0; i < nodes.Count; i++) nodes[i].SetSelected(i + 1 == tier);
        }
    }
}
