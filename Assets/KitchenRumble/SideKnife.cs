using UnityEngine;
using UnityEngine.InputSystem;

namespace KitchenRumble
{
    /// <summary>
    /// Spins a side-mounted knife while the left mouse button is held.
    /// Releasing eases the spin out and lands back on the pose from play start.
    /// Put this on the pivot at the handle. The blade mesh should be a child, tip pointing outward.
    /// </summary>
    public class SideKnife : MonoBehaviour
    {
        [Tooltip("转满一圈要的秒数")]
        public float secondsPerTurn = 0.4f;

        [Tooltip("按住后加到全速要的秒数")]
        public float spinUpTime = 0.1f;

        [Tooltip("松开后渐慢、转回原来角度大约要的秒数")]
        public float spinDownTime = 0.8f;

        [Tooltip("绕父物体的这根轴转。默认 (1, 0, 0) 是角色右方向，刀尖按上、前、下、后转")]
        public Vector3 localAxis = Vector3.right;

        Quaternion restRotation;
        float angle;
        float speed;
        bool stopping;
        float stopFrom;
        float stopDistance;
        float stopDuration;
        float stopElapsed;
        bool attackHeld;
        public bool CanAttack { get; set; } = true;
        public bool NetworkDriven, NetworkAttack;
        public event System.Action TurnCompleted;
        public float TotalDegrees {get; private set;}
        float previousApplied;
        public void SetVisual(float degrees) { transform.localRotation = Quaternion.AngleAxis(degrees, localAxis.normalized) * restRotation; }

        public bool IsSpinning => attackHeld || stopping || speed > 1f;

        void Awake()
        {
            restRotation = transform.localRotation;
        }

        void Update()
        {
            attackHeld = CanAttack && (NetworkDriven ? NetworkAttack : Mouse.current != null && Mouse.current.leftButton.isPressed);
            float fullSpeed = 360f / Mathf.Max(0.05f, secondsPerTurn);

            if (attackHeld)
            {
                if (stopping)
                    ResumeSpin();

                float rate = spinUpTime <= 0f ? fullSpeed : fullSpeed / Mathf.Max(0.01f, spinUpTime);
                speed = Mathf.MoveTowards(speed, fullSpeed, rate * Time.deltaTime);
                angle += speed * Time.deltaTime;
                Apply(angle);
                return;
            }

            if (!stopping)
            {
                if (speed <= 1f && DistanceToRest(angle) <= 0.5f)
                {
                    Settle();
                    return;
                }

                BeginStop();
            }

            AdvanceStop();
        }

        void BeginStop()
        {
            float minTravel = speed * Mathf.Max(0.05f, spinDownTime) / 3f;
            float target = NextRestAngle(angle, minTravel);
            stopFrom = angle;
            stopDistance = Mathf.Max(0f, target - angle);
            stopDuration = speed < 1f
                ? Mathf.Max(0.05f, spinDownTime)
                : Mathf.Max(0.05f, 3f * stopDistance / speed);
            stopElapsed = 0f;
            stopping = true;
        }

        void AdvanceStop()
        {
            stopElapsed += Time.deltaTime;
            float u = stopDuration <= 0f ? 1f : Mathf.Clamp01(stopElapsed / stopDuration);
            float eased = 1f - Mathf.Pow(1f - u, 3f);
            angle = stopFrom + stopDistance * eased;
            speed = stopDistance <= 0f || stopDuration <= 0f
                ? 0f
                : (3f * stopDistance / stopDuration) * (1f - u) * (1f - u);
            Apply(angle);

            if (u < 1f)
                return;

            Settle();
        }

        void ResumeSpin()
        {
            float u = stopDuration <= 0f ? 1f : Mathf.Clamp01(stopElapsed / stopDuration);
            angle = stopFrom + stopDistance * (1f - Mathf.Pow(1f - u, 3f));
            speed = stopDistance <= 0f || stopDuration <= 0f
                ? 0f
                : (3f * stopDistance / stopDuration) * (1f - u) * (1f - u);
            stopping = false;
        }

        void Settle()
        {
            angle = 0f; previousApplied=0;
            speed = 0f;
            stopping = false;
            transform.localRotation = restRotation;
        }

        void Apply(float degrees)
        {
            float delta=Mathf.Max(0,degrees-previousApplied); previousApplied=degrees;
            int before=Mathf.FloorToInt(TotalDegrees/360f); TotalDegrees+=delta;
            int after=Mathf.FloorToInt(TotalDegrees/360f);
            for(int i=before;i<after;i++) TurnCompleted?.Invoke();
            Vector3 axis = localAxis.sqrMagnitude < 0.0001f ? Vector3.right : localAxis.normalized;
            transform.localRotation = Quaternion.AngleAxis(degrees, axis) * restRotation;
        }

        static float DistanceToRest(float degrees)
        {
            float into = Mathf.Repeat(degrees, 360f);
            if (into <= 0.0001f)
                return 0f;
            return 360f - into;
        }

        static float NextRestAngle(float current, float minTravel)
        {
            float remain = DistanceToRest(current);
            if (remain <= 0.5f && minTravel <= 0.5f)
                return current;

            float target = current + (remain <= 0.5f ? 360f : remain);
            while (target < current + minTravel - 0.001f)
                target += 360f;
            return target;
        }
    }
}
