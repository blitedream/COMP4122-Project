using UnityEngine;

[DefaultExecutionOrder(25)]
public class SquashableBottle : MonoBehaviour
{
    [Header("跳上瓶身")]
    [Tooltip("必须先跳起来，再落到瓶顶，才会开始变扁。侧面撞不算。")]
    public bool mustJumpOn = true;
    [Tooltip("还在往上跳时不算定上。")]
    public float maxLandingUpwardSpeed = 1.2f;
    [Tooltip("落地区在瓶顶的世界宽度。")]
    public float landingWidth = 5f;
    [Tooltip("落地区从瓶顶往上伸出的高度。")]
    public float landingHeight = 2.2f;
    [Tooltip("落地区沿瓶身的世界长度。0 表示跟瓶身差不多。")]
    public float landingLength;

    [Header("形变")]
    [Range(0.05f, 0.95f)]
    [Tooltip("踩住不放时的最低高度比例。0.2 表示压到原来的 20%。")]
    public float minHeightPercent = 0.25f;
    [Tooltip("踩上去后变扁的速度。")]
    public float squashSpeed = 1.4f;
    [Tooltip("离开后恢复的速度。")]
    public float recoverSpeed = 2.2f;

    static readonly Collider[] OverlapHits = new Collider[16];

    BoxCollider _landingPad;
    Vector3 _originPos;
    Vector3 _originScale;
    Vector3 _originBottomLocal;
    Vector3 _originBottomWorld;
    int _upAxis;
    float _squash;
    bool _mounted;
    bool _hadAirTime;
    float _lastTopY;
    Rigidbody _player;
    RollingPlayerController _motor;

    void Awake()
    {
        _originPos = transform.position;
        _originScale = transform.localScale;
        _upAxis = DominantAxis(transform.InverseTransformDirection(Vector3.up));

        Bounds bounds = WorldBounds();
        _originBottomWorld = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        _originBottomLocal = transform.InverseTransformPoint(_originBottomWorld);
        _lastTopY = bounds.max.y;

        CreateLandingPad();
    }

    void CreateLandingPad()
    {
        var go = new GameObject("BottleLandingPad");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.identity;

        Vector3 upLocal = transform.InverseTransformDirection(Vector3.up);
        Vector3 localPos = Vector3.zero;
        localPos[_upAxis] = 0.5f * Mathf.Sign(upLocal[_upAxis]);
        go.transform.localPosition = localPos;

        _landingPad = go.AddComponent<BoxCollider>();
        _landingPad.isTrigger = true;
        FitLandingPad();
    }

    void FitLandingPad()
    {
        Vector3 lossy = transform.lossyScale;
        int axisA = (_upAxis + 1) % 3;
        int axisB = (_upAxis + 2) % 3;
        int thinAxis = Mathf.Abs(lossy[axisA]) <= Mathf.Abs(lossy[axisB]) ? axisA : axisB;
        int longAxis = thinAxis == axisA ? axisB : axisA;

        Vector3 size = Vector3.one;
        size[_upAxis] = landingHeight / Mathf.Max(0.0001f, Mathf.Abs(lossy[_upAxis]));
        size[thinAxis] = landingWidth / Mathf.Max(0.0001f, Mathf.Abs(lossy[thinAxis]));
        float along = landingLength > 0.01f ? landingLength : Mathf.Abs(lossy[longAxis]);
        size[longAxis] = along / Mathf.Max(0.0001f, Mathf.Abs(lossy[longAxis]));

        _landingPad.size = size;
        _landingPad.center = Vector3.zero;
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
        float speed = occupied ? squashSpeed : recoverSpeed;
        _squash = Mathf.MoveTowards(_squash, target, speed * Time.fixedDeltaTime);

        ApplySquash(_squash);
        RidePlayerIfNeeded(occupied);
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

        if (player.linearVelocity.y > maxLandingUpwardSpeed)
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

    void ApplySquash(float amount)
    {
        float heightMul = Mathf.Lerp(1f, minHeightPercent, amount);
        Vector3 scale = _originScale;
        float originVolume = Mathf.Abs(_originScale.x * _originScale.y * _originScale.z);
        scale[_upAxis] = _originScale[_upAxis] * heightMul;

        float remaining = originVolume / Mathf.Max(0.0001f, Mathf.Abs(scale[_upAxis]));
        int axisA = (_upAxis + 1) % 3;
        int axisB = (_upAxis + 2) % 3;
        float pair = Mathf.Max(0.0001f, Mathf.Abs(_originScale[axisA] * _originScale[axisB]));
        float bulge = Mathf.Sqrt(remaining / pair);
        scale[axisA] = _originScale[axisA] * bulge;
        scale[axisB] = _originScale[axisB] * bulge;

        transform.position = _originPos;
        transform.localScale = scale;

        Vector3 bottomNow = transform.TransformPoint(_originBottomLocal);
        transform.position = _originPos + (_originBottomWorld - bottomNow);
    }

    void RidePlayerIfNeeded(bool occupied)
    {
        float top = WorldBounds().max.y;
        float delta = top - _lastTopY;
        _lastTopY = top;

        if (!occupied || _player == null)
            return;

        _player.MovePosition(_player.position + Vector3.up * delta);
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

    Bounds WorldBounds()
    {
        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                    continue;
                b.Encapsulate(renderers[i].bounds);
            }

            return b;
        }

        var cols = GetComponentsInChildren<Collider>();
        if (cols.Length > 0)
            return cols[0].bounds;

        return new Bounds(transform.position, Vector3.one);
    }

    void OnDrawGizmosSelected()
    {
        if (_landingPad == null)
            return;

        Matrix4x4 matrix = _landingPad.transform.localToWorldMatrix
            * Matrix4x4.TRS(_landingPad.center, Quaternion.identity, _landingPad.size);
        Gizmos.color = new Color(0.35f, 1f, 0.45f, 0.3f);
        Gizmos.matrix = matrix;
        Gizmos.DrawCube(Vector3.zero, Vector3.one);
        Gizmos.color = new Color(0.35f, 1f, 0.45f, 0.9f);
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
    }
}
