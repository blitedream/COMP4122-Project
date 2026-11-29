using UnityEngine;

namespace KitchenRumble
{
    /// <summary>
    /// Tosses the pan the way a stir-fry does: rock it, turn it, and lift a little.
    /// </summary>
    public class FryingPanMover : MonoBehaviour
    {
        [Tooltip("配合翻炒抬起的高度，米")]
        public float amplitude = 0.35f;

        [Tooltip("沿锅朝向前后来回的距离，米")]
        public float slide = 0.28f;

        [Tooltip("锅口前后仰起的角度")]
        public float pitchAngle = 26f;

        [Tooltip("左右转动的角度")]
        public float yawAngle = 34f;

        [Tooltip("每秒完成多少个来回。0.45 大约 2.2 秒一个来回")]
        public float frequency = 0.45f;

        [Tooltip("锅心最低世界高度，避免沉进台面")]
        public float minCenterY = 3.9f;

        Vector3 origin;
        Quaternion baseRotation;
        public Vector3 RestPosition => origin;

        void Awake()
        {
            origin = transform.position;
            baseRotation = transform.rotation;
        }

        void Update()
        {
            float phase = Time.time * frequency * Mathf.PI * 2f;
            float toss = Mathf.Sin(phase);
            float stir = Mathf.Sin(phase + 1.1f);

            Vector3 handle = baseRotation * Vector3.forward;
            handle.y = 0f;
            if (handle.sqrMagnitude > 0.0001f)
                handle.Normalize();

            Vector3 next = origin + Vector3.up * (toss * amplitude) + handle * (toss * slide);
            next.y = Mathf.Max(next.y, minCenterY);
            transform.SetPositionAndRotation(next, baseRotation * Quaternion.Euler(toss * pitchAngle, stir * yawAngle, 0f));
        }
    }
}
