using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LobbyUpgrades
{
    /// <summary>One tier button on an upgrade row. Set the Button's Transition to None; colours are set here.</summary>
    [RequireComponent(typeof(Button))]
    public class UpgradeNodeView : MonoBehaviour
    {
        [SerializeField] Image disc;
        [SerializeField] Image outline;
        [SerializeField] Image selectionRing;
        [SerializeField] TMP_Text numeral;

        [Header("Next-up pulse")]
        [SerializeField] bool pulseWhenAvailable = true;
        [SerializeField] float pulseSpeed = 4f;
        [SerializeField] float pulseAmount = 0.07f;

        NodeState state;

        public int Tier { get; private set; }
        public event Action<UpgradeNodeView> Clicked;

        void Awake()
        {
            GetComponent<Button>().onClick.AddListener(() => Clicked?.Invoke(this));
        }

        void Update()
        {
            // Only enabled while pulsing (see Refresh).
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            float s = 1f + pulseAmount * wave;
            transform.localScale = new Vector3(s, s, 1f);
        }

        public void Init(int tier)
        {
            Tier = tier;
            numeral.text = tier.ToString();
            SetSelected(false);
        }

        public void Refresh(NodeState newState, Color accent, UpgradeTreeStyle style)
        {
            state = newState;
            switch (state)
            {
                case NodeState.Purchased:
                    disc.color = accent;
                    outline.color = accent;
                    numeral.color = style.ownedText;
                    break;
                case NodeState.Available:
                    disc.color = new Color(accent.r, accent.g, accent.b, style.availableFillAlpha);
                    outline.color = accent;
                    numeral.color = accent;
                    break;
                default:
                    disc.color = style.lockedFill;
                    outline.color = style.lockedOutline;
                    numeral.color = style.lockedText;
                    break;
            }

            bool pulse = pulseWhenAvailable && state == NodeState.Available;
            enabled = pulse;
            if (!pulse) transform.localScale = Vector3.one;
        }

        public void SetSelected(bool selected)
        {
            if (selectionRing != null) selectionRing.enabled = selected;
        }
    }
}
