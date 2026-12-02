using UnityEngine;

namespace KitchenRumble
{
    /// <summary>
    /// Opens the fridge's top and bottom doors one at a time.
    /// </summary>
    public class FridgeDoors : MonoBehaviour
    {
        [Tooltip("打开的角度。门如果朝柜子里面开，把这个数改成负数")]
        public float openAngle = 100f;

        [Tooltip("开或关要用的秒数")]
        public float moveSeconds = 0.8f;

        [Tooltip("打开后停住的秒数")]
        public float holdSeconds = 1.2f;

        Transform top;
        Transform bottom;
        Quaternion topClosed;
        Quaternion bottomClosed;
        bool frozen;
        int phase;
        float phaseTime;

        void Awake()
        {
            top = FindDoor("fridge_A_door_top");
            bottom = FindDoor("fridge_A_door_bottom");
            if (top != null)
                topClosed = top.localRotation;
            if (bottom != null)
                bottomClosed = bottom.localRotation;
        }

        public void SetFrozen(bool value)
        {
            if (frozen == value) return;
            frozen = value;
            if (!value) return;
            if (top != null) top.localRotation = topClosed;
            if (bottom != null) bottom.localRotation = bottomClosed;
            phase = 0;
            phaseTime = 0f;
        }

        void Update()
        {
            if (frozen || top == null || bottom == null)
                return;

            phaseTime += Time.deltaTime;
            float move = Mathf.Max(0.05f, moveSeconds);
            float hold = Mathf.Max(0f, holdSeconds);
            float u = Mathf.Clamp01(phaseTime / move);

            switch (phase)
            {
                case 0:
                    Set(top, topClosed, Smooth(u));
                    Set(bottom, bottomClosed, 0f);
                    if (u >= 1f)
                        Next();
                    break;
                case 1:
                    Set(top, topClosed, 1f);
                    Set(bottom, bottomClosed, 0f);
                    if (phaseTime >= hold)
                        Next();
                    break;
                case 2:
                    Set(top, topClosed, 1f - Smooth(u));
                    Set(bottom, bottomClosed, 0f);
                    if (u >= 1f)
                        Next();
                    break;
                case 3:
                    Set(top, topClosed, 0f);
                    Set(bottom, bottomClosed, Smooth(u));
                    if (u >= 1f)
                        Next();
                    break;
                case 4:
                    Set(top, topClosed, 0f);
                    Set(bottom, bottomClosed, 1f);
                    if (phaseTime >= hold)
                        Next();
                    break;
                default:
                    Set(top, topClosed, 0f);
                    Set(bottom, bottomClosed, 1f - Smooth(u));
                    if (u >= 1f)
                        Next();
                    break;
            }
        }

        void Next()
        {
            phase = (phase + 1) % 6;
            phaseTime = 0f;
        }

        void Set(Transform door, Quaternion closed, float open)
        {
            door.localRotation = closed * Quaternion.AngleAxis(openAngle * open, Vector3.up);
        }

        Transform FindDoor(string doorName)
        {
            Transform[] parts = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].name == doorName)
                    return parts[i];
            }

            Debug.LogWarning("找不到冰箱门 " + doorName, this);
            return null;
        }

        static float Smooth(float t)
        {
            return t * t * (3f - 2f * t);
        }
    }
}
