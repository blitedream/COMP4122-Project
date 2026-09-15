using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(SphereCollider))]
public class RollingPlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Transform cameraTransform;

    [Header("Move")]
    [SerializeField] float moveForce = 80f;
    [SerializeField] float maxSpeed = 18f;
    [SerializeField] float airControl = 0.35f;

    [Header("Roll")]
    [SerializeField] float rollTorque = 12f;
    [SerializeField] float maxAngularSpeed = 25f;

    [Header("Friction")]
    [Range(0f, 2f)] [SerializeField] float dynamicFriction = 0.8f;
    [Range(0f, 2f)] [SerializeField] float staticFriction = 0.9f;
    [SerializeField] float linearDrag = 0.4f;
    [SerializeField] float angularDrag = 0.6f;

    [Header("Gravity")]
    [SerializeField] float gravity = 9.81f;

    [Header("Jump")]
    [SerializeField] float jumpImpulse = 14f;
    [SerializeField] float groundCheckDistance = 0.12f;
    [SerializeField] LayerMask groundMask = ~0;

    [Header("Body")]
    [SerializeField] float mass = 2f;
    [SerializeField] bool autoFitSphereCollider = true;

    static readonly Collider[] GroundHits = new Collider[12];

    Rigidbody body;
    SphereCollider sphere;
    PhysicsMaterial surface;
    bool grounded;
    bool jumping;
    public bool NetworkControlled { get; set; }
    public Vector3 NetworkMove { get; set; }
    public bool NetworkJump { get; set; }
    public bool HadAirTime { get; private set; }

    public bool IsJumping => jumping;
    public bool IsGroundedOnSurface => grounded;
    public Rigidbody Body => body;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        sphere = GetComponent<SphereCollider>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (autoFitSphereCollider)
            FitSphereToMesh();

        surface = new PhysicsMaterial("RollingSurface")
        {
            bounceCombine = PhysicsMaterialCombine.Minimum,
            frictionCombine = PhysicsMaterialCombine.Average,
            bounciness = 0f
        };
        sphere.material = surface;

        ConfigureBody();
        ApplyFriction();
    }

    void OnValidate()
    {
        if (body == null)
            body = GetComponent<Rigidbody>();
        if (sphere == null)
            sphere = GetComponent<SphereCollider>();

        if (body != null)
            ConfigureBody();

        if (surface != null)
            ApplyFriction();
    }

    void Update()
    {
        if (NetworkControlled) return;
        ApplyFriction();

        if (grounded && Input.GetButtonDown("Jump"))
        {
            jumping = true;
            body.AddForce(Vector3.up * jumpImpulse, ForceMode.Impulse);
        }
    }

    void FixedUpdate()
    {
        if (NetworkControlled && !TomatoNet.KitchenSession.Simulate) return;
        grounded = IsGrounded();
        if (!grounded) HadAirTime = true;
        if (NetworkControlled && NetworkJump)
        {
            if (grounded) { jumping = true; HadAirTime = true; body.AddForce(Vector3.up * jumpImpulse, ForceMode.Impulse); }
            NetworkJump = false;
        }
        if (grounded && body.linearVelocity.y <= 0.1f)
            jumping = false;

        body.AddForce(Vector3.down * gravity, ForceMode.Acceleration);

        Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
        Vector3 moveDir = NetworkControlled ? NetworkMove : GetCameraRelativeDirection(input);

        if (moveDir.sqrMagnitude > 0.0001f)
        {
            float forceScale = grounded ? 1f : airControl;
            body.AddForce(moveDir * moveForce * forceScale, ForceMode.Acceleration);

            Vector3 torqueAxis = Vector3.Cross(Vector3.up, moveDir);
            body.AddTorque(torqueAxis * rollTorque * forceScale, ForceMode.Acceleration);
        }

        ClampSpeeds();
    }

    Vector3 GetCameraRelativeDirection(Vector3 input)
    {
        if (input.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        Vector3 forward = Vector3.forward;
        Vector3 right = Vector3.right;

        if (cameraTransform != null)
        {
            forward = cameraTransform.forward;
            right = cameraTransform.right;
            forward.y = 0f;
            right.y = 0f;

            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            if (right.sqrMagnitude < 0.0001f)
                right = Vector3.right;

            forward.Normalize();
            right.Normalize();
        }

        return (forward * input.z + right * input.x).normalized;
    }

    bool IsGrounded()
    {
        Vector3 origin = transform.TransformPoint(sphere.center);
        float worldRadius = sphere.radius * GetMaxAbsScale();
        Vector3 checkPos = origin + Vector3.down * (worldRadius + groundCheckDistance * 0.5f);
        int count = Physics.OverlapSphereNonAlloc(
            checkPos,
            0.25f + groundCheckDistance,
            GroundHits,
            groundMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider hit = GroundHits[i];
            if (hit == null || hit == sphere || hit.transform == transform || hit.transform.IsChildOf(transform))
                continue;

            return true;
        }

        return false;
    }

    void ClampSpeeds()
    {
        Vector3 horizontal = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
        if (horizontal.magnitude > maxSpeed)
        {
            horizontal = horizontal.normalized * maxSpeed;
            body.linearVelocity = new Vector3(horizontal.x, body.linearVelocity.y, horizontal.z);
        }

        if (body.angularVelocity.magnitude > maxAngularSpeed)
            body.angularVelocity = body.angularVelocity.normalized * maxAngularSpeed;
    }

    void ConfigureBody()
    {
        body.mass = Mathf.Max(0.01f, mass);
        body.linearDamping = linearDrag;
        body.angularDamping = angularDrag;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        body.maxAngularVelocity = maxAngularSpeed;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.None;
    }

    void ApplyFriction()
    {
        if (surface == null)
            return;

        surface.dynamicFriction = dynamicFriction;
        surface.staticFriction = staticFriction;
        sphere.material = surface;
    }

    void FitSphereToMesh()
    {
        MeshFilter filter = GetComponentInChildren<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
            return;

        Bounds bounds = filter.sharedMesh.bounds;
        sphere.center = bounds.center;
        sphere.radius = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
    }

    float GetMaxAbsScale()
    {
        Vector3 scale = transform.lossyScale;
        return Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
    }
}
