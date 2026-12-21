// N.P.C. (Null Pointer Character) - Collectible crash log pickup
// A holographic log file floating in the world: it always faces the camera, sways and bobs.
// Press E to read the developer note.

using UnityEngine;

[RequireComponent(typeof(Collider))]
public class CrashLogCollectible : MonoBehaviour
{
    [Header("Crash Log Content")]
    [SerializeField]
    private string _logTitle = "CRASH_LOG_2012_SECTOR01.TXT";

    [TextArea(5, 10)]
    [SerializeField]
    private string _logContent =
        "// DEVELOPER MEMO — NOV 2012\n" +
        "// ISSUE #4092: UNTEXTURED STONE SEAM IN NORTH ALLEY\n\n" +
        "\"The physics collider on the north perimeter wall failed to bake into the mesh.\n" +
        "Any entity moving against it at Z > 35 will bypass boundary checks and phase\n" +
        "directly into the unallocated server backstage.\n\n" +
        "LEAVE AS A KNOWN BUG FOR NOW. WE WILL FIX IN PATCH 1.04.\"\n" +
        "-- Lead Engine Programmer";

    [Header("Objective Feedback")]
    [TextArea(2, 4)]
    [SerializeField]
    private string _objectiveOnAcquire = "EXPLOIT ACQUIRED: Stone wall at Z > 35 has unbaked collision. Phase through it into the backstage.";

    [Header("Visual Animation")]
    [SerializeField, Tooltip("Child that holds the hologram. Only this moves, so the trigger stays still.")]
    private Transform _visual;
    [SerializeField, Tooltip("Max yaw (degrees) of the gentle left/right sway around the camera-facing direction.")]
    private float _swayAngle = 12f;
    [SerializeField] private float _swaySpeed = 0.9f;
    [SerializeField] private float _bobSpeed = 1.6f;
    [SerializeField] private float _bobHeight = 0.12f;

    private Transform _camera;
    private float _phase;
    private Collider _triggerCollider;
    private Transform _trackedPlayer;
    private bool _playerInRange = false;
    private InteractHighlight _highlight;
    private bool _isOpen = false;

    private void Awake()
    {
        _highlight = InteractHighlight.For(this);
        // Make sure the collider is set as trigger for detection
        _triggerCollider = GetComponent<Collider>();
        if (_triggerCollider != null) _triggerCollider.isTrigger = true;
    }

    private void Start()
    {
        if (_visual == null) _visual = transform;
        if (Camera.main != null) _camera = Camera.main.transform;
        // Different logs should not float in sync
        _phase = (transform.position.x * 0.37f + transform.position.z * 0.21f) % (Mathf.PI * 2f);
    }

    private void Update()
    {
        AnimateHologram();

        if (_playerInRange && !ItemDuplication.IsPlayerStillInside(_triggerCollider, _trackedPlayer))
        {
            ExitPlayerRange();
            return;
        }

        if (_playerInRange && (HUDManager.Instance == null || !HUDManager.Instance.IsPaused) && Input.GetKeyDown(KeyCode.E))
        {
            ToggleLog();
        }
    }

    // Faces the camera (yaw only), with a slow sway and a soft vertical bob
    private void AnimateHologram()
    {
        if (_visual == null || _visual == transform) return;
        if (_camera == null && Camera.main != null) _camera = Camera.main.transform;

        float t = Time.time + _phase;
        _visual.position = transform.position + Vector3.up * (Mathf.Sin(t * _bobSpeed) * _bobHeight);

        if (_camera == null) return;
        Vector3 toCamera = _visual.position - _camera.position;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude < 0.0001f) return;

        Quaternion facing = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        float sway = Mathf.Sin(t * _swaySpeed) * _swayAngle;
        _visual.rotation = facing * Quaternion.Euler(0f, sway, 0f);
    }

    private void ToggleLog()
    {
        _isOpen = !_isOpen;

        if (HUDManager.Instance != null)
        {
            if (_isOpen)
            {
                AudioManager.Instance?.PlayInteract();
                HUDManager.Instance.ShowCrashLog(_logTitle, _logContent);
                HUDManager.Instance.ShowPrompt("[E] Close Crash Log");
                if (!string.IsNullOrEmpty(_objectiveOnAcquire))
                {
                    HUDManager.Instance.SetObjective(_objectiveOnAcquire);
                }
            }
            else
            {
                AudioManager.Instance?.PlayUIClick();
                HUDManager.Instance.HideCrashLog();
                HUDManager.Instance.ShowPrompt($"[E] Inspect {_logTitle}");
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Transform player = ItemDuplication.FindPlayerTransform(other);
        if (player != null)
        {
            _trackedPlayer = player;
            _playerInRange = true;
            ItemDuplication.BlockDuplication(this);
            _highlight.SetHighlighted(true);

            if (HUDManager.Instance != null && !_isOpen)
            {
                HUDManager.Instance.ShowPrompt($"[E] Inspect {_logTitle}");
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (ItemDuplication.FindPlayerTransform(other) != null)
        {
            ExitPlayerRange();
        }
    }

    private void OnDisable()
    {
        ExitPlayerRange();
    }

    private void ExitPlayerRange()
    {
        bool wasActive = _playerInRange || _isOpen;
        _playerInRange = false;
        _trackedPlayer = null;
        ItemDuplication.AllowDuplication(this);
        if (_highlight != null) _highlight.SetHighlighted(false);

        if (_isOpen)
        {
            _isOpen = false;
            if (HUDManager.Instance != null) HUDManager.Instance.HideCrashLog();
        }

        if (wasActive && HUDManager.Instance != null)
        {
            HUDManager.Instance.HidePrompt();
        }
    }
}
