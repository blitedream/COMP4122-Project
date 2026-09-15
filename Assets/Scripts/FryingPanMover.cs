using UnityEngine;

public class FryingPanMover : MonoBehaviour
{
    [Tooltip("上下移动的幅度。")]
    public float amplitude = 6f;
    [Tooltip("每秒完成多少个来回。1 表示大约一秒上到下再回来一次。")]
    public float frequency = 0.45f;
    [Tooltip("从当前位置再额外抬高的起点偏移。")]
    public float heightOffset;

    Vector3 _origin;
    Rigidbody _body;

    void Awake()
    {
        _origin = transform.position + Vector3.up * heightOffset;
        _body = GetComponent<Rigidbody>();
        if (_body == null)
            _body = gameObject.AddComponent<Rigidbody>();

        _body.isKinematic = true;
        _body.useGravity = false;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
        _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    void FixedUpdate()
    {
        if (!TomatoNet.KitchenSession.Simulate) return;
        float wave = Mathf.Sin(Time.time * frequency * Mathf.PI * 2f);
        Vector3 next = _origin + Vector3.up * (wave * amplitude);
        _body.MovePosition(next);
    }
}
