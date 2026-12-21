// N.P.C. (Null Pointer Character) - Terminal to transition to the next level/sector
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelExitTerminal : MonoBehaviour
{
    [Header("Next Level Settings")]
    [SerializeField, Tooltip("Scene to load upon terminal activation.")]
    private string _nextSceneName = "Level02_Sector02";

    [Header("Visual Effects")]
    [SerializeField, Tooltip("Core transform to rotate and hover.")]
    private Transform _coreVisual;

    [SerializeField, Tooltip("Rotation speed in degrees per second.")]
    private float _rotationSpeed = 40f;

    [SerializeField, Tooltip("Vertical bobbing speed.")]
    private float _bobSpeed = 2f;

    [SerializeField, Tooltip("Vertical bobbing amplitude.")]
    private float _bobHeight = 0.12f;

    [Header("Prompts & Feedback")]
    [SerializeField]
    private string _interactionPrompt = "[E] Access Datacenter Core // Enter Next Level";

    [SerializeField]
    private string _completionBanner = "SECTOR 01: BROKEN VILLAGE ESCAPED\nENTERING SECTOR 02: DATACENTER CORE";

    private Collider _triggerCollider;
    private Transform _trackedPlayer;
    private bool _playerInRange = false;
    private InteractHighlight _highlight;
    private bool _hasActivated = false;
    private Vector3 _startCorePos;

    private void Awake()
    {
        _highlight = InteractHighlight.For(this);
        _triggerCollider = GetComponent<Collider>();
    }

    private void Start()
    {
        if (_coreVisual != null)
        {
            _startCorePos = _coreVisual.localPosition;
        }
    }

    private void Update()
    {
        if (_coreVisual != null)
        {
            _coreVisual.Rotate(Vector3.up, _rotationSpeed * Time.deltaTime, Space.World);
            float newY = _startCorePos.y + Mathf.Sin(Time.time * _bobSpeed) * _bobHeight;
            _coreVisual.localPosition = new Vector3(_startCorePos.x, newY, _startCorePos.z);
        }

        if (_playerInRange && !_hasActivated && !ItemDuplication.IsPlayerStillInside(_triggerCollider, _trackedPlayer))
        {
            ExitPlayerRange();
            return;
        }

        if (_playerInRange && !_hasActivated && (HUDManager.Instance == null || !HUDManager.Instance.IsPaused) && Input.GetKeyDown(KeyCode.E))
        {
            StartCoroutine(CO_ActivateExit());
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_hasActivated) return;

        Transform player = ItemDuplication.FindPlayerTransform(other);
        if (player != null)
        {
            _trackedPlayer = player;
            _playerInRange = true;
            ItemDuplication.BlockDuplication(this);

            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.ShowPrompt(_interactionPrompt);
            }

            _highlight.SetHighlighted(true);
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
        bool wasInRange = _playerInRange;
        _playerInRange = false;
        _trackedPlayer = null;
        ItemDuplication.AllowDuplication(this);
        if (_highlight != null) _highlight.SetHighlighted(false);

        if (wasInRange && HUDManager.Instance != null)
        {
            HUDManager.Instance.HidePrompt();
        }
    }

    private IEnumerator CO_ActivateExit()
    {
        _hasActivated = true;
        _playerInRange = false;
        if (_highlight != null) _highlight.SetHighlighted(false);
        _trackedPlayer = null;
        ItemDuplication.AllowDuplication(this);
        AudioManager.Instance?.PlayInteract();

        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.HidePrompt();
            HUDManager.Instance.ShowSectorComplete(_completionBanner, 6f);
            HUDManager.Instance.SetObjective("DATASTREAM SECURED: Transferring consciousness to Sector 02...");
        }

        Debug.Log("[LevelExitTerminal] Terminal activated! Loading scene: " + _nextSceneName);

        yield return new WaitForSeconds(1.2f);

        if (!string.IsNullOrEmpty(_nextSceneName) && Application.CanStreamedLevelBeLoaded(_nextSceneName))
        {
            SceneManager.LoadScene(_nextSceneName);
        }
        else
        {
            Debug.LogWarning($"[LevelExitTerminal] Scene \"{_nextSceneName}\" cannot be streamed. Falling back to MainMenu.");
            SceneManager.LoadScene("MainMenu");
        }
    }
}
