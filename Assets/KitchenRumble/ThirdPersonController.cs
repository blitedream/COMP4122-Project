using UnityEngine;
using UnityEngine.InputSystem;

namespace KitchenRumble
{
    /// <summary>
    /// Third-person move and orbit camera. Hang this on the character.
    /// WASD moves relative to the camera. Mouse orbits around the body.
    /// The character turns to face the direction it is moving.
    /// Space jumps with gravity, then hover resumes near the usual float height.
    /// Hold Shift until the charge is full to dash automatically.
    /// Shift in the air drops the body. The dash starts after landing only if the charge was full.
    /// Collision is the BoxCollider on this object.
    /// </summary>
    public class ThirdPersonController : MonoBehaviour
    {
        [Header("移动")]
        [Tooltip("地面移动速度")]
        public float moveSpeed = 4f;

        [Tooltip("身体转向移动方向的快慢")]
        public float turnSpeed = 12f;

        [Header("悬浮")]
        [Tooltip("角色原点离地面的高度")]
        public float hoverHeight = 0.75f;

        [Tooltip("上下浮动的幅度")]
        public float hoverAmplitude = 0.12f;

        [Tooltip("每秒大约起伏几次")]
        public float hoverFrequency = 0.32f;

        [Tooltip("高度变化时跟上的快慢，越小越飘")]
        public float hoverSmoothTime = 0.22f;

        [Header("跳跃")]
        [Tooltip("从悬浮高度再往上跳的高度")]
        public float jumpHeight = 1.2f;

        [Tooltip("下落加速度。跳起来和掉出地面时都用这个")]
        public float gravity = 20f;

        [Header("冲刺")]
        [Tooltip("按下 Shift 时，沿身体正前方向前冲的距离")]
        public float dashDistance = 3f;

        [Tooltip("冲完这段距离要花的时间")]
        public float dashDuration = 0.15f;

        [Tooltip("冲完之后要隔多久才能再冲。以后做体力条时，改 CanDash")]
        public float dashCooldown = 0.4f;

        [Tooltip("必须按住这么久才算蓄满，松手才会冲")]
        public float dashChargeTime = 0.7f;

        [Tooltip("蓄力时身体压到原来高度的多少。1 是不压")]
        public float dashChargeSquash = 0.55f;

        [Tooltip("压低时底部再往地面沉多少")]
        public float dashChargeDip = 0.08f;

        [Tooltip("冲刺时视野在原来的基础上拉开多少度")]
        public float dashFovKick = 24f;

        [Tooltip("冲刺结束后视野收回的快慢，越大越快")]
        public float dashFovRecover = 8f;

        [Header("视角")]
        [Tooltip("鼠标每像素转过的角度")]
        public float lookSensitivity = 0.15f;

        [Tooltip("相机最低俯仰")]
        public float minPitch = -10f;

        [Tooltip("相机最高俯仰")]
        public float maxPitch = 60f;

        [Tooltip("相机对准身体的位置，相对角色原点。对准身体中部时，人物会在屏幕中间")]
        public Vector3 aimOffset = new Vector3(0f, 0.45f, 0f);

        [Tooltip("相机距离")]
        public float cameraDistance = 1.8f;

        public float minDistance = 1.15f;
        public float maxDistance = 8f;

        [Tooltip("滚轮每一格拉近或拉远的距离")]
        public float scrollStep = 0.6f;

        [Tooltip("相机跟上角色的快慢")]
        public float followSharpness = 14f;

        [Tooltip("相机避开墙面时的探测半径")]
        public float collisionRadius = 0.2f;

        [Tooltip("留空则使用主相机")]
        public Transform cameraTransform;

        public bool CanUseDash { get; set; } = true;
        public bool IsDashing => dashRemaining > 0f;
        public bool IsCharging => charging;
        public float DashChargeProgress => ChargeAmount();
        public bool ShowStun { get; set; }
        public bool Locked { get; set; }
        public bool HoldCamera { get; set; }
        public bool NetworkDriven, LocalView = true;
        public Vector2 NetworkMove;
        public bool OverrideFacing;
        public float FacingYaw;
        public bool NetworkJump, NetworkShift;
        public float NetworkYaw;
        public float ViewYaw => yaw;
        public void SetYaw(float degrees) { yaw = degrees; }
        public void GameplayCameraPose(out Vector3 position, out Quaternion rotation)
        {
            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = transform.position + aimOffset;
            position = PullOutOfWalls(focus, focus + orbit * new Vector3(0f, 0f, -cameraDistance));
            Vector3 toFocus = focus - position;
            rotation = toFocus.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toFocus, Vector3.up) : orbit;
        }
        public long DashSerial { get; private set; }
        public long JumpSerial { get; private set; }
        public long LandSerial { get; private set; }
        public float LastLandImpact { get; private set; }
        public float LastAirTime { get; private set; }
        public bool IsAirborne => airborne;
        // Match events supply temporary conditions without overwriting the character's tuning.
        public bool LowGravity { get; set; }
        public static float LowGravityScale(float verticalSpeed) => verticalSpeed > 0f ? .72f : .60f;
        public bool OnIce { get; set; }
        public float SinkFloatLevel { get; set; } = float.NaN;
        public bool OnFire { get; set; }
        public Vector3 KitchenCurrent { get; set; }

        [Tooltip("形变量。番茄大，肉饼小")]
        public float Deform = 1f;

        [Tooltip("形变恢复速度。番茄快，肉饼慢")]
        public float Recover = 1f;

        public Vector3 VisualScale => visualScale.sqrMagnitude < 0.01f ? Vector3.one : visualScale;
        public bool DashedThisFrame { get; private set; }
        bool previousShift;
        public bool Thrown { get; private set; }
        public bool Airborne => airborne;
        public void ClearThrown() { Thrown = false; }
        public void Halt() { planar=Vector3.zero; hoverVelocity=0f; launched=false; airborne=false; charging=false; dashRemaining=0f; dropToDash=false; Thrown=false; }
        public void Respawn(Vector3 position) { transform.position=position; planar=Vector3.zero; hoverVelocity=0; airborne=true; airborneSince=Time.time; dashRemaining=0; charging=false;dropToDash=false; launched=false; Thrown=false; jumpCrouch=0f; takeoff=0f; landSquash=0f; dashSettle=0f; squashAmount=1f; visualScale=Vector3.one; }
        BoxCollider body;
        Vector3 planar;
        float hoverVelocity;
        bool airborne;
        float airborneSince;
        float dashRemaining;
        float dashCooldownLeft;
        float chargeTime;
        bool charging;
        bool dropToDash;
        bool launched;
        Vector3 dashDirection;
        Vector3 baseScale = Vector3.one;
        float bodyBottomLocal = -0.35f;
        float squashAmount = 1f;
        float jumpCrouch;
        float takeoff;
        float landSquash;
        float dashSettle;
        Vector3 visualScale = Vector3.one;
        Camera viewCamera;
        float restFov = 60f;
        float fovOffset;
        float fovKick;
        bool fovReady;
        float yaw;
        float pitch = 18f;
        float wavePhase;
        float noiseSeed;
        readonly Collider[] overlapBuffer = new Collider[32];
        readonly RaycastHit[] cameraHits = new RaycastHit[16];

        public void Knock(Vector3 away)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f)
                away = Vector3.forward;
            away.Normalize();
            charging = false;
            dashRemaining = 0f;
            dropToDash = false;
            airborne = true;
            airborneSince = Time.time;
            launched = true;
            Thrown = true;
            planar = away * 3.2f;
            hoverVelocity = 5.5f;
            float face = Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg;
            yaw = face;
            transform.rotation = Quaternion.Euler(0f, face, 0f);
        }

        public FoodFacePose CurrentPose
        {
            get
            {
                if (ShowStun)
                    return FoodFacePose.Stun;
                if (dashRemaining > 0f)
                    return FoodFacePose.Dash;
                if (airborne)
                    return hoverVelocity >= 0f ? FoodFacePose.Jump : FoodFacePose.Fall;
                if (charging)
                    return FoodFacePose.Charge;
                return FoodFacePose.Idle;
            }
        }

        void Reset()
        {
            body = GetComponent<BoxCollider>();
            if (body == null)
                body = gameObject.AddComponent<BoxCollider>();
            body.enabled = true;
        }

        void Awake()
        {
            CharacterController capsule = GetComponent<CharacterController>();
            if (capsule != null)
                capsule.enabled = false;

            body = GetComponent<BoxCollider>();
            if (body != null)
                body.enabled = true;

            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;

            yaw = transform.eulerAngles.y;
            if (cameraTransform != null)
                yaw = cameraTransform.eulerAngles.y;

            wavePhase = Random.Range(0f, Mathf.PI * 2f);
            noiseSeed = Random.Range(0f, 100f);
            CacheBodyBottom();
            if (GetComponent<FoodFace>() == null)
                gameObject.AddComponent<FoodFace>();
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            if(LocalView && !Application.isBatchMode) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void OnDisable()
        {
            if (fovReady && viewCamera != null)
                viewCamera.fieldOfView = restFov;
            transform.localScale = baseScale;
        }

        void Update()
        {
            DashedThisFrame = IsDashing;
            Keyboard keyboard = LocalView && !Application.isBatchMode ? Keyboard.current : null;
            Mouse mouse = LocalView && !Application.isBatchMode ? Mouse.current : null;

            if (Pvp.PvpSession.Instance != null && Pvp.PvpSession.Instance.MatchMenuOpen) { keyboard = null; mouse = null; }
            if (Pvp.PvpSession.Instance == null && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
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
            if(NetworkDriven && !LocalView) yaw=NetworkYaw;
            Move(keyboard);
            NetworkJump=false; previousShift=NetworkShift;
        }

        void LateUpdate()
        {
            transform.localScale = baseScale;

            if (HoldCamera || !LocalView || cameraTransform == null)
                return;

            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = transform.position + aimOffset;
            Vector3 desired = focus + orbit * new Vector3(0f, 0f, -cameraDistance);


            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            cameraTransform.position = PullOutOfWalls(focus, Vector3.Lerp(cameraTransform.position, desired, t));
            Vector3 toFocus = focus - cameraTransform.position;
            if (toFocus.sqrMagnitude > 0.0001f)
                cameraTransform.rotation = Quaternion.LookRotation(toFocus, Vector3.up);

            ApplyFov();
        }

        void Look(Mouse mouse)
        {
            if (HoldCamera || mouse == null || Cursor.lockState != CursorLockMode.Locked)
                return;

            var session = Pvp.PvpSession.Instance;
            float multiplier = session != null ? session.MouseSensitivity : 1f;
            Vector2 delta = mouse.delta.ReadValue() * (lookSensitivity * multiplier);
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);

            float notches = mouse.scroll.ReadValue().y / 120f;
            cameraDistance = Mathf.Clamp(cameraDistance - notches * scrollStep, minDistance, maxDistance);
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

            if(NetworkDriven) input=NetworkMove;
            if (Locked && !launched)
            {
                charging = false;
                dropToDash = false;
                dashRemaining = 0f;
                planar = Vector3.zero;
                jumpCrouch = 0f;
                takeoff = 0f;
                UpdateFeel(Time.deltaTime, 1f);
                return;
            }

            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 wish = facing * new Vector3(input.x, 0f, input.y);
            if (wish.sqrMagnitude > 1f)
                wish.Normalize();

            float dt = Time.deltaTime;
            if (dashCooldownLeft > 0f)
                dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - dt);

            UpdateCharge(keyboard, dt);

            if (Locked)
                wish = Vector3.zero;

            if (!Locked && dashRemaining <= 0f && (wish.sqrMagnitude > 0.001f || OverrideFacing))
            {
                Quaternion face = OverrideFacing ? Quaternion.Euler(0,FacingYaw,0) : Quaternion.LookRotation(wish, Vector3.up);
                float turn = 1f - Mathf.Exp(-turnSpeed * Time.deltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, face, turn);
            }

            if (charging && !airborne)
                wish = Vector3.zero;

            if (!(Locked && launched))
            {
                // Ice keeps horizontal momentum after the player releases or reverses input.
                float acceleration = OnIce && !airborne ? (wish.sqrMagnitude > .001f ? 3.25f : .78f) : 24f;
                planar = Vector3.MoveTowards(planar, wish * (OnFire ? moveSpeed * .56f : moveSpeed), acceleration * dt);
            }

            bool grounded = TryGetGround(out float groundY);
            float hover = grounded && groundY < SinkFloatLevel
                ? Mathf.Min(hoverHeight, Mathf.Max(.015f, SinkFloatLevel-groundY)) : hoverHeight;
            bool wantJump = !Locked && !airborne && grounded && jumpCrouch <= 0f && (NetworkDriven ? NetworkJump : keyboard != null && keyboard.spaceKey.wasPressedThisFrame);
            if (jumpCrouch > 0f && grounded && !airborne)
            {
                jumpCrouch -= dt;
                if (jumpCrouch <= 0f)
                {
                    airborne = true;
                    airborneSince = Time.time;
                    JumpSerial++;
                    hoverVelocity = Mathf.Sqrt(2f * gravity * Mathf.Max(0f, OnFire ? jumpHeight * .38f : jumpHeight));
                    takeoff = 0.11f;
                }
            }
            else if (wantJump)
                jumpCrouch = 0.09f / Mathf.Max(0.55f, Recover);

            if (!airborne && !grounded)
            {
                airborne = true;
                airborneSince = Time.time;
                jumpCrouch = 0f;
            }

            Vector3 velocity = HorizontalVelocity(dt) + KitchenCurrent;
            if (airborne)
            {
                float downwardAcceleration = gravity * (LowGravity ? LowGravityScale(hoverVelocity) : 1f);
                hoverVelocity -= downwardAcceleration * dt;
                if (airborne && (dropToDash || charging))
                {
                    if (hoverVelocity > 0f)
                        hoverVelocity = 0f;
                    hoverVelocity -= downwardAcceleration * dt;
                }

                velocity.y = hoverVelocity;
                if (grounded && hoverVelocity <= 0f && transform.position.y <= groundY + hover + 0.08f)
                {
                    float impact = Mathf.Abs(hoverVelocity);
                    float airTime = Time.time - airborneSince;
                    LastLandImpact = impact;
                    LastAirTime = airTime;
                    airborne = false;
                    hoverVelocity = 0f;
                    launched = false;
                    if (airTime > .30f && impact > 2.5f)
                    {
                        LandSerial++;
                        landSquash = Mathf.Clamp(impact / 10f, 0.45f, 1f);
                    }
                    if (!Locked && dropToDash)
                        BeginDash();
                }
            }

            if (!airborne && grounded)
            {
                float crouch = 1f - squashAmount;
                float bob = ShowStun || dashRemaining > 0f ? 0f : HoverBob() * squashAmount;
                float dip = crouch * (Mathf.Abs(bodyBottomLocal) + dashChargeDip);
                float targetY = groundY + hover - dip + bob;
                float nextY = Mathf.SmoothDamp(transform.position.y, targetY, ref hoverVelocity, hoverSmoothTime);
                velocity.y = (nextY - transform.position.y) / Mathf.Max(dt, 0.0001f);
            }

            UpdateFeel(dt, grounded ? transform.position.y - groundY : 8f);
            MoveBody(velocity * dt);
        }

        void MoveBody(Vector3 delta)
        {
            const float skin = 0.03f;
            if (body == null)
            {
                transform.position += delta;
                return;
            }

            // A cast that starts inside a mesh does not see that mesh, so get out before moving deeper.
            Vector3 incoming = delta;
            if (OverlapsNow())
                PushOut(incoming.sqrMagnitude > 0.0001f ? -incoming : Vector3.up);

            Vector3 start = transform.position;
            for (int i = 0; i < 3 && delta.sqrMagnitude > 0.0000001f; i++)
            {
                if (!TrySweep(delta, skin, out RaycastHit hit))
                {
                    transform.position += delta;
                    delta = Vector3.zero;
                    break;
                }

                if (hit.normal.sqrMagnitude < 0.01f)
                    break;

                Vector3 direction = delta.normalized;
                float travel = hit.distance - skin;
                if (travel > 0f)
                    transform.position += direction * Mathf.Min(travel, delta.magnitude);
                else
                    transform.position += hit.normal * (-travel);

                Vector3 leftover = delta - direction * Mathf.Max(travel, 0f);
                delta = Vector3.ProjectOnPlane(leftover, hit.normal);
            }

            if (!OverlapsNow())
                return;

            transform.position = start;
            if (OverlapsNow())
                PushOut(incoming.sqrMagnitude > 0.0001f ? -incoming : Vector3.up);
        }

        bool TrySweep(Vector3 delta, float skin, out RaycastHit closest)
        {
            closest = default;
            if (body == null || delta.sqrMagnitude < 0.0000001f)
                return false;

            Vector3 center = transform.TransformPoint(body.center);
            float distance = delta.magnitude;
            Vector3 direction = delta / distance;
            RaycastHit[] hits = Physics.BoxCastAll(center, FullHalf(), direction, transform.rotation, distance + skin, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsOwnCollider(hits[i].collider))
                    continue;
                if (Vector3.Dot(hits[i].normal, direction) >= -0.0001f || hits[i].distance >= best)
                    continue;

                best = hits[i].distance;
                closest = hits[i];
                found = true;
            }

            return found;
        }

        Vector3 FullHalf()
        {
            Vector3 scale = transform.lossyScale;
            return new Vector3(
                Mathf.Abs(body.size.x * scale.x),
                Mathf.Abs(body.size.y * scale.y),
                Mathf.Abs(body.size.z * scale.z)) * 0.5f;
        }

        bool OverlapsNow()
        {
            return OverlapsAt(transform.position);
        }

        bool OverlapsAt(Vector3 position)
        {
            Vector3 center = position + transform.TransformVector(body.center);
            Vector3 half = Vector3.Max(FullHalf() - Vector3.one * 0.008f, Vector3.one * 0.01f);
            int count = Physics.OverlapBoxNonAlloc(center, half, overlapBuffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsOwnCollider(overlapBuffer[i]))
                    return true;
            }

            return false;
        }

        bool IsOwnCollider(Collider collider)
        {
            if (collider == null || collider == body || collider.isTrigger)
                return true;

            Transform hitTransform = collider.transform;
            return hitTransform == transform || hitTransform.IsChildOf(transform);
        }

        void PushOut(Vector3 preferred)
        {
            // Resolve shallow overlaps using the actual contact normal before looking for an escape route.
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 center = transform.TransformPoint(body.center);
                int count = Physics.OverlapBoxNonAlloc(center, FullHalf(), overlapBuffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                Vector3 correction = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    Collider other = overlapBuffer[i];
                    if (IsOwnCollider(other)) continue;
                    if (Physics.ComputePenetration(body, transform.position, transform.rotation,
                        other, other.transform.position, other.transform.rotation, out Vector3 axis, out float depth)
                        && depth > correction.magnitude)
                        correction = axis * (depth + .008f);
                }
                if (correction == Vector3.zero) break;
                transform.position += correction;
                if (!OverlapsNow()) return;
            }
            Vector3 stuck = transform.position;
            Vector3 pref = preferred.sqrMagnitude > 0.0001f ? preferred.normalized : Vector3.up;
            Vector3[] dirs =
            {
                Vector3.up,
                pref,
                -transform.forward,
                transform.forward,
                transform.right,
                -transform.right,
                (Vector3.up + pref).normalized,
                (Vector3.up - transform.forward).normalized
            };

            float best = float.MaxValue;
            Vector3 bestPos = stuck;
            const float maxOut = 1.25f;
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 dir = dirs[i];
                if (dir.sqrMagnitude < 0.0001f)
                    continue;

                dir.Normalize();
                if (!TryClearDistance(stuck, dir, maxOut, out float dist))
                    continue;
                if (dist >= best)
                    continue;

                best = dist;
                bestPos = stuck + dir * dist;
            }

            if (best < float.MaxValue)
                transform.position = bestPos + Vector3.up * 0.01f;
        }

        bool TryClearDistance(Vector3 origin, Vector3 dir, float maxDistance, out float dist)
        {
            dist = 0f;
            if (OverlapsAt(origin + dir * maxDistance))
                return false;

            float lo = 0f;
            float hi = maxDistance;
            for (int i = 0; i < 8; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (OverlapsAt(origin + dir * mid))
                    lo = mid;
                else
                    hi = mid;
            }

            dist = hi;
            return true;
        }

        float BodyClearance()
        {
            if (body == null)
                return 0.2f;

            return Mathf.Max(body.size.x, body.size.z) * 0.5f;
        }

        void CacheBodyBottom()
        {
            baseScale = transform.localScale;
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            bool found = false;
            float min = 0f;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].GetComponentInParent<Canvas>() != null)
                    continue;

                float y = transform.InverseTransformPoint(renderers[i].bounds.min).y;
                if (found && y >= min)
                    continue;

                min = y;
                found = true;
            }

            if (found)
                bodyBottomLocal = min;
        }

        void UpdateFeel(float dt, float groundGap)
        {
            float soft = Mathf.Clamp(Deform, 0.45f, 1.45f);
            float recover = Mathf.Max(0.45f, Recover);
            if (takeoff > 0f)
                takeoff = Mathf.Max(0f, takeoff - dt);
            if (dashSettle > 0f)
                dashSettle = Mathf.Max(0f, dashSettle - dt * 4.5f * recover);
            if (landSquash > 0f)
                landSquash = Mathf.Max(0f, landSquash - dt * 2.6f * recover);

            Vector3 target = Vector3.one;
            float press = 1f;
            if (dashRemaining > 0f)
                target = StretchForward(Mathf.Lerp(1f, 1.42f, soft));
            else if (dashSettle > 0f)
            {
                float y = Mathf.Lerp(1f, 0.7f, dashSettle * Mathf.Clamp01(soft));
                target = Flat(y);
                press = y;
            }
            else if (jumpCrouch > 0f)
            {
                float u = 1f - Mathf.Clamp01(jumpCrouch / 0.12f);
                float y = Mathf.Lerp(1f, Mathf.Lerp(1f, 0.6f, soft), u);
                target = Flat(y);
                press = y;
            }
            else if (takeoff > 0f)
            {
                float u = Mathf.Clamp01(takeoff / 0.11f);
                float y = Mathf.Lerp(1f, Mathf.Lerp(1f, 1.3f, soft), u);
                target = Flat(y);
            }
            else if (airborne && hoverVelocity < -1.5f && groundGap < 0.65f && groundGap > 0.02f)
            {
                float u = Mathf.Clamp01((-hoverVelocity - 1.5f) / 8f) * Mathf.Clamp01((0.65f - groundGap) / 0.65f);
                float y = Mathf.Lerp(1f, Mathf.Lerp(1f, 1.24f, soft), u);
                target = Flat(y);
            }
            else if (landSquash > 0f)
            {
                float y = Mathf.Lerp(1f, Mathf.Lerp(1f, 0.55f, soft), landSquash);
                target = Flat(y);
                press = y;
            }
            else if (charging)
            {
                float y = Mathf.Lerp(1f, Mathf.Lerp(1f, dashChargeSquash, soft), ChargeAmount());
                target = Flat(y);
                press = y;
            }

            if (ShowStun)
                press = 1f;

            float sharp = (dashRemaining > 0f ? 26f : 14f) * recover;
            if (visualScale.sqrMagnitude < 0.01f)
                visualScale = Vector3.one;
            visualScale = Vector3.Lerp(visualScale, target, 1f - Mathf.Exp(-sharp * dt));
            squashAmount = press;
        }

        static Vector3 Flat(float y)
        {
            y = Mathf.Clamp(y, 0.38f, 1.65f);
            float wide = 1f / Mathf.Sqrt(y);
            return new Vector3(wide, y, wide);
        }

        static Vector3 StretchForward(float length)
        {
            length = Mathf.Clamp(length, 1f, 1.7f);
            float narrow = 1f / Mathf.Sqrt(length);
            return new Vector3(narrow, narrow, length);
        }

        bool CanDash()
        {
            return CanUseDash && dashRemaining <= 0f && dashCooldownLeft <= 0f;
        }

        void UpdateCharge(Keyboard keyboard, float dt)
        {
            if (Locked || (!NetworkDriven && keyboard == null) || !CanUseDash)
            {
                charging = false; dropToDash=false; dashRemaining=0;
                return;
            }

            bool held = NetworkDriven ? NetworkShift : keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            bool pressed = NetworkDriven ? NetworkShift && !previousShift : keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame;

            if (!charging)
            {
                if (pressed && CanDash())
                {
                    charging = true;
                    chargeTime = 0f;
                }

                return;
            }

            if (held)
            {
                chargeTime = Mathf.Min(chargeTime + dt, Mathf.Max(0f, dashChargeTime));
                if (ChargeFull())
                {
                    charging = false;
                    if (airborne) dropToDash = true;
                    else BeginDash();
                }
                return;
            }

            charging = false;
            if (!ChargeFull())
            {
                dropToDash = false;
                return;
            }

            if (airborne)
            {
                dropToDash = true;
                return;
            }

            BeginDash();
        }

        bool ChargeFull()
        {
            return dashChargeTime <= 0.0001f || chargeTime >= dashChargeTime - 0.0001f;
        }

        void BeginDash()
        {
            dropToDash = false;
            charging = false;
            if (!CanDash() || !ChargeFull())
                return;

            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return;

            DashSerial++; DashedThisFrame=true;
            dashDirection = forward.normalized;
            dashRemaining = Mathf.Max(0f, OnFire ? dashDistance * .56f : dashDistance);
            fovKick = dashFovKick;
        }

        void ApplyFov()
        {
            if (viewCamera == null && cameraTransform != null)
                viewCamera = cameraTransform.GetComponent<Camera>();
            if (viewCamera == null)
                return;

            if (!fovReady)
            {
                restFov = viewCamera.fieldOfView;
                fovReady = true;
            }

            float target = dashRemaining > 0f ? fovKick : 0f;
            float sharpness = dashRemaining > 0f ? 28f : dashFovRecover;
            float blend = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
            fovOffset = Mathf.Lerp(fovOffset, target, blend);
            viewCamera.fieldOfView = restFov + fovOffset;
        }

        float ChargeAmount()
        {
            if (dashChargeTime <= 0.0001f)
                return 1f;

            return Mathf.Clamp01(chargeTime / dashChargeTime);
        }

        Vector3 HorizontalVelocity(float dt)
        {
            if (dashRemaining <= 0f)
                return planar;

            float duration = Mathf.Max(dashDuration, 0.0001f);
            float speed = (OnFire ? dashDistance * .56f : dashDistance) / duration;
            float step = Mathf.Min(dashRemaining, speed * dt);
            dashRemaining -= step;
            if (dashRemaining <= 0f)
            {
                dashRemaining = 0f;
                dashCooldownLeft = dashCooldown;
                dashSettle = 1f;
            }

            return dashDirection * (step / Mathf.Max(dt, 0.0001f));
        }

        float HoverBob()
        {
            float t = Time.time;
            float wave = Mathf.Sin(t * hoverFrequency * Mathf.PI * 2f + wavePhase);
            float slow = Mathf.Sin(t * hoverFrequency * 0.37f * Mathf.PI * 2f + wavePhase * 1.7f);
            float wobble = Mathf.PerlinNoise(noiseSeed, t * 0.15f) * 2f - 1f;
            return (wave * 0.62f + slow * 0.23f + wobble * 0.15f) * hoverAmplitude;
        }

        bool TryGetGround(out float groundY)
        {
            groundY = 0f;
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
            float closest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTransform = hits[i].transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                    continue;
                if (hits[i].distance >= closest)
                    continue;

                closest = hits[i].distance;
                groundY = hits[i].point.y;
                found = true;
            }

            return found;
        }

        Vector3 PullOutOfWalls(Vector3 focus, Vector3 desired)
        {
            Vector3 offset = desired - focus;
            float length = offset.magnitude;
            if (length < 0.001f)
                return desired;

            Vector3 direction = offset / length;
            float start = 0.02f;
            for (int i = 0; i < 8 && start < length; i++)
            {
                if (!InsideSelf(focus + direction * start))
                    break;
                start += 0.08f;
            }

            Vector3 resolved = desired;
            if (start < length)
            {
                Vector3 origin = focus + direction * start;
                float travel = length - start;
                float nearest = travel;
                int count = Physics.SphereCastNonAlloc(origin, collisionRadius, direction, cameraHits, travel, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    if (IsSelf(cameraHits[i].transform) || cameraHits[i].distance >= nearest)
                        continue;
                    nearest = cameraHits[i].distance;
                    resolved = origin + direction * Mathf.Max(0f, cameraHits[i].distance - 0.04f);
                }
            }

            if (InsideForeign(resolved))
            {
                Vector3 clear = focus;
                Vector3 blocked = resolved;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 mid = (clear + blocked) * 0.5f;
                    if (InsideForeign(mid))
                        blocked = mid;
                    else
                        clear = mid;
                }
                resolved = clear;
            }

            const float margin = 0.4f;
            Vector3 floorProbe = new Vector3(resolved.x, focus.y, resolved.z);
            int floors = Physics.RaycastNonAlloc(floorProbe, Vector3.down, cameraHits, 6f, ~0, QueryTriggerInteraction.Ignore);
            float floorY = float.NegativeInfinity;
            for (int i = 0; i < floors; i++)
            {
                if (IsSelf(cameraHits[i].transform) || cameraHits[i].normal.y < 0.55f)
                    continue;
                if (cameraHits[i].point.y < focus.y && cameraHits[i].point.y > floorY)
                    floorY = cameraHits[i].point.y;
            }
            if (floorY > float.NegativeInfinity && resolved.y < floorY + margin)
                resolved.y = floorY + margin;

            Vector3 ceilingProbe = new Vector3(resolved.x, Mathf.Min(resolved.y, focus.y), resolved.z);
            if (Physics.Raycast(ceilingProbe, Vector3.up, out RaycastHit ceiling, 8f, ~0, QueryTriggerInteraction.Ignore)
                && !IsSelf(ceiling.transform) && ceiling.normal.y < -0.45f && ceiling.point.y > focus.y + 1f)
            {
                float cap = ceiling.point.y - margin;
                if (resolved.y > cap)
                    resolved.y = cap;
            }
            return resolved;
        }

        bool IsSelf(Transform hitTransform)
        {
            return hitTransform == transform || hitTransform.IsChildOf(transform);
        }

        bool InsideSelf(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point, 0.02f, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (overlapBuffer[i] != null && IsSelf(overlapBuffer[i].transform))
                    return true;
            }
            return false;
        }

        bool InsideForeign(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point, collisionRadius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (overlapBuffer[i] == null)
                    continue;
                Transform hitTransform = overlapBuffer[i].transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                    continue;
                return true;
            }
            return false;
        }
    }
}
