using UnityEngine;
using UnityEngine.InputSystem;

namespace KitchenRumble
{
    /// <summary>
    /// First-person move and look. Hang this on the character.
    /// WASD moves on the ground. Mouse x turns the body, mouse y pitches the camera.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("移动")]
        [Tooltip("地面移动速度")]
        public float moveSpeed = 4f;

        [Header("视角")]
        [Tooltip("鼠标每像素转过的角度")]
        public float lookSensitivity = 0.1f;

        [Tooltip("低头和抬头的角度限制")]
        public float pitchLimit = 85f;

        [Tooltip("相机相对角色脚底的高度。只有自动创建视角时会用到")]
        public float eyeHeight = 1.6f;

        [Tooltip("负责抬头低头的相机。留空时用子物体上的相机，没有就用主相机")]
        public Transform view;

        CharacterController motor;
        Vector3 planar;
        float vertical;
        float pitch;

        void Reset()
        {
            motor = GetComponent<CharacterController>();
            motor.height = 1.8f;
            motor.radius = 0.35f;
            motor.center = new Vector3(0f, 0.9f, 0f);
            motor.stepOffset = 0.3f;
            motor.minMoveDistance = 0f;
        }

        void Awake()
        {
            motor = GetComponent<CharacterController>();
            EnsureView();
            if (view == null)
                return;

            pitch = view.localEulerAngles.x;
            if (pitch > 180f)
                pitch -= 360f;
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Look(mouse);
            Move(keyboard);
        }

        void Look(Mouse mouse)
        {
            if (view == null || mouse == null || Cursor.lockState != CursorLockMode.Locked)
                return;

            Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -pitchLimit, pitchLimit);
            view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Move(Keyboard keyboard)
        {
            Vector2 input = Vector2.zero;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
            }

            Vector3 wish = transform.right * input.x + transform.forward * input.y;
            if (wish.sqrMagnitude > 1f)
                wish.Normalize();

            float dt = Time.deltaTime;
            planar = Vector3.MoveTowards(planar, wish * moveSpeed, 24f * dt);

            if (motor.isGrounded && vertical < 0f)
                vertical = -2f;
            else
                vertical -= 20f * dt;

            motor.Move((planar + Vector3.up * vertical) * dt);
        }

        void EnsureView()
        {
            if (view != null && view != transform)
                return;

            Camera child = GetComponentInChildren<Camera>();
            if (child != null && child.transform != transform)
            {
                view = child.transform;
                return;
            }

            Transform pivot = new GameObject("View").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(0f, eyeHeight, 0f);
            pivot.localRotation = Quaternion.identity;
            view = pivot;

            if (Camera.main == null || Camera.main.transform == transform)
                return;

            Camera.main.transform.SetParent(view, false);
            Camera.main.transform.localPosition = Vector3.zero;
            Camera.main.transform.localRotation = Quaternion.identity;
        }
    }
}
