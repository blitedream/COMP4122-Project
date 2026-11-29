using UnityEngine;

namespace KitchenRumble.Pvp
{
    /// <summary>
    /// Oven door. Open at rest. Cooking swings it shut, then open again when the timer ends.
    /// </summary>
    public class OvenDoor : MonoBehaviour
    {
        [Tooltip("绕底边上下翻的角度。方向反了就改成负数")]
        public float openAngle = 90f;

        [Tooltip("开或关要用的秒数")]
        public float moveSeconds = 0.45f;

        Transform door;
        Quaternion closed = Quaternion.identity;
        float open = 1f;
        float target = 1f;

        public bool Open
        {
            get => target > 0.5f;
            set => target = value ? 1f : 0f;
        }

        public float Amount => open;

        public void Bind(Transform doorTransform)
        {
            door = doorTransform;
            closed = door.localRotation;
            open = target = 1f;
            Apply();
        }

        void LateUpdate()
        {
            if (door == null)
                return;

            float speed = 1f / Mathf.Max(0.05f, moveSeconds);
            open = Mathf.MoveTowards(open, target, speed * Time.deltaTime);
            Apply();
        }

        void Apply()
        {
            door.localRotation = closed * Quaternion.AngleAxis(openAngle * open, Vector3.right);
        }
    }
}
