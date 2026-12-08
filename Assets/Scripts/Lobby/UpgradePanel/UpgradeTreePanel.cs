using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LobbyUpgrades
{
    /// <summary>
    /// Builds the circuit-board panel from the UpgradeTreeDefinition, routes the
    /// wires from the core chip to each section, and drives the detail card.
    /// </summary>
    // Runs before UpgradePanelAudio so the auto-made Reset button exists when it hooks click sounds.
    [DefaultExecutionOrder(-10)]
    public class UpgradeTreePanel : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] UpgradeManager manager;

        [Header("Scene references")]
        [SerializeField] RectTransform sectionsRoot;
        [Tooltip("Stretch-to-fill, first child of the panel so wires draw behind everything.")]
        [SerializeField] RectTransform wireLayer;
        [SerializeField] RectTransform coreChip;
        [SerializeField] TMP_Text coreCountLabel;
        [Tooltip("Optional.")]
        [SerializeField] TMP_Text ramBalanceLabel;

        [Header("Prefabs")]
        [SerializeField] UpgradeSectionView sectionPrefab;
        [SerializeField] UpgradeTraceRow rowPrefab;
        [Tooltip("Small filled circle used for the junction dots on each trunk.")]
        [SerializeField] Sprite viaSprite;

        [Header("Detail card")]
        [SerializeField] TMP_Text detailTitle;
        [SerializeField] TMP_Text detailDescription;
        [SerializeField] TMP_Text detailCost;
        [SerializeField] Button upgradeButton;
        [SerializeField] TMP_Text upgradeButtonLabel;

        [Header("Reset Stats Button")]
        [Tooltip("Resets every upgrade back to level 1 (refunding RAM if the UpgradeManager says so). " +
                 "Empty = a copy of the Upgrade button is made at runtime, to the left of it.")]
        [SerializeField] Button resetButton;
        [SerializeField] TMP_Text resetButtonLabel;
        const string ResetText = "Reset";
        const string ResetConfirmText = "Confirm?";
        [Tooltip("The first click asks for confirmation; a second click within this many seconds resets.")]
        [SerializeField, Min(0.5f)] float resetConfirmWindow = 3f;
        [Tooltip("Width of the auto-made reset button and its gap from the Upgrade button.")]
        [SerializeField] float autoResetButtonWidth = 220f;
        [SerializeField] float autoResetButtonGap = 20f;

        [Header("Wires")]
        [SerializeField] float wireThickness = 3f;
        [Tooltip("Vertical gap between the pins on the core chip.")]
        [SerializeField] float pinSpacing = 28f;
        [Tooltip("Size of the 45 degree jog before a trunk. Needs at least this much space between chip and rows.")]
        [SerializeField] float bendSize = 12f;
        [SerializeField] float viaSize = 8f;
        [SerializeField] float sectionSpacing = 24f;

        [Header("Style")]
        [SerializeField] UpgradeTreeStyle style = new UpgradeTreeStyle();

        class Section
        {
            public UpgradeGroupDefinition group;
            public UpgradeSectionView view;
            public readonly List<UpgradeTraceRow> rows = new();
        }

        /// <summary>True while the upgrade panel is shown (gameplay input is blocked, see PauseController).</summary>
        public static bool IsOpen { get; private set; }
        /// <summary>True while open and on the frame it closed, so the same Esc press doesn't also open the pause menu.</summary>
        public static bool ConsumesEscape => IsOpen || closedFrame == Time.frameCount;
        static int closedFrame = -1;

        /// <summary>A pad was clicked (its details now show in the card). Used by UpgradePanelAudio.</summary>
        public event Action NodeSelected;
        /// <summary>Upgrade was pressed but the selected tier can't be bought (locked, owned or not enough RAM).</summary>
        public event Action PurchaseDenied;
        public UpgradeManager Manager => manager;

        static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        readonly List<Section> sections = new();
        UpgradeTraceRow selectedRow;
        int selectedTier;
        bool built;
        bool wiresDirty;
        int seenResets;
        float resetConfirmUntil = -1f;

        bool ResetConfirming => resetConfirmUntil > Time.unscaledTime;

        void Awake() => EnsureResetButton();

        void OnEnable()
        {
            IsOpen = true;
            manager.Changed += Refresh;
            upgradeButton.onClick.AddListener(OnUpgradeClicked);
            if (resetButton != null) resetButton.onClick.AddListener(OnResetClicked);
            if (built) Refresh();
        }

        void OnDisable()
        {
            if (IsOpen) closedFrame = Time.frameCount;
            IsOpen = false;
            manager.Changed -= Refresh;
            upgradeButton.onClick.RemoveListener(OnUpgradeClicked);
            if (resetButton != null) resetButton.onClick.RemoveListener(OnResetClicked);
            resetConfirmUntil = -1f;   // closing the panel cancels a pending confirm
        }

        void Start() => Build();

        void Update()
        {
            // Esc closes the panel instead of opening the pause menu.
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !PauseController.IsPaused)
                ClosePanel();

            // Confirm window ran out: back to the normal label.
            if (resetConfirmUntil > 0f && !ResetConfirming)
            {
                resetConfirmUntil = -1f;
                RefreshResetButton();
            }
        }

        // ---------- Reset Stats button ----------

        /// <summary>Makes the reset button from a copy of the Upgrade button if none was assigned.</summary>
        void EnsureResetButton()
        {
            if (resetButton == null && upgradeButton != null)
            {
                GameObject copy = Instantiate(upgradeButton.gameObject, upgradeButton.transform.parent);
                copy.name = "ResetStatsButton";
                resetButton = copy.GetComponent<Button>();
                resetButton.onClick = new Button.ButtonClickedEvent();   // drop anything copied from Upgrade

                var source = (RectTransform)upgradeButton.transform;
                var rect = (RectTransform)copy.transform;
                rect.sizeDelta = new Vector2(autoResetButtonWidth, source.sizeDelta.y);
                // Same row, to the left of the Upgrade button.
                float shift = source.sizeDelta.x * source.pivot.x + autoResetButtonGap +
                              autoResetButtonWidth * (1f - rect.pivot.x);
                rect.anchoredPosition = source.anchoredPosition - new Vector2(shift, 0f);
            }

            if (resetButton != null && resetButtonLabel == null)
                resetButtonLabel = resetButton.GetComponentInChildren<TMP_Text>(true);

            RefreshResetButton();
        }

        void OnResetClicked()
        {
            if (manager == null) return;

            // First click: ask. Second click (within the window): reset.
            if (!ResetConfirming)
            {
                resetConfirmUntil = Time.unscaledTime + resetConfirmWindow;
                RefreshResetButton();
                return;
            }

            resetConfirmUntil = -1f;
            ResetUpgrades();   // fires Changed -> Refresh
        }

        void RefreshResetButton()
        {
            if (resetButton == null) return;

            // Nothing bought yet: nothing to reset.
            resetButton.interactable = manager != null && manager.TotalPurchased > 0;
            if (!resetButton.interactable) resetConfirmUntil = -1f;

            if (resetButtonLabel != null)
                resetButtonLabel.text = ResetConfirming ? ResetConfirmText : ResetText;
        }

        void LateUpdate()
        {
            if (!wiresDirty || !built) return;
            wiresDirty = false;
            RebuildWires();
        }

        // Re-route wires if the panel is resized (resolution change, window resize...).
        void OnRectTransformDimensionsChange() => wiresDirty = true;

        // ---------- Build ----------

        void Build()
        {
            var tree = manager.Tree;
            if (tree == null || tree.upgrades == null) return;

            UpgradeUIUtil.EnsureVertical(sectionsRoot.gameObject, sectionSpacing, true);

            var byGroup = new Dictionary<UpgradeGroupDefinition, Section>();
            foreach (var def in tree.upgrades)
            {
                if (def == null) continue;
                if (def.group == null)
                {
                    Debug.LogWarning($"Upgrade '{def.name}' has no group and was skipped.", def);
                    continue;
                }

                if (!byGroup.TryGetValue(def.group, out var section))
                {
                    section = new Section
                    {
                        group = def.group,
                        view = Instantiate(sectionPrefab, sectionsRoot)
                    };
                    section.view.Setup(def.group);
                    byGroup.Add(def.group, section);
                    sections.Add(section);
                }

                var row = Instantiate(rowPrefab, section.view.RowsRoot);
                row.Build(def, OnNodeClicked);
                section.rows.Add(row);
            }

            built = true;
            SelectDefault();
            Refresh();
            wiresDirty = true;
        }

        void SelectDefault()
        {
            if (sections.Count == 0 || sections[0].rows.Count == 0) return;
            selectedRow = sections[0].rows[0];
            var def = selectedRow.Definition;
            selectedTier = Mathf.Clamp(manager.GetTier(def) + 1, 1, Mathf.Max(1, def.MaxTier));
        }

        // ---------- Wires ----------

        void RebuildWires()
        {
            if (sections.Count == 0 || coreChip == null) return;

            LayoutRebuilder.ForceRebuildLayoutImmediate(sectionsRoot);

            for (int i = wireLayer.childCount - 1; i >= 0; i--)
                Destroy(wireLayer.GetChild(i).gameObject);

            Vector2 chipPin = LocalPoint(coreChip, new Vector2(1f, 0.5f));
            int n = sections.Count;

            for (int i = 0; i < n; i++)
            {
                var rows = sections[i].rows;
                if (rows.Count == 0) continue;

                var junctions = new List<Vector2>(rows.Count);
                float top = float.MinValue, bottom = float.MaxValue;
                foreach (var row in rows)
                {
                    Vector2 j = LocalPoint(row.TraceRect, new Vector2(0f, 0.5f));
                    junctions.Add(j);
                    top = Mathf.Max(top, j.y);
                    bottom = Mathf.Min(bottom, j.y);
                }

                float trunkX = junctions[0].x;
                float mid = (top + bottom) * 0.5f;

                // First section sits on the top pin, last on the bottom pin.
                var pin = new Vector2(chipPin.x, chipPin.y + ((n - 1) * 0.5f - i) * pinSpacing);

                // Feed wire: pin -> straight run -> 45 degree jog toward the section -> trunk.
                var feed = new List<Vector2> { pin };
                float startY = pin.y;
                float toMid = mid - pin.y;
                if (Mathf.Abs(toMid) > bendSize)
                {
                    feed.Add(new Vector2(trunkX - bendSize, pin.y));
                    startY = pin.y + Mathf.Sign(toMid) * bendSize;
                }
                feed.Add(new Vector2(trunkX, startY));
                AddLine(feed);

                // Trunk: vertical bus that touches every row (and the feed's end point).
                AddLine(new List<Vector2>
                {
                    new Vector2(trunkX, Mathf.Min(bottom, startY)),
                    new Vector2(trunkX, Mathf.Max(top, startY))
                });

                foreach (var j in junctions) AddVia(new Vector2(trunkX, j.y));
            }
        }

        Vector2 LocalPoint(RectTransform rt, Vector2 normalized)
        {
            Vector2 inRect = rt.rect.min + Vector2.Scale(rt.rect.size, normalized);
            Vector3 world = rt.TransformPoint(inRect);
            return wireLayer.InverseTransformPoint(world);
        }

        void AddLine(IList<Vector2> points)
        {
            for (int i = 0; i < points.Count - 1; i++)
                AddSegment(points[i], points[i + 1]);
        }

        // A wire piece is just a stretched, rotated Image, the same kind of object the vias use.
        void AddSegment(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f) return;

            var go = new GameObject("Wire", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(wireLayer, false);
            rt.sizeDelta = new Vector2(length + wireThickness, wireThickness); // extra length fills corners
            rt.localPosition = (a + b) * 0.5f;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);

            var img = go.GetComponent<Image>();
            img.color = style.wire;
            img.raycastTarget = false;
        }

        void AddVia(Vector2 localPos)
        {
            if (viaSprite == null) return;
            var go = new GameObject("Via", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(wireLayer, false);
            rt.sizeDelta = Vector2.one * viaSize;
            rt.localPosition = localPos;

            var img = go.GetComponent<Image>();
            img.sprite = viaSprite;
            img.color = style.wire;
            img.raycastTarget = false;
        }

        // ---------- Interaction ----------

        void OnNodeClicked(UpgradeTraceRow row, UpgradeNodeView node)
        {
            selectedRow = row;
            selectedTier = node.Tier;
            Refresh();
            NodeSelected?.Invoke();
        }

        void OnUpgradeClicked()
        {
            if (selectedRow == null) return;
            var def = selectedRow.Definition;
            if (manager.GetNodeState(def, selectedTier) != NodeState.Available)
            {
                PurchaseDenied?.Invoke();
                return;
            }

            // Tiers are sequential, so buying the selected available node is always "next tier".
            if (manager.TryPurchase(def))
            {
                if (selectedTier < def.MaxTier) selectedTier++; // advance selection to the next pad on the trace
            }
            else
            {
                PurchaseDenied?.Invoke(); // not enough RAM
            }

            Refresh();
        }

        public void ClosePanel()
        {
            gameObject.SetActive(false);
        }

        /// <summary>Resets every lobby upgrade to level 1 (see UpgradeManager.ResetAllUpgrades).</summary>
        public void ResetUpgrades()
        {
            if (manager != null) manager.ResetAllUpgrades();
        }

        // ---------- Refresh ----------

        void Refresh()
        {
            if (!built) return;

            // The upgrades were reset since the panel last looked: select the first buyable pad again.
            if (seenResets != manager.ResetCount)
            {
                seenResets = manager.ResetCount;
                SelectDefault();
            }

            foreach (var section in sections)
            {
                foreach (var row in section.rows)
                {
                    row.Refresh(manager.GetTier(row.Definition), section.group.accent, style);
                    row.SetSelectedTier(row == selectedRow ? selectedTier : 0);
                }
            }

            if (coreCountLabel != null)
                coreCountLabel.text = $"{manager.TotalPurchased}/{manager.TotalTiers}";
            if (ramBalanceLabel != null)
                ramBalanceLabel.text = $"{manager.Ram} Ram";

            RefreshResetButton();
            RefreshDetail();
        }

        void RefreshDetail()
        {
            if (selectedRow == null || selectedTier < 1) return;

            var def = selectedRow.Definition;
            var tier = def.tiers[selectedTier - 1];
            var state = manager.GetNodeState(def, selectedTier);
            bool affordable = manager.CanAfford(tier.ramCost);

            detailTitle.text = $"{def.displayName} {ToRoman(selectedTier)}";
            detailDescription.text = tier.description;

            detailCost.text = state == NodeState.Purchased ? "Owned" : $"Costs: {tier.ramCost} Ram";
            detailCost.color = state == NodeState.Available && !affordable
                ? style.costInsufficient
                : style.costNormal;

            upgradeButton.interactable = state == NodeState.Available && affordable;
            upgradeButtonLabel.text = state switch
            {
                NodeState.Purchased => "Purchased",
                NodeState.Locked => "Locked",
                _ => "Upgrade"
            };
        }

        static string ToRoman(int n) =>
            n >= 1 && n <= Roman.Length ? Roman[n - 1] : n.ToString();
    }
}