using UnityEngine;

namespace KitchenRumble
{
    /// <summary>
    /// Hovers up and down, and occasionally yaws to the next multiple of 90 degrees.
    /// </summary>
    public class UfoFloat : MonoBehaviour
    {
        [Header("浮动")]
        [Tooltip("相对开局位置的上下幅度")]
        public float amplitude = 0.18f;

        [Tooltip("每秒大约起伏几次")]
        public float frequency = 0.35f;

        [Header("旋转")]
        [Tooltip("两次旋转之间的最短停留，秒")]
        public float minRest = 2.5f;

        [Tooltip("两次旋转之间的最长停留，秒")]
        public float maxRest = 6f;

        [Tooltip("转过 90 度大约要的秒数")]
        public float secondsPerQuarter = 1.15f;

        Vector3 origin;
        float pitch;
        float roll;
        float restYaw;
        float fromYaw;
        float toYaw;
        float turnTime;
        float turnDuration;
        float restLeft;
        float wavePhase;
        float noiseSeed;
        bool turning;

        void Awake()
        {
            origin = transform.localPosition;
            Vector3 euler = transform.localEulerAngles;
            pitch = euler.x;
            roll = euler.z;
            restYaw = euler.y;
            wavePhase = Random.Range(0f, Mathf.PI * 2f);
            noiseSeed = Random.Range(0f, 100f);
            restLeft = Random.Range(LowRest(), HighRest());
        }

        void Update()
        {
            Float();
            Turn();
        }

        void Float()
        {
            float t = Time.time;
            float wave = Mathf.Sin(t * frequency * Mathf.PI * 2f + wavePhase);
            float slow = Mathf.Sin(t * frequency * 0.37f * Mathf.PI * 2f + wavePhase * 1.7f);
            float wobble = Mathf.PerlinNoise(noiseSeed, t * 0.15f) * 2f - 1f;
            Vector3 position = origin;
            position.y += (wave * 0.62f + slow * 0.23f + wobble * 0.15f) * amplitude;
            transform.localPosition = position;
        }

        void Turn()
        {
            if (!turning)
            {
                ApplyYaw(restYaw);
                restLeft -= Time.deltaTime;
                if (restLeft > 0f)
                    return;
                BeginTurn();
            }

            turnTime += Time.deltaTime;
            float u = turnDuration <= 0f ? 1f : Mathf.Clamp01(turnTime / turnDuration);
            ApplyYaw(Mathf.Lerp(fromYaw, toYaw, Smooth(u)));
            if (u < 1f)
                return;

            restYaw = toYaw;
            ApplyYaw(restYaw);
            turning = false;
            restLeft = Random.Range(LowRest(), HighRest());
        }

        void BeginTurn()
        {
            int steps = Random.value < 0.7f ? 1 : Random.value < 0.85f ? 2 : 3;
            float sign = Random.value < 0.5f ? -1f : 1f;
            float snapped = Mathf.Round(restYaw / 90f) * 90f;

            fromYaw = restYaw;
            toYaw = snapped + sign * 90f * steps;
            if (Mathf.Abs(Mathf.DeltaAngle(fromYaw, toYaw)) < 0.5f)
                toYaw = fromYaw + sign * 90f;

            float angle = Mathf.Abs(toYaw - fromYaw);
            turnDuration = Mathf.Max(0.05f, secondsPerQuarter * (angle / 90f));
            turnTime = 0f;
            turning = true;
        }

        void ApplyYaw(float yaw)
        {
            transform.localRotation = Quaternion.Euler(pitch, yaw, roll);
        }

        float LowRest()
        {
            return Mathf.Max(0f, Mathf.Min(minRest, maxRest));
        }

        float HighRest()
        {
            return Mathf.Max(minRest, maxRest);
        }

        static float Smooth(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }
    }
}
