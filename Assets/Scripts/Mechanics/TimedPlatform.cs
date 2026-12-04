// N.P.C. (Null Pointer Character) - Timed platform toggling SetActive(true/false) on a 3-second cycle
using UnityEngine;

public class TimedPlatform : MonoBehaviour
{
    [Header("Target Platform")]
    [SerializeField, Tooltip("Child platform object (with Renderer and Collider) to toggle.")]
    private GameObject _platformTarget;

    [Header("Cycle Timing (Seconds)")]
    [SerializeField, Tooltip("Seconds the platform stays active and solid.")]
    private float _activeDuration = 3f;

    [SerializeField, Tooltip("Seconds the platform stays de-allocated (inactive).")]
    private float _inactiveDuration = 3f;

    [SerializeField, Tooltip("Optional phase offset before the timer starts.")]
    private float _initialDelay = 0f;

    [SerializeField, Tooltip("Whether the platform starts active at t=0.")]
    private bool _startActive = true;

    [Header("Warning Telegraph")]
    [SerializeField, Tooltip("Seconds before deactivation when the platform flashes warning material.")]
    private float _warningDuration = 0.75f;

    [SerializeField, Tooltip("Material shown right before the block is de-allocated.")]
    private Material _warningMaterial;

    private MeshRenderer _targetRenderer;
    private Material _normalMaterial;
    private bool _isActive;
    private float _stateTimer;

    private void Awake()
    {
        if (_platformTarget == null && transform.childCount > 0)
        {
            _platformTarget = transform.GetChild(0).gameObject;
        }

        if (_platformTarget != null)
        {
            _targetRenderer = _platformTarget.GetComponent<MeshRenderer>();
            if (_targetRenderer != null)
            {
                _normalMaterial = _targetRenderer.sharedMaterial;
            }
        }

        _isActive = _startActive;
        _stateTimer = (_isActive ? _activeDuration : _inactiveDuration) + _initialDelay;

        if (_platformTarget != null)
        {
            _platformTarget.SetActive(_isActive);
        }
    }

    private void Update()
    {
        if (_platformTarget == null) return;

        _stateTimer -= Time.deltaTime;

        // Visual warning telegraph right before disappearing
        if (_isActive && _warningMaterial != null && _targetRenderer != null && _normalMaterial != null)
        {
            bool inWarning = _stateTimer <= _warningDuration && _stateTimer > 0f;
            if (inWarning)
            {
                bool flash = Mathf.FloorToInt(_stateTimer * 10f) % 2 == 0;
                _targetRenderer.sharedMaterial = flash ? _warningMaterial : _normalMaterial;
            }
            else if (_targetRenderer.sharedMaterial != _normalMaterial)
            {
                _targetRenderer.sharedMaterial = _normalMaterial;
            }
        }

        if (_stateTimer <= 0f)
        {
            _isActive = !_isActive;
            _stateTimer = _isActive ? _activeDuration : _inactiveDuration;

            if (_targetRenderer != null && _normalMaterial != null)
            {
                _targetRenderer.sharedMaterial = _normalMaterial;
            }

            _platformTarget.SetActive(_isActive);
        }
    }
}
