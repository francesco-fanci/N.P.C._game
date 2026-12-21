// N.P.C. (Null Pointer Character) - Collectible crash log pickup
// Rotates and bobs in the world, press E to read the developer note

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
    [SerializeField] private float _rotationSpeed = 60f;
    [SerializeField] private float _bobSpeed = 2f;
    [SerializeField] private float _bobHeight = 0.15f;

    private Vector3 _startPos;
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
        _startPos = transform.position;
    }

    private void Update()
    {
        // Idle animation: spin and bob up/down
        transform.Rotate(Vector3.up, _rotationSpeed * Time.deltaTime, Space.World);
        float newY = _startPos.y + Mathf.Sin(Time.time * _bobSpeed) * _bobHeight;
        transform.position = new Vector3(_startPos.x, newY, _startPos.z);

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
