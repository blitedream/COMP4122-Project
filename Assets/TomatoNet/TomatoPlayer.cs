using Unity.Netcode;
using UnityEngine;

namespace TomatoNet
{
    public class TomatoPlayer : NetworkBehaviour
    {
        RollingPlayerController motor;
        Rigidbody body;
        Vector3 startPosition;
        float nextInput, lastInput;
        bool moved, receivedInput;
        readonly NetworkVariable<int> playerNumber = new NetworkVariable<int>(1);
        void Awake()
        {
            motor = GetComponent<RollingPlayerController>();
            motor.NetworkControlled = true;
            body = GetComponent<Rigidbody>();
        }
        public override void OnNetworkSpawn()
        {
            startPosition = transform.position;
            if (IsServer) playerNumber.Value=KitchenSession.Instance.SlotFor(OwnerClientId)+1;
            if (IsOwner && Camera.main != null)
                Camera.main.GetComponent<ThirdPersonOrbitCamera>().Follow(transform);
            Debug.Log($"[Tomato] Spawn owner={OwnerClientId} local={IsOwner}");
        }
        void Update()
        {
            if (!IsSpawned) return;
            if (!IsOwner && !moved && Vector3.Distance(startPosition, transform.position) > 1f)
            { moved = true; Debug.Log($"[Tomato] Remote movement owner={OwnerClientId}"); }
            if (!IsOwner) return;
            Vector3 direction = Vector3.zero;
            bool jump = false;
            if (Application.isFocused && Camera.main != null)
            {
                var cam = Camera.main.transform;
                var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                var right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
                direction = Vector3.ClampMagnitude(forward * Input.GetAxisRaw("Vertical") + right * Input.GetAxisRaw("Horizontal"), 1);
                jump = Input.GetButtonDown("Jump");
            }
            if (KitchenSession.Smoke)
            {
                float phase = Time.timeSinceLevelLoad;
                direction = phase > 8 ? new Vector3(Mathf.Sin(phase),0,Mathf.Cos(phase)) * .4f : Vector3.zero;
                jump |= phase > 12 && phase < 12.1f;
            }
            if (Time.unscaledTime >= nextInput)
            {
                nextInput = Time.unscaledTime + 1f / 30;
                MoveServerRpc(direction);
            }
            if (jump) JumpServerRpc();
        }
        [ServerRpc(Delivery = RpcDelivery.Unreliable)]
        void MoveServerRpc(Vector3 direction)
        {
            if (float.IsNaN(direction.x) || float.IsNaN(direction.z) || float.IsInfinity(direction.x) || float.IsInfinity(direction.z)) return;
            motor.NetworkMove = Vector3.ClampMagnitude(new Vector3(direction.x,0,direction.z),1);
            if (!receivedInput && direction.sqrMagnitude > .01f)
            { receivedInput=true; Debug.Log($"[Tomato] Server received owner input={OwnerClientId}"); }
            lastInput = Time.unscaledTime;
        }
        [ServerRpc]
        void JumpServerRpc() { motor.NetworkJump = true; Debug.Log($"[Tomato] Server jump request owner={OwnerClientId}"); }
        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;
            if (Time.unscaledTime - lastInput > .3f) motor.NetworkMove = Vector3.zero;
            if (body.position.y < startPosition.y - 80)
            {
                body.position = startPosition; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(startPosition, Quaternion.identity, transform.localScale);
            }
        }
        void OnGUI()
        {
            if (!IsSpawned || Camera.main == null) return;
            var point = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 3);
            if (point.z <= 0) return;
            GUI.color = IsOwner ? Color.yellow : Color.white;
            GUI.Label(new Rect(point.x-70,Screen.height-point.y,160,26), $"Tomato {playerNumber.Value}" + (IsOwner ? " (You)" : ""));
            GUI.color = Color.white;
        }
    }
}
