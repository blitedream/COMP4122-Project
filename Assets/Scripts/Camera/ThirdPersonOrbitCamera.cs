using UnityEngine;

public class ThirdPersonOrbitCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] Transform target;
    [SerializeField] string fallbackTargetName = "tomato";
    [SerializeField] Vector3 lookAtOffset = new Vector3(0f, 0.6f, 0f);

    [Header("Orbit")]
    [SerializeField] float distance = 18f;
    [SerializeField] float minDistance = 6f;
    [SerializeField] float maxDistance = 40f;
    [SerializeField] float minPitch = 8f;
    [SerializeField] float maxPitch = 70f;
    [SerializeField] float mouseSensitivity = 3f;
    [SerializeField] float scrollSensitivity = 8f;
    [SerializeField] bool invertY;

    [Header("Follow")]
    [SerializeField] float positionDamp = 12f;
    [SerializeField] float collisionRadius = 0.35f;
    [SerializeField] LayerMask collisionMask = ~0;

    [Header("Cursor")]
    [SerializeField] bool lockCursor = true;

    float yaw;
    float pitch = 22f;
    bool boundByOwner;
    SphereCollider targetSphere;

    void SetMouseLook(bool enabled)
    {
        Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !enabled;
    }

    public void Follow(Transform player)
    {
        target = player;
        targetSphere = player.GetComponent<SphereCollider>();
        boundByOwner = true;
        if (TomatoNet.KitchenSession.Instance != null) { yaw=180; pitch=28; distance=14; }
        if (Application.isFocused && lockCursor) SetMouseLook(true);
    }

    void Start()
    {
        if (target == null)
        {
            GameObject found = GameObject.Find(fallbackTargetName);
            if (found != null)
                target = found.transform;
        }

        if (target != null && !boundByOwner)
        {
            targetSphere = target.GetComponent<SphereCollider>();
            Vector3 offset = transform.position - target.position;
            if (offset.sqrMagnitude > 0.01f)
            {
                yaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
                pitch = Mathf.Clamp(22f, minPitch, maxPitch);
            }
        }

        if (lockCursor && target != null && TomatoNet.KitchenSession.Instance == null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void LateUpdate()
    {
        if (target == null)
        {
            if (boundByOwner) { SetMouseLook(false); boundByOwner=false; }
            return;
        }

        if (Application.isFocused && Input.GetKeyDown(KeyCode.Escape))
        {
            SetMouseLook(false);
        }
        else if (Application.isFocused && lockCursor && Input.GetMouseButtonDown(1) && Cursor.lockState != CursorLockMode.Locked)
        {
            SetMouseLook(true);
        }

        if (Application.isFocused && (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1)))
        {
            // Wrap, never clamp, horizontal orbit. The food's rolling rotation is not used.
            yaw = Mathf.Repeat(yaw + Input.GetAxis("Mouse X") * mouseSensitivity, 360f);
            float pitchDelta = Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch += invertY ? pitchDelta : -pitchDelta;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            distance = Mathf.Clamp(distance - Input.GetAxis("Mouse ScrollWheel") * scrollSensitivity, minDistance, maxDistance);
        }

        Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 focus = (targetSphere != null ? target.TransformPoint(targetSphere.center) : target.position) + lookAtOffset;
        Vector3 desired = focus + orbit * new Vector3(0f, 0f, -distance);
        desired = ResolveCollision(focus, desired, GetTargetClearance());

        transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-positionDamp * Time.deltaTime));
        transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
    }

    void OnApplicationFocus(bool focused) { if (!focused && boundByOwner) SetMouseLook(false); }
    void OnDisable() { if (boundByOwner) SetMouseLook(false); }

    Vector3 ResolveCollision(Vector3 focus, Vector3 desired, float startOffset)
    {
        Vector3 toCamera = desired - focus;
        float length = toCamera.magnitude;
        if (length < 0.001f)
            return desired;

        Vector3 direction = toCamera / length;
        float travel = Mathf.Max(0.01f, length - startOffset);
        Vector3 origin = focus + direction * startOffset;

        if (Physics.SphereCast(origin, collisionRadius, direction, out RaycastHit hit, travel, collisionMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform == target || hit.transform.IsChildOf(target))
                return desired;

            return hit.point + hit.normal * collisionRadius;
        }

        return desired;
    }

    float GetTargetClearance()
    {
        SphereCollider sphere = target.GetComponent<SphereCollider>();
        if (sphere == null)
            return 1.2f;

        Vector3 scale = target.lossyScale;
        float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        return sphere.radius * maxScale + 0.4f;
    }
}
