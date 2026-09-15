using UnityEngine;

[DefaultExecutionOrder(20)]
public class ChopperKnife : MonoBehaviour
{
    [Header("姿态")]
    [Tooltip("挂脚本时刀是水平的。开局会绕左端支点抬起这个角度，作为默认状态。")]
    public float raiseAngle = 45f;
    [Tooltip("绕世界 Z 抬起。勾选后改抬另一侧（如果默认是往下抬，就勾上）。")]
    public bool flipRaiseDirection;
    [Tooltip("留空则自动用包围盒最左端当支点。")]
    public Transform customPivot;

    [Header("速度")]
    [Tooltip("人站上去后，转到水平的角速度（度/秒）。")]
    public float dropSpeed = 90f;
    [Tooltip("人离开后，抬回默认状态的角速度（度/秒）。")]
    public float raiseSpeed = 70f;

    [Header("跳上刀面")]
    [Tooltip("必须先跳起来，再落到刀顶的落地区，刀才会压下去。侧面撞不算。")]
    public bool mustJumpOn = true;
    [Tooltip("还在往上跳时不算定上。落地或开始下落才算。")]
    public float maxLandingUpwardSpeed = 1.2f;
    [Tooltip("落地区在刀顶的世界宽度。刀很薄时要够西红柿站住。")]
    public float landingWidth = 4f;
    [Tooltip("落地区厚度，从刀顶往上伸出的高度。")]
    public float landingHeight = 2.2f;
    [Tooltip("落地区沿刀身的世界长度。0 表示跟刀一样长。")]
    public float landingLength;

    static readonly Collider[] OverlapHits = new Collider[16];

    Transform _pivot;
    public Transform NetworkTarget => _pivot;
    Rigidbody _pivotBody;
    BoxCollider _landingPad;
    Quaternion _raisedLocal;
    Quaternion _flatLocal;
    float _blend;
    bool _mounted;
    bool _hadAirTime;
    Rigidbody _player;
    RollingPlayerController _motor;

    void Awake()
    {
        SetupPivot();
        CreateLandingPad();

        Quaternion flatWorld = _pivot.rotation;
        float signed = (flipRaiseDirection ? 1f : -1f) * Mathf.Abs(raiseAngle);
        Quaternion raisedWorld = Quaternion.AngleAxis(signed, Vector3.forward) * flatWorld;
        _flatLocal = ToLocal(flatWorld);
        _raisedLocal = ToLocal(raisedWorld);
        _blend = 0f;
        _pivot.localRotation = _raisedLocal;
        SetupPivotBody();
    }

    void SetupPivotBody()
    {
        _pivotBody = _pivot.GetComponent<Rigidbody>();
        if (_pivotBody == null)
            _pivotBody = _pivot.gameObject.AddComponent<Rigidbody>();

        _pivotBody.isKinematic = true;
        _pivotBody.useGravity = false;
        _pivotBody.interpolation = RigidbodyInterpolation.Interpolate;
        _pivotBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    void SetupPivot()
    {
        Transform uniformParent = FindUniformScaleParent(transform.parent);

        if (customPivot != null)
        {
            _pivot = customPivot;
            if (_pivot.parent != uniformParent)
                _pivot.SetParent(uniformParent, true);
            if (transform.parent != _pivot)
                transform.SetParent(_pivot, true);
            return;
        }

        Bounds b = WorldBounds();
        Vector3 pivotWorld = new Vector3(b.min.x, b.center.y, b.center.z);
        var go = new GameObject(gameObject.name + "_Pivot");
        _pivot = go.transform;
        _pivot.SetParent(uniformParent, true);
        _pivot.position = pivotWorld;
        _pivot.rotation = Quaternion.identity;
        _pivot.localScale = Vector3.one;
        transform.SetParent(_pivot, true);
    }

    void CreateLandingPad()
    {
        var go = new GameObject("KnifeLandingPad");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.identity;

        Vector3 upLocal = transform.InverseTransformDirection(Vector3.up);
        int axis = DominantAxis(upLocal);
        Vector3 localPos = Vector3.zero;
        localPos[axis] = 0.5f * Mathf.Sign(upLocal[axis]);
        go.transform.localPosition = localPos;

        _landingPad = go.AddComponent<BoxCollider>();
        _landingPad.isTrigger = true;
        FitLandingPad(axis);
    }

    void FitLandingPad(int upAxis)
    {
        Vector3 lossy = transform.lossyScale;
        int axisA = (upAxis + 1) % 3;
        int axisB = (upAxis + 2) % 3;
        int thinAxis = Mathf.Abs(lossy[axisA]) <= Mathf.Abs(lossy[axisB]) ? axisA : axisB;
        int longAxis = thinAxis == axisA ? axisB : axisA;

        Vector3 size = Vector3.one;
        size[upAxis] = landingHeight / Mathf.Max(0.0001f, Mathf.Abs(lossy[upAxis]));
        size[thinAxis] = landingWidth / Mathf.Max(0.0001f, Mathf.Abs(lossy[thinAxis]));
        float along = landingLength > 0.01f ? landingLength : Mathf.Abs(lossy[longAxis]);
        size[longAxis] = along / Mathf.Max(0.0001f, Mathf.Abs(lossy[longAxis]));

        _landingPad.size = size;
        _landingPad.center = Vector3.zero;
    }

    static int DominantAxis(Vector3 local)
    {
        int axis = 0;
        float best = Mathf.Abs(local.x);
        if (Mathf.Abs(local.y) > best)
        {
            axis = 1;
            best = Mathf.Abs(local.y);
        }

        if (Mathf.Abs(local.z) > best)
            axis = 2;

        return axis;
    }

    static Transform FindUniformScaleParent(Transform start)
    {
        Transform current = start;
        while (current != null)
        {
            if (IsUniformScale(current.lossyScale))
                return current;
            current = current.parent;
        }

        return null;
    }

    static bool IsUniformScale(Vector3 scale)
    {
        float x = Mathf.Abs(scale.x);
        return Mathf.Abs(x - Mathf.Abs(scale.y)) < 0.001f
            && Mathf.Abs(x - Mathf.Abs(scale.z)) < 0.001f;
    }

    Quaternion ToLocal(Quaternion world)
    {
        if (_pivot.parent == null)
            return world;
        return Quaternion.Inverse(_pivot.parent.rotation) * world;
    }

    void FixedUpdate()
    {
        if (!TomatoNet.KitchenSession.Simulate) return;
        if (_motor == null)
            _motor = FindObjectOfType<RollingPlayerController>();

        if (_motor != null && (!_motor.IsGroundedOnSurface || _motor.IsJumping))
            _hadAirTime = true;

        bool occupied = EvaluateLanding();

        float target = occupied ? 1f : 0f;
        float span = Mathf.Max(1f, Mathf.Abs(raiseAngle));
        float deg = occupied ? dropSpeed : raiseSpeed;
        Quaternion oldRot = _pivot.rotation;
        _blend = Mathf.MoveTowards(_blend, target, deg / span * Time.fixedDeltaTime);

        Quaternion nextLocal = Quaternion.Slerp(_raisedLocal, _flatLocal, _blend);
        Quaternion nextWorld = _pivot.parent != null
            ? _pivot.parent.rotation * nextLocal
            : nextLocal;

        if (_pivotBody != null)
            _pivotBody.MoveRotation(nextWorld);
        else
            _pivot.localRotation = nextLocal;

        if (occupied && _player != null)
            RidePlayer(oldRot, nextWorld);
    }

    bool EvaluateLanding()
    {
        if (!TryGetLandedPlayer(out Rigidbody player, out RollingPlayerController motor))
        {
            _mounted = false;
            _player = null;
            if (_motor != null && _motor.IsGroundedOnSurface && !_motor.IsJumping)
                _hadAirTime = false;
            return false;
        }

        if (motor.IsJumping && player.linearVelocity.y > maxLandingUpwardSpeed)
            return _mounted;

        bool descendingOrSettled = player.linearVelocity.y <= maxLandingUpwardSpeed;
        if (!descendingOrSettled)
            return _mounted;

        if (mustJumpOn && !_mounted && !motor.HadAirTime && !_hadAirTime)
            return false;

        _mounted = true;
        _player = player;
        return true;
    }

    bool TryGetLandedPlayer(out Rigidbody player, out RollingPlayerController motor)
    {
        player = null;
        motor = null;
        if (_landingPad == null)
            return false;

        Transform pad = _landingPad.transform;
        int count = Physics.OverlapBoxNonAlloc(
            pad.TransformPoint(_landingPad.center),
            Vector3.Scale(_landingPad.size * 0.5f, pad.lossyScale),
            OverlapHits,
            pad.rotation,
            ~0,
            QueryTriggerInteraction.Collide);

        for (int i = 0; i < count; i++)
        {
            if (!TryGetPlayer(OverlapHits[i], OverlapHits[i].attachedRigidbody, out player, out motor))
                continue;
            if (player.position.y < _landingPad.bounds.min.y)
                continue;

            return true;
        }

        player = null;
        motor = null;
        return false;
    }

    void RidePlayer(Quaternion oldRot, Quaternion newRot)
    {
        Quaternion delta = newRot * Quaternion.Inverse(oldRot);
        Vector3 rel = _player.position - _pivot.position;
        _player.MovePosition(_pivot.position + delta * rel);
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

    Bounds WorldBounds()
    {
        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        var cols = GetComponentsInChildren<Collider>();
        if (cols.Length > 0)
        {
            Bounds b = cols[0].bounds;
            for (int i = 1; i < cols.Length; i++)
                b.Encapsulate(cols[i].bounds);
            return b;
        }

        return new Bounds(transform.position, Vector3.one);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 p = customPivot != null ? customPivot.position : transform.position;
        if (customPivot == null)
        {
            Bounds b = WorldBounds();
            p = new Vector3(b.min.x, b.center.y, b.center.z);
        }

        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.95f);
        Gizmos.DrawWireSphere(p, 1.2f);
        Gizmos.DrawLine(p, p + Vector3.up * 6f);
        Gizmos.DrawLine(p, p + Vector3.right * 6f);

        if (_landingPad != null)
        {
            Matrix4x4 matrix = _landingPad.transform.localToWorldMatrix
                * Matrix4x4.TRS(_landingPad.center, Quaternion.identity, _landingPad.size);
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.35f);
            Gizmos.matrix = matrix;
            Gizmos.DrawCube(Vector3.zero, Vector3.one);
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.9f);
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        }
    }
}
