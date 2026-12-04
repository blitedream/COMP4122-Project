using UnityEngine;
using UnityEngine.InputSystem;

namespace KitchenRumble
{
    /// <summary>
    /// Spins a side-mounted knife while the left mouse button is held.
    /// A tap plays one full turn. Holding repeats until release.
    /// Put this on the pivot at the handle. The blade mesh should be a child, tip pointing outward.
    /// </summary>
    public class SideKnife : MonoBehaviour
    {
        [Tooltip("转满一圈要的秒数")]
        public float secondsPerTurn = 0.4f;

        [Tooltip("按住后加到全速要的秒数")]
        public float spinUpTime = 0.1f;

        [Tooltip("单击一圈内收刀减速的时间，上限为一圈的基础时长")]
        public float spinDownTime = 0.8f;

        [Tooltip("绕父物体的这根轴转。默认 (1, 0, 0) 是角色右方向，刀尖按上、前、下、后转")]
        public Vector3 localAxis = Vector3.right;

        readonly KnifeSwingCycle cycle = new KnifeSwingCycle();
        Quaternion restRotation;
        float localPressTime;
        bool networkPress;
        public bool CanAttack { get; set; } = true;
        public bool NetworkDriven, NetworkAttack;
        public event System.Action TurnCompleted;
        public float TotalDegrees => cycle.TotalDegrees;
        public bool IsSpinning => cycle.IsSpinning;

        public void QueueNetworkPress() => networkPress = true;

        public void SetVisual(float degrees)
        {
            Vector3 axis = localAxis.sqrMagnitude < .0001f ? Vector3.right : localAxis.normalized;
            transform.localRotation = Quaternion.AngleAxis(degrees % 360f, axis) * restRotation;
        }

        void Awake() => restRotation = transform.localRotation;

        void Update()
        {
            bool pressed = networkPress;
            bool repeatHeld = NetworkAttack;
            networkPress = false;
            if (!NetworkDriven)
            {
                var mouse = Mouse.current;
                pressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
                if (pressed) localPressTime = Time.unscaledTime;
                repeatHeld = mouse != null && mouse.leftButton.isPressed
                    && Time.unscaledTime - localPressTime >= KnifeSwingCycle.HoldToRepeatSeconds;
            }
            if (!CanAttack)
            {
                cycle.Cancel();
                transform.localRotation = restRotation;
                return;
            }

            bool complete = cycle.Step(pressed, repeatHeld, Time.deltaTime, secondsPerTurn, spinUpTime, spinDownTime);
            SetVisual(TotalDegrees);
            if (complete) TurnCompleted?.Invoke();
        }
    }
}
