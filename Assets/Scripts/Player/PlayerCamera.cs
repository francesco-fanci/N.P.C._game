// N.P.C. (Null Pointer Character) - Third-person orbital camera with collision
using UnityEngine;

public class PlayerCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField, Tooltip("The player Transform this camera orbits around.")]
    private Transform _target;

    [Header("Orbit")]
    [SerializeField, Tooltip("Mouse look sensitivity.")]
    private float _mouseSensitivity = 2.0f;

    [SerializeField, Tooltip("Minimum vertical angle (looking up). Negative = below horizon.")]
    private float _minVerticalAngle = -35f;

    [SerializeField, Tooltip("Maximum vertical angle (looking down towards ground).")]
    private float _maxVerticalAngle = 70f;

    [Header("Framing")]
    [SerializeField, Tooltip("Default distance from the player pivot.")]
    private float _distance = 3.5f;

    [SerializeField, Tooltip("Height offset above the player pivot (shoulder height).")]
    private float _heightOffset = 1.5f;

    [SerializeField, Tooltip("Sideways offset of the look pivot (over-the-shoulder framing). 0 = centred.")]
    private float _shoulderOffset = 0.55f;

    [Header("Collision")]
    [SerializeField, Tooltip("Layers that can block the camera line-of-sight.")]
    private LayerMask _collisionLayers = ~0;

    [SerializeField, Tooltip("Small padding so the camera doesn't sit right on the wall.")]
    private float _collisionPadding = 0.2f;

    [SerializeField, Tooltip("Radius of the SphereCast used for camera collision.")]
    private float _collisionRadius = 0.15f;

    [Header("Smoothing")]
    [SerializeField, Tooltip("How quickly the camera recovers its full distance after a collision pull-in.")]
    private float _distanceRecoverySpeed = 8f;

    private float _yaw;
    private float _pitch;
    private float _currentDistance;

    public float MouseSensitivity
    {
        get => _mouseSensitivity;
        set => _mouseSensitivity = Mathf.Clamp(value, GameSettings.MinSensitivity, GameSettings.MaxSensitivity);
    }

    private void Awake()
    {
        _mouseSensitivity = GameSettings.MouseSensitivity;

        // Auto-enable URP Post-Processing on camera
        var camData = GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (camData != null)
        {
            camData.renderPostProcessing = true;
        }

        // Auto-find player if not assigned
        if (_target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _target = player.transform;
            }
            else
            {
                Debug.LogWarning("[PlayerCamera] No target assigned and no GameObject tagged 'Player' found.", this);
            }
        }

        _currentDistance = _distance;
    }

    private void Start()
    {
        // Lock and hide cursor
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Start from the camera's current facing so it doesn't snap
        Vector3 angles = transform.eulerAngles;
        _yaw = angles.y;
        _pitch = angles.x;

        // Normalise pitch into -180..180 range
        if (_pitch > 180f) _pitch -= 360f;

        // Start slightly above the shoulder so the character never hides the path ahead
        _pitch = Mathf.Clamp(Mathf.Max(_pitch, 12f), _minVerticalAngle, _maxVerticalAngle);
    }

    private void LateUpdate()
    {
        if (_target == null) return;

        HandleRotationInput();
        UpdateCameraPosition();
    }

    // Reads mouse input and updates yaw/pitch with clamping
    private void HandleRotationInput()
    {
        // Only process mouse input when the cursor is locked
        if (Cursor.lockState != CursorLockMode.Locked) return;

        float mouseX = Input.GetAxis("Mouse X") * _mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * _mouseSensitivity;

        _yaw += mouseX;
        _pitch -= mouseY;

        _pitch = Mathf.Clamp(_pitch, _minVerticalAngle, _maxVerticalAngle);
    }

    // Calculates orbit position, checks for collision, and places the camera
    private void UpdateCameraPosition()
    {
        // Desired offset direction from the orbit angles
        Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);

        // Pivot point: player position + height offset, shifted over the right shoulder
        Vector3 headPoint = _target.position + Vector3.up * _heightOffset;
        Vector3 shoulderDir = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
        Vector3 pivot = headPoint + shoulderDir * _shoulderOffset;

        // Keep the shoulder pivot itself out of walls when hugging geometry
        if (Physics.SphereCast(headPoint, _collisionRadius, shoulderDir, out RaycastHit sideHit,
                               _shoulderOffset, _collisionLayers, QueryTriggerInteraction.Ignore))
        {
            pivot = headPoint + shoulderDir * Mathf.Max(sideHit.distance - _collisionPadding, 0f);
        }
        Vector3 desiredOffset = rotation * Vector3.back * _distance;
        Vector3 desiredPosition = pivot + desiredOffset;

        // Collision check — pull camera forward if something is in the way
        float desiredDist = _distance;
        Vector3 directionFromPivot = (desiredPosition - pivot).normalized;
        float castDistance = _distance;

        if (Physics.SphereCast(pivot, _collisionRadius, directionFromPivot,
                               out RaycastHit hit, castDistance, _collisionLayers,
                               QueryTriggerInteraction.Ignore))
        {
            desiredDist = Mathf.Max(hit.distance - _collisionPadding, 0.1f);
        }

        // Smoothly recover toward full distance when no longer blocked
        _currentDistance = Mathf.MoveTowards(_currentDistance, desiredDist,
                                              _distanceRecoverySpeed * Time.deltaTime);

        // If the collision is closer than current, snap immediately so we don't clip through
        if (desiredDist < _currentDistance)
        {
            _currentDistance = desiredDist;
        }

        // Final camera placement
        Vector3 finalPosition = pivot + directionFromPivot * _currentDistance;
        transform.position = finalPosition;
        transform.rotation = rotation;
    }
}
