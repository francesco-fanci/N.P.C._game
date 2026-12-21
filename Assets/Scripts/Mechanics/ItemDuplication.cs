// N.P.C. (Null Pointer Character) - Item duplication glitch mechanic
// Press E to spawn physics crates, hard capped; hold E to grab and carry one; R frees all the active crates

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class ItemDuplication : MonoBehaviour
{
    // Track active blocker objects safely so duplicate triggers or missed exits cannot lock E forever.
    private static readonly HashSet<object> _blockSources = new HashSet<object>();
    private static int _legacyBlockCount = 0;

    public static void BlockDuplication(object source = null)
    {
        if (source != null) _blockSources.Add(source);
        else _legacyBlockCount++;
    }

    public static void AllowDuplication(object source = null)
    {
        if (source != null) _blockSources.Remove(source);
        else _legacyBlockCount = Mathf.Max(0, _legacyBlockCount - 1);
    }

    public static void ResetAllBlocks()
    {
        _blockSources.Clear();
        _legacyBlockCount = 0;
    }

    public static bool CanDuplicate => _blockSources.Count <= 0 && _legacyBlockCount <= 0;

    /// <summary>
    /// Shared helper to resolve the player Transform from any collider entering a trigger.
    /// </summary>
    public static Transform FindPlayerTransform(Collider other)
    {
        if (other == null) return null;
        PlayerController pc = other.GetComponentInParent<PlayerController>();
        if (pc != null) return pc.transform;
        if (other.CompareTag("Player")) return other.transform;
        CharacterController cc = other.GetComponentInParent<CharacterController>();
        return cc != null ? cc.transform : null;
    }

    /// <summary>
    /// Self-healing check for trigger zones when CharacterController teleports without firing OnTriggerExit.
    /// </summary>
    public static bool IsPlayerStillInside(Collider triggerCollider, Transform player)
    {
        if (triggerCollider == null || !triggerCollider.enabled || !triggerCollider.gameObject.activeInHierarchy)
            return false;
        if (player == null || !player.gameObject.activeInHierarchy)
            return false;

        Bounds expanded = triggerCollider.bounds;
        expanded.Expand(0.8f);
        return expanded.Contains(player.position + Vector3.up * 0.8f);
    }

    [Header("Duplication Setup")]
    [SerializeField, Tooltip("Prefab of the crate to duplicate. Must have a Rigidbody.")]
    private GameObject _cratePrefab;

    [SerializeField, Tooltip("Transform slightly in front of the player where crates spawn.")]
    private Transform _spawnPoint;

    [SerializeField, Tooltip("Delay before the crate appears after the spawning animation starts.")]
    private float _crateSpawnDelay = 1f;

    [Header("Limits")]
    [SerializeField, Tooltip("Maximum number of active crates allowed at once.")]
    private int _maxCrates = 5;

    [SerializeField, Tooltip("Half size of a crate, used to find a free spot before spawning.")]
    private float _crateHalfExtent = 0.53f;

    [SerializeField, Tooltip("Crates falling this far below the player are released automatically.")]
    private float _fallCleanupDepth = 40f;

    [SerializeField, Tooltip("Cooldown in seconds between duplication attempts.")]
    private float _cooldown = 0.5f;

    [Header("Toss (Left Click)")]
    [SerializeField, Tooltip("Forward velocity applied when tossing a crate with Left Mouse Button.")]
    private float _tossForwardSpeed = 5.2f;

    [SerializeField, Tooltip("Upward velocity applied when tossing a crate with Left Mouse Button.")]
    private float _tossUpwardSpeed = 2.2f;

    [Header("Grab & Carry (Hold E)")]
    [SerializeField, Tooltip("Seconds E must be held while facing a crate to grab it instead of duplicating.")]
    private float _grabHoldTime = 0.3f;

    [SerializeField, Tooltip("Maximum distance from the player to a crate that can be grabbed.")]
    private float _grabRange = 2.4f;

    [SerializeField, Tooltip("Where the centre of a carried crate is held, relative to the player root (right, up, forward). The root is at mid-body.")]
    private Vector3 _carryHoldPoint = new Vector3(0f, -0.3f, 1.1f);

    [SerializeField, Tooltip("How strongly the carried crate is pulled toward the carry point.")]
    private float _carryStiffness = 14f;

    [SerializeField, Tooltip("The crate is dropped if it gets stuck this far from the carry point.")]
    private float _carryBreakDistance = 2.6f;

    // Fired every time the number of active crates changes, parameter is active crate count
    public static event Action<int> OnCrateDuplicated;

    // Fired when the player tries to duplicate while the cap is already reached
    public static event Action OnCrateLimitReached;

    public static int MaxCrates { get; private set; } = 5;

    private readonly List<GameObject> _activeCrates = new List<GameObject>();
    private float _lastDuplicateTime = Mathf.NegativeInfinity;
    private Animator _animator;
    private bool _crateSpawnPending;
    private int _lastReportedCount;

    private Rigidbody _carried;
    private Rigidbody _grabCandidate;
    private float _grabPressTime = -1f;
    private bool _showingGrabPrompt;
    private Vector3 _carriedCentreOffset;
    private CharacterController _controller;

    public bool IsCarrying => _carried != null;

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        _controller = GetComponent<CharacterController>();
        MaxCrates = Mathf.Max(1, _maxCrates);
    }

    private void Start()
    {
        OnCrateDuplicated?.Invoke(0);
    }

    private void Update()
    {
        if (HUDManager.Instance != null && HUDManager.Instance.IsPaused)
        {
            return;
        }

        RefreshCrateCount();

        if (Input.GetKeyDown(KeyCode.R))
        {
            FreeAllCrates();
            return;
        }

        if (!CanDuplicate)
        {
            _grabPressTime = -1f;
            _showingGrabPrompt = false;
            if (_carried != null && Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked)
            {
                ReleaseCarried(true);
                return;
            }
            if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked &&
                (HUDManager.Instance == null || !HUDManager.Instance.IsPaused))
            {
                AudioManager.Instance?.PlayError();
            }
            return;
        }

        // Carrying: E puts the crate down in front, Left Click throws it
        if (_carried != null)
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                ReleaseCarried(false);
            }
            else if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked)
            {
                ReleaseCarried(true);
            }
            return;
        }

        UpdateGrabPrompt();

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (_grabCandidate != null)
            {
                // Facing a crate: wait to see if this is a tap (duplicate) or a hold (grab)
                _grabPressTime = Time.time;
            }
            else
            {
                TryDuplicate(false);
            }
        }
        else if (_grabPressTime >= 0f)
        {
            if (!Input.GetKey(KeyCode.E))
            {
                _grabPressTime = -1f;
                TryDuplicate(false);
            }
            else if (Time.time - _grabPressTime >= _grabHoldTime)
            {
                _grabPressTime = -1f;
                if (_grabCandidate != null) Grab(_grabCandidate);
            }
        }
        else if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked)
        {
            if (HUDManager.Instance == null || !HUDManager.Instance.IsPaused)
            {
                TryDuplicate(true);
            }
        }
    }

    private void FixedUpdate()
    {
        if (_carried == null) return;

        // The crate mesh pivot sits at its base, so aim the body so that its visual centre reaches the hold point
        Vector3 target = transform.TransformPoint(_carryHoldPoint) - _carriedCentreOffset;
        Vector3 toTarget = target - _carried.position;

        if (toTarget.magnitude > _carryBreakDistance)
        {
            ReleaseCarried(false);
            return;
        }

        _carried.linearVelocity = Vector3.ClampMagnitude(toTarget * _carryStiffness, 18f);
        _carried.angularVelocity = Vector3.zero;
        Quaternion facing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        _carried.MoveRotation(Quaternion.Slerp(_carried.rotation, facing, 12f * Time.fixedDeltaTime));
    }

    // --- Grab & Carry ---

    private Rigidbody FindGrabCandidate()
    {
        Rigidbody best = null;
        float bestScore = float.MaxValue;
        Vector3 origin = transform.position;
        Vector3 forward = transform.forward;
        forward.y = 0f;
        forward.Normalize();

        foreach (GameObject crate in _activeCrates)
        {
            if (crate == null) continue;
            Vector3 toCrate = GetVisualCentre(crate) - origin;
            float distance = toCrate.magnitude;
            if (distance > _grabRange) continue;

            Vector3 flat = new Vector3(toCrate.x, 0f, toCrate.z);
            if (flat.sqrMagnitude > 0.01f && Vector3.Dot(forward, flat.normalized) < 0.35f) continue;
            if (Mathf.Abs(toCrate.y) > 1.6f) continue;

            Rigidbody rb = crate.GetComponent<Rigidbody>();
            if (rb != null && distance < bestScore)
            {
                bestScore = distance;
                best = rb;
            }
        }

        return best;
    }

    private void UpdateGrabPrompt()
    {
        _grabCandidate = FindGrabCandidate();
        bool show = _grabCandidate != null;
        if (show == _showingGrabPrompt || HUDManager.Instance == null) return;

        _showingGrabPrompt = show;
        if (show) HUDManager.Instance.ShowPrompt("[Hold E] Grab Crate");
        else HUDManager.Instance.HidePrompt();
    }

    private void Grab(Rigidbody crate)
    {
        _carried = crate;
        _carriedCentreOffset = GetVisualCentre(crate.gameObject) - crate.position;
        _carried.useGravity = false;
        _carried.interpolation = RigidbodyInterpolation.Interpolate;
        SetPlayerCollision(_carried, false);

        if (_showingGrabPrompt && HUDManager.Instance != null)
        {
            HUDManager.Instance.ShowPrompt("[E] Drop   /   Left Click: Throw");
        }
        _showingGrabPrompt = true;
        AudioManager.Instance?.PlayInteract();
    }

    private void ReleaseCarried(bool throwIt)
    {
        if (_carried == null) return;

        Rigidbody crate = _carried;
        _carried = null;
        crate.useGravity = true;

        if (throwIt)
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            crate.linearVelocity = forward.normalized * (_tossForwardSpeed * 1.4f) + Vector3.up * _tossUpwardSpeed;
            AudioManager.Instance?.PlayJump();
        }
        else
        {
            crate.linearVelocity = _controller != null ? _controller.velocity * 0.5f : Vector3.zero;
        }

        StartCoroutine(RestoreCollisionLater(crate));

        if (_showingGrabPrompt && HUDManager.Instance != null)
        {
            HUDManager.Instance.HidePrompt();
        }
        _showingGrabPrompt = false;
    }

    private IEnumerator RestoreCollisionLater(Rigidbody crate)
    {
        yield return new WaitForSeconds(0.35f);
        if (crate != null) SetPlayerCollision(crate, true);
    }

    private void SetPlayerCollision(Rigidbody crate, bool enabled)
    {
        if (_controller == null || crate == null) return;
        foreach (Collider c in crate.GetComponentsInChildren<Collider>())
        {
            if (!c.isTrigger) Physics.IgnoreCollision(_controller, c, !enabled);
        }
    }

    private void OnDisable()
    {
        if (_carried != null)
        {
            _carried.useGravity = true;
            _carried = null;
        }
        StopAllCoroutines();
        _crateSpawnPending = false;
    }

    private void OnDestroy()
    {
        ResetAllBlocks();
    }

    // Attempts to spawn a crate, respecting cooldown and max cap
    public void TryDuplicate(bool tossForward = false)
    {
        if (_cratePrefab == null || _spawnPoint == null)
        {
            Debug.LogWarning("[ItemDuplication] Crate prefab or spawn point is not assigned.", this);
            return;
        }

        // Cooldown guard
        if (_crateSpawnPending || Time.time - _lastDuplicateTime < _cooldown)
        {
            return;
        }

        // Hard cap: no new crate until one is released
        if (GetActiveCrateCount() >= _maxCrates)
        {
            _lastDuplicateTime = Time.time;
            AudioManager.Instance?.PlayError();
            OnCrateLimitReached?.Invoke();
            return;
        }

        _lastDuplicateTime = Time.time;
        _animator?.SetTrigger("SpawnCrate");
        _crateSpawnPending = true;

        if (_crateSpawnDelay > 0f)
        {
            StartCoroutine(SpawnCrateAfterDelay(tossForward));
        }
        else
        {
            SpawnCrate(tossForward);
            _crateSpawnPending = false;
        }
    }

    private IEnumerator SpawnCrateAfterDelay(bool tossForward)
    {
        yield return new WaitForSeconds(_crateSpawnDelay);

        if (_cratePrefab == null || _spawnPoint == null)
        {
            Debug.LogWarning("[ItemDuplication] Crate prefab or spawn point is not assigned.", this);
            _crateSpawnPending = false;
            yield break;
        }

        SpawnCrate(tossForward);
        _crateSpawnPending = false;
    }

    private void SpawnCrate(bool tossForward)
    {
        if (GetActiveCrateCount() >= _maxCrates)
        {
            OnCrateLimitReached?.Invoke();
            return;
        }

        Vector3 centre = FindFreeSpawnPosition();
        GameObject newCrate = Instantiate(_cratePrefab, centre, _spawnPoint.rotation);
        // The crate mesh pivot is at its base: shift it so the visual centre lands on the free spot
        newCrate.transform.position += centre - GetVisualCentre(newCrate);

        // Make sure it has a Rigidbody so it falls and hits pressure plates
        Rigidbody rb = newCrate.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = newCrate.AddComponent<Rigidbody>();
        }
        rb.maxDepenetrationVelocity = 2f;

        if (tossForward)
        {
            Vector3 forwardDir = transform.forward;
            forwardDir.y = 0f;
            if (forwardDir.sqrMagnitude < 0.001f) forwardDir = _spawnPoint.forward;
            rb.linearVelocity = forwardDir.normalized * _tossForwardSpeed + Vector3.up * _tossUpwardSpeed;
        }

        _activeCrates.Add(newCrate);

        PlayDuplicationEffect(newCrate);

        _lastReportedCount = _activeCrates.Count;
        OnCrateDuplicated?.Invoke(_activeCrates.Count);
    }

    // Lifts the spawn position off the ground and on top of any crate already standing there,
    // so the physics engine never has to push overlapping bodies apart (which could launch them through the floor)
    private Vector3 FindFreeSpawnPosition()
    {
        Vector3 position = _spawnPoint.position;
        Vector3 halfExtents = Vector3.one * (_crateHalfExtent * 0.95f);

        // Rest the crate on the ground below the spawn point
        if (Physics.Raycast(position + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 3.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position.y = ground.point.y + _crateHalfExtent + 0.02f;
        }

        for (int i = 0; i < 4; i++)
        {
            if (!Physics.CheckBox(position, halfExtents, _spawnPoint.rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                break;
            }
            position.y += _crateHalfExtent * 2f + 0.02f;
        }

        return position;
    }

    private static Vector3 GetVisualCentre(GameObject crate)
    {
        Renderer r = crate.GetComponentInChildren<Renderer>();
        return r != null ? r.bounds.center : crate.transform.position;
    }

    // Garbage collection: removes every active crate and frees the memory meter
    public void FreeAllCrates()
    {
        if (GetActiveCrateCount() == 0)
        {
            return;
        }

        _carried = null;
        foreach (GameObject crate in _activeCrates)
        {
            if (crate != null)
            {
                Destroy(crate);
            }
        }

        _activeCrates.Clear();
        AudioManager.Instance?.PlayDuplicate();
        _lastReportedCount = 0;
        OnCrateDuplicated?.Invoke(0);
    }

    // Keeps the HUD in sync when crates disappear for other reasons (falling out of the level, destroyed by hazards)
    private void RefreshCrateCount()
    {
        float killHeight = transform.position.y - _fallCleanupDepth;
        for (int i = _activeCrates.Count - 1; i >= 0; i--)
        {
            GameObject crate = _activeCrates[i];
            if (crate == null)
            {
                _activeCrates.RemoveAt(i);
            }
            else if (crate.transform.position.y < killHeight)
            {
                _activeCrates.RemoveAt(i);
                Destroy(crate);
            }
        }

        if (_activeCrates.Count != _lastReportedCount)
        {
            _lastReportedCount = _activeCrates.Count;
            OnCrateDuplicated?.Invoke(_lastReportedCount);
        }
    }

    // Returns how many crates are currently alive
    public int GetActiveCrateCount()
    {
        _activeCrates.RemoveAll(c => c == null);
        return _activeCrates.Count;
    }

    // Hook for VFX/SFX when a crate spawns
    private void PlayDuplicationEffect(GameObject spawnedCrate)
    {
        AudioManager.Instance?.PlayDuplicate();
    }
}
