// N.P.C. (Null Pointer Character) - Player movement controller with jump and coyote time
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Tooltip("Walking speed in m/s.")]
    private float _walkSpeed = 5f;

    [SerializeField, Tooltip("Sprint speed in m/s (Left Shift).")]
    private float _sprintSpeed = 8f;

    [SerializeField, Tooltip("How quickly the character accelerates to target speed.")]
    private float _movementSmoothing = 0.1f;

    [SerializeField, Tooltip("Rate at which the character rotates toward the movement direction (degrees/s).")]
    private float _rotationSpeed = 720f;

    [Header("Gravity & Jump")]
    [SerializeField, Tooltip("Gravity acceleration (negative = downward). -20 gives a snappy feel.")]
    private float _gravity = -20f;

    [SerializeField, Tooltip("Jump height in metres.")]
    private float _jumpHeight = 1.35f;

    [SerializeField, Tooltip("Velocity applied on the frame the character lands to keep it stuck to slopes.")]
    private float _stickToGroundForce = -2f;

    [Header("Coyote Time (\"False Jump\")")]
    [SerializeField, Tooltip("Seconds after leaving a ledge during which the player can still jump.")]
    private float _coyoteTime = 0.2f;

    [Header("Ground Check")]
    [SerializeField, Tooltip("Extra radius for the ground-check SphereCast.")]
    private float _groundCheckRadius = 0.25f;

    [SerializeField, Tooltip("Distance below the character checked for ground.")]
    private float _groundCheckDistance = 0.15f;

    [SerializeField, Tooltip("Layers considered as ground.")]
    private LayerMask _groundLayers = ~0; // everything by default

    [Header("Camera Reference")]
    [SerializeField, Tooltip("Transform of the camera used to compute movement direction. " +
                             "Assign the PlayerCamera GameObject here.")]
    private Transform _cameraTransform;

    // True when the character is on the ground
    public bool IsGrounded => _isGrounded;

    // Fired on the frame the character lands after being airborne
    public event System.Action OnLanded;

    private CharacterController _controller;
    private Animator _animator;
    private Vector3 _velocity;
    private Vector3 _smoothVelocity;
    private float _currentSpeed;

    private bool _isGrounded;
    private bool _wasGroundedLastFrame;
    private float _lastGroundedTime;
    private bool _jumpRequested;
    private bool _hasUsedJump;
    private bool _hasUsedDoubleJump;
    private float _lastJumpTime = -10f;

    // Animator parameter hashes (cheaper than passing strings every frame)
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int DoubleJumpHash = Animator.StringToHash("DoubleJump");

    // Right after a jump the SphereCast can still touch the floor for a couple of frames:
    // ignore ground hits during this window so the Jump state is not cut immediately.
    private const float JumpGroundIgnoreTime = 0.15f;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _animator = GetComponentInChildren<Animator>();

        if (_cameraTransform == null)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                _cameraTransform = mainCam.transform;
            }
            else
            {
                Debug.LogWarning($"[PlayerController] No camera assigned and no MainCamera found.", this);
            }
        }
    }

    private void Update()
    {
        if (HUDManager.Instance != null && HUDManager.Instance.IsPaused)
        {
            _jumpRequested = false;
            return;
        }

        UpdateGroundCheck();
        HandleJumpInput();
        HandleMovement();
        ApplyGravityAndJump();
        ApplyMotion();
        UpdateAnimatorParameters();
    }

    // Uses both CharacterController.isGrounded and a SphereCast for reliability on slopes
    private void UpdateGroundCheck()
    {
        _wasGroundedLastFrame = _isGrounded;

        bool controllerGrounded = _controller.isGrounded;

        // SphereCast from the bottom of the CharacterController downward
        bool sphereGrounded = false;
        Vector3 sphereOrigin = transform.position + _controller.center + Vector3.down * (_controller.height * 0.5f - _controller.radius);
        float castDistance = _controller.radius + _groundCheckDistance;
        if (Physics.SphereCast(sphereOrigin, _groundCheckRadius, Vector3.down,
                               out _, castDistance, _groundLayers,
                               QueryTriggerInteraction.Ignore))
        {
            sphereGrounded = true;
        }

        _isGrounded = controllerGrounded || sphereGrounded;

        if (Time.time - _lastJumpTime < JumpGroundIgnoreTime)
        {
            _isGrounded = false;
        }

        // Track last grounded timestamp for coyote time
        if (_isGrounded)
        {
            _lastGroundedTime = Time.time;

            if (_velocity.y <= 0f)
            {
                _hasUsedJump = false;
                _hasUsedDoubleJump = false;
            }
        }

        // Fire landing event
        if (_isGrounded && !_wasGroundedLastFrame)
        {
            if (Time.timeSinceLevelLoad > 0.25f)
            {
                AudioManager.Instance?.PlayLand();
            }
            OnLanded?.Invoke();
        }
    }

    private void HandleJumpInput()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            _jumpRequested = true;
        }
    }

    // Camera-relative movement so WASD always feels right from the player's perspective
    private void HandleMovement()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        Vector3 input = new Vector3(h, 0f, v).normalized;

        if (input.magnitude >= 0.1f && _cameraTransform != null)
        {
            // Build camera-relative direction (ignore camera pitch)
            Vector3 camForward = _cameraTransform.forward;
            Vector3 camRight = _cameraTransform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 desiredDirection = (camForward * input.z + camRight * input.x).normalized;

            // Rotate character toward movement direction
            float targetAngle = Mathf.Atan2(desiredDirection.x, desiredDirection.z) * Mathf.Rad2Deg;
            float smoothAngle = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetAngle,
                                                        _rotationSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, smoothAngle, 0f);

            // Walk vs sprint
            bool isSprinting = Input.GetKey(KeyCode.LeftShift);
            float targetSpeed = isSprinting ? _sprintSpeed : _walkSpeed;

            _currentSpeed = Mathf.SmoothDamp(_currentSpeed, targetSpeed, ref _smoothVelocity.x,
                                              _movementSmoothing);

            _velocity.x = desiredDirection.x * _currentSpeed;
            _velocity.z = desiredDirection.z * _currentSpeed;
        }
        else
        {
            // Decelerate to zero
            _currentSpeed = Mathf.SmoothDamp(_currentSpeed, 0f, ref _smoothVelocity.x,
                                              _movementSmoothing);
            _velocity.x = Mathf.SmoothDamp(_velocity.x, 0f, ref _smoothVelocity.y, _movementSmoothing);
            _velocity.z = Mathf.SmoothDamp(_velocity.z, 0f, ref _smoothVelocity.z, _movementSmoothing);
        }
    }

    private void ApplyGravityAndJump()
    {
        if (_isGrounded && _velocity.y < 0f)
        {
            // Small downward velocity keeps the controller snapped to slopes
            _velocity.y = _stickToGroundForce;
        }

        // Coyote time: allow the first jump if grounded OR within the grace window
        bool canJump = _isGrounded || (Time.time - _lastGroundedTime <= _coyoteTime);

        if (_jumpRequested && canJump && !_hasUsedJump)
        {
            ApplyJump(false);
        }
        else if (_jumpRequested && _hasUsedJump && !_hasUsedDoubleJump)
        {
            ApplyJump(true);
        }

        _jumpRequested = false;

        _velocity.y += _gravity * Time.deltaTime;
    }

    private void ApplyJump(bool isDoubleJump)
    {
        // v = sqrt(2 * |gravity| * jumpHeight)
        _velocity.y = Mathf.Sqrt(2f * Mathf.Abs(_gravity) * _jumpHeight);
        _isGrounded = false;
        _lastGroundedTime = -1f;
        _lastJumpTime = Time.time;

        if (isDoubleJump)
        {
            _hasUsedDoubleJump = true;
            if (_animator != null) _animator.SetTrigger(DoubleJumpHash);
        }
        else
        {
            _hasUsedJump = true;
            if (_animator != null) _animator.SetTrigger(JumpHash);
        }

        AudioManager.Instance?.PlayJump();
    }

    private void ApplyMotion()
    {
        _controller.Move(_velocity * Time.deltaTime);
    }

    private void UpdateAnimatorParameters()
    {
        if (_animator == null)
        {
            return;
        }

        Vector3 horizontalVelocity = _controller.velocity;
        horizontalVelocity.y = 0f;
        // Damped so the Idle/Walk/Run blend tree doesn't pop between thresholds
        _animator.SetFloat(SpeedHash, horizontalVelocity.magnitude, 0.08f, Time.deltaTime);
        _animator.SetFloat(VerticalSpeedHash, _velocity.y);
        _animator.SetBool(IsGroundedHash, _isGrounded);
    }

    // Resets velocity and momentum — call when teleporting or respawning
    public void ResetVelocity()
    {
        _velocity = Vector3.zero;
        _smoothVelocity = Vector3.zero;
        _currentSpeed = 0f;
        _jumpRequested = false;
        _hasUsedJump = false;
        _hasUsedDoubleJump = false;

        if (_animator != null)
        {
            _animator.ResetTrigger(JumpHash);
            _animator.ResetTrigger(DoubleJumpHash);
            _animator.SetBool(IsGroundedHash, true);
        }
    }
}
