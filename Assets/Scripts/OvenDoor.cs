using UnityEngine;

[DefaultExecutionOrder(30)]
public class OvenDoor : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("留空则自动用父物体 kaoxiang。")]
    public Transform oven;

    [Header("开关门")]
    [Tooltip("顶着门往关上转的角速度（度/秒）。")]
    public float closeSpeed = 80f;
    [Tooltip("松开后门弹回打开的角速度（度/秒）。")]
    public float openSpeed = 70f;
    [Tooltip("门周围额外加厚的判定，避免刚碰上就丢碰撞。")]
    public float pushPadding = 1.2f;
    [Tooltip("门前方再伸出的判定厚度。")]
    public float pushDepth = 3.5f;
    [Tooltip("离开判定后过多久才开始弹回。")]
    public float pushLinger = 0.4f;
    [Tooltip("关上门后保持关闭的秒数。")]
    public float closedHoldSeconds = 60f;
    [Tooltip("如果往反方向关，勾上。")]
    public bool flipCloseDirection;
    [Tooltip("留空则自动选更靠近烤箱的那条竖边当铰链。")]
    public Transform customHinge;

    [Header("计时显示")]
    public Vector3 timerOffset = new Vector3(0f, -2f, 0f);
    public float timerSize = 0.45f;

    static readonly Collider[] OverlapHits = new Collider[16];

    Transform _pivot;
    public Transform NetworkTarget => _pivot;
    public float NetworkTimer { get => _locked ? _lockTimer : 0f; set { _lockTimer = value; _locked = value > 0; } }
    Rigidbody _pivotBody;
    BoxCollider _doorCollider;
    Quaternion _openLocal;
    Quaternion _closedLocal;
    float _closeAngle = 90f;
    float _blend;
    float _lockTimer;
    bool _locked;
    bool _pushing;
    float _pushHold;
    TextMesh _timerText;
    Transform _timerRoot;

    void Awake()
    {
        if (oven == null)
            oven = transform.parent;

        _doorCollider = GetComponent<BoxCollider>();
        SetupHinge();
        SetupTimer();
    }

    void SetupHinge()
    {
        Transform uniformParent = FindUniformScaleParent(transform.parent);
        Vector3 hinge = customHinge != null ? customHinge.position : FindHingeNearOven();

        var go = new GameObject(gameObject.name + "_Hinge");
        _pivot = go.transform;
        _pivot.SetParent(uniformParent, true);
        _pivot.position = hinge;
        _pivot.rotation = oven != null ? oven.rotation : Quaternion.identity;
        _pivot.localScale = Vector3.one;
        transform.SetParent(_pivot, true);

        _openLocal = _pivot.localRotation;
        Vector3 doorNormal = Vector3.ProjectOnPlane(transform.TransformDirection(Vector3.forward), Vector3.up);
        Vector3 ovenNormal = Vector3.ProjectOnPlane(oven != null ? oven.forward : Vector3.forward, Vector3.up);
        if (doorNormal.sqrMagnitude < 0.0001f)
            doorNormal = Vector3.forward;
        if (ovenNormal.sqrMagnitude < 0.0001f)
            ovenNormal = Vector3.forward;

        doorNormal.Normalize();
        ovenNormal.Normalize();
        if (Vector3.Dot(doorNormal, ovenNormal) < Vector3.Dot(doorNormal, -ovenNormal))
            ovenNormal = -ovenNormal;

        float angle = Vector3.SignedAngle(doorNormal, ovenNormal, Vector3.up);
        if (Mathf.Abs(angle) < 1f)
            angle = flipCloseDirection ? -35f : 35f;
        if (flipCloseDirection)
            angle = -angle;
        _closeAngle = Mathf.Max(1f, Mathf.Abs(angle));

        Quaternion closedWorld = Quaternion.AngleAxis(angle, Vector3.up) * _pivot.rotation;
        _closedLocal = _pivot.parent != null
            ? Quaternion.Inverse(_pivot.parent.rotation) * closedWorld
            : closedWorld;

        _pivotBody = _pivot.gameObject.AddComponent<Rigidbody>();
        _pivotBody.isKinematic = true;
        _pivotBody.useGravity = false;
        _pivotBody.interpolation = RigidbodyInterpolation.Interpolate;
        _pivotBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var relay = _pivot.gameObject.AddComponent<OvenDoorCollisionRelay>();
        relay.door = this;
    }

    Vector3 FindHingeNearOven()
    {
        Vector3 left = transform.TransformPoint(new Vector3(-0.5f, 0f, 0f));
        Vector3 right = transform.TransformPoint(new Vector3(0.5f, 0f, 0f));
        Vector3 ovenPos = oven != null ? oven.position : transform.position;
        return (left - ovenPos).sqrMagnitude <= (right - ovenPos).sqrMagnitude ? left : right;
    }

    void SetupTimer()
    {
        var root = new GameObject("OvenTimer");
        _timerRoot = root.transform;
        _timerRoot.SetParent(null);

        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" }, 64);
        _timerText = root.AddComponent<TextMesh>();
        _timerText.font = font;
        _timerText.fontSize = 64;
        _timerText.characterSize = timerSize;
        _timerText.anchor = TextAnchor.MiddleCenter;
        _timerText.alignment = TextAlignment.Center;
        _timerText.color = new Color(1f, 0.92f, 0.25f, 1f);
        _timerText.text = "烤箱：01:00";

        var renderer = root.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            if (font != null && font.material != null)
                renderer.sharedMaterial = font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        root.SetActive(false);
    }

    void FixedUpdate()
    {
        if (!TomatoNet.KitchenSession.Simulate) return;
        if (!_locked && ( _pushing || IsNearDoor()))
            _pushHold = pushLinger;
        else
            _pushHold = Mathf.Max(0f, _pushHold - Time.fixedDeltaTime);

        _pushing = false;
        bool pushing = _pushHold > 0f && !_locked;

        if (_locked)
        {
            _lockTimer -= Time.fixedDeltaTime;
            if (_lockTimer <= 0f)
                _locked = false;
        }
        else
        {
            float target = pushing ? 1f : 0f;
            float deg = pushing ? closeSpeed : openSpeed;
            _blend = Mathf.MoveTowards(_blend, target, deg / _closeAngle * Time.fixedDeltaTime);
            if (_blend >= 0.995f)
            {
                _blend = 1f;
                _locked = true;
                _lockTimer = closedHoldSeconds;
            }
        }

        Quaternion nextLocal = Quaternion.Slerp(_openLocal, _closedLocal, _blend);
        Quaternion nextWorld = _pivot.parent != null
            ? _pivot.parent.rotation * nextLocal
            : nextLocal;
        _pivotBody.MoveRotation(nextWorld);
    }

    void LateUpdate()
    {
        if (_timerRoot == null)
            return;

        bool show = _locked && _lockTimer > 0f;
        if (_timerRoot.gameObject.activeSelf != show)
            _timerRoot.gameObject.SetActive(show);

        if (!show)
            return;

        int seconds = Mathf.CeilToInt(_lockTimer);
        int minutes = seconds / 60;
        int remain = seconds % 60;
        _timerText.text = $"烤箱：{minutes:00}:{remain:00}";
        PlaceTimer();
    }

    void PlaceTimer()
    {
        Bounds bounds = OvenWorldBounds();
        _timerRoot.position = bounds.center + Vector3.up * (bounds.extents.y - 1f) + timerOffset;
        _timerText.characterSize = timerSize;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Vector3 toTimer = _timerRoot.position - cam.transform.position;
        if (toTimer.sqrMagnitude > 0.001f)
            _timerRoot.rotation = Quaternion.LookRotation(toTimer, Vector3.up);
    }

    Bounds OvenWorldBounds()
    {
        if (oven != null)
        {
            var renderers = oven.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    bounds.Encapsulate(renderers[i].bounds);
                return bounds;
            }
        }

        return new Bounds(transform.position + Vector3.up * 8f, Vector3.one * 8f);
    }

    void OnCollisionStay(Collision collision)
    {
        HandleCollision(collision);
    }

    public void HandleCollision(Collision collision)
    {
        if (_locked)
            return;
        if (!TryGetPlayer(collision.collider, collision.rigidbody, out _, out _))
            return;

        _pushing = true;
        _pushHold = pushLinger;
    }

    bool IsNearDoor()
    {
        if (_doorCollider == null)
            return false;

        Transform door = _doorCollider.transform;
        Vector3 half = Vector3.Scale(_doorCollider.size * 0.5f, door.lossyScale);
        half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
        half += Vector3.one * pushPadding;

        int thinAxis = 0;
        if (half.y < half[thinAxis])
            thinAxis = 1;
        if (half.z < half[thinAxis])
            thinAxis = 2;
        half[thinAxis] += pushDepth * 0.5f;

        int count = Physics.OverlapBoxNonAlloc(
            door.TransformPoint(_doorCollider.center),
            half,
            OverlapHits,
            door.rotation,
            ~0,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (TryGetPlayer(OverlapHits[i], OverlapHits[i].attachedRigidbody, out _, out _))
                return true;
        }

        return false;
    }

    static bool TryGetPlayer(Collider col, Rigidbody rb, out Rigidbody player, out RollingPlayerController motor)
    {
        player = null;
        motor = null;
        if (col == null)
            return false;

        motor = col.GetComponentInParent<RollingPlayerController>();
        if (motor == null)
            return false;

        player = rb != null ? rb : motor.Body;
        return player != null;
    }

    static Transform FindUniformScaleParent(Transform start)
    {
        Transform current = start;
        while (current != null)
        {
            Vector3 scale = current.lossyScale;
            float x = Mathf.Abs(scale.x);
            if (Mathf.Abs(x - Mathf.Abs(scale.y)) < 0.001f && Mathf.Abs(x - Mathf.Abs(scale.z)) < 0.001f)
                return current;
            current = current.parent;
        }

        return null;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 hinge = customHinge != null ? customHinge.position : FindHingeNearOven();
        Gizmos.color = new Color(1f, 0.75f, 0.2f, 0.95f);
        Gizmos.DrawWireSphere(hinge, 1.4f);
        Gizmos.DrawLine(hinge, hinge + Vector3.up * 8f);
    }
}

public class OvenDoorCollisionRelay : MonoBehaviour
{
    [HideInInspector] public OvenDoor door;

    void OnCollisionStay(Collision collision)
    {
        if (door != null)
            door.HandleCollision(collision);
    }
}
