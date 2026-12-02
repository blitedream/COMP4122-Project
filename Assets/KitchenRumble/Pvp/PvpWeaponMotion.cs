using UnityEngine;

namespace KitchenRumble.Pvp
{
    // Presentation only. The combat pivot and contact geometry never sample these poses.
    public static class PvpWeaponMotion
    {
        static float Ease(float t, float start, float end) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
        static float Pulse(float t, float start, float peak, float end) => Ease(t, start, peak) - Ease(t, peak, end);

        public static void Sample(int weapon, float phase, bool inspect, out Vector3 offset, out Quaternion rotation)
        {
            float t = Mathf.Clamp01(phase);
            float arc = Mathf.Sin(t * Mathf.PI);
            offset = Vector3.zero;
            rotation = Quaternion.identity;
            switch (weapon)
            {
                case 0: // Two short chops with a lift before each stroke.
                    float lift = Pulse(t, 0, .22f, .34f) + .78f * Pulse(t, .47f, .65f, .77f);
                    float chop = Pulse(t, .23f, .36f, .55f) + Pulse(t, .66f, .79f, 1);
                    offset.y = .09f * lift - .065f * chop;
                    rotation = Quaternion.Euler(inspect ? 32f * arc : 0, 0, 22f * lift - 40f * chop);
                    break;
                case 1: // Scoop underneath, lift and roll the slotted head over.
                    float scoop = Pulse(t, 0, .24f, .50f);
                    float flip = Pulse(t, .23f, .55f, .89f);
                    offset = new Vector3(.08f * scoop, -.06f * scoop + .14f * flip, 0);
                    rotation = Quaternion.Euler(180f * flip, -12f * scoop, -25f * scoop + 28f * flip);
                    break;
                case 2: // A measured draw, a broad cross-body sweep and a lingering follow-through.
                    float draw = Pulse(t, 0, .40f, .62f);
                    float follow = Pulse(t, .40f, .66f, 1);
                    offset = new Vector3(-.12f * draw + .09f * follow, .04f * draw, 0);
                    rotation = Quaternion.Euler(inspect ? -26f * draw + 32f * follow : 8f * follow,
                        -22f * draw + 22f * follow, 36f * draw - 55f * follow);
                    break;
                case 3: // Spin from the pommel ring and catch with a brief recoil.
                    float spin = Ease(t, .10f, .70f);
                    float catchBeat = Pulse(t, .67f, .77f, 1);
                    rotation = Quaternion.Euler(12f * arc, 0, -360f * spin + 15f * catchBeat);
                    var ring = Vector3.left * .20f;
                    offset = ring - rotation * ring + Vector3.up * (.10f * arc);
                    break;
            }
        }
    }
}
