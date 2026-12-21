// N.P.C. (Null Pointer Character) - Item duplication glitch mechanic
// Press E to spawn physics crates, capped with recycling of the oldest one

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

    [SerializeField, Tooltip("Cooldown in seconds between duplication attempts.")]
    private float _cooldown = 0.5f;

    [Header("Toss (Left Click)")]
    [SerializeField, Tooltip("Forward velocity applied when tossing a crate with Left Mouse Button.")]
    private float _tossForwardSpeed = 5.2f;

    [SerializeField, Tooltip("Upward velocity applied when tossing a crate with Left Mouse Button.")]
    private float _tossUpwardSpeed = 2.2f;

    // Fired every time a crate is duplicated, parameter is active crate count
    public static event Action<int> OnCrateDuplicated;

    private readonly List<GameObject> _activeCrates = new List<GameObject>();
    private float _lastDuplicateTime = Mathf.NegativeInfinity;
    private Animator _animator;
    private bool _crateSpawnPending;

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (HUDManager.Instance != null && HUDManager.Instance.IsPaused)
        {
            return;
        }

        if (!CanDuplicate)
        {
            if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked &&
                (HUDManager.Instance == null || !HUDManager.Instance.IsPaused))
            {
                AudioManager.Instance?.PlayError();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            TryDuplicate(false);
        }
        else if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked)
        {
            if (HUDManager.Instance == null || !HUDManager.Instance.IsPaused)
            {
                TryDuplicate(true);
            }
        }
    }

    private void OnDisable()
    {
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
        _activeCrates.RemoveAll(c => c == null);

        if (_activeCrates.Count >= _maxCrates)
        {
            GameObject oldest = _activeCrates[0];
            _activeCrates.RemoveAt(0);

            if (oldest != null)
            {
                Destroy(oldest);
            }
        }

        GameObject newCrate = Instantiate(_cratePrefab, _spawnPoint.position, _spawnPoint.rotation);

        // Make sure it has a Rigidbody so it falls and hits pressure plates
        Rigidbody rb = newCrate.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = newCrate.AddComponent<Rigidbody>();
        }

        if (tossForward)
        {
            Vector3 forwardDir = transform.forward;
            forwardDir.y = 0f;
            if (forwardDir.sqrMagnitude < 0.001f) forwardDir = _spawnPoint.forward;
            rb.linearVelocity = forwardDir.normalized * _tossForwardSpeed + Vector3.up * _tossUpwardSpeed;
        }

        _activeCrates.Add(newCrate);

        PlayDuplicationEffect(newCrate);

        OnCrateDuplicated?.Invoke(_activeCrates.Count);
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
