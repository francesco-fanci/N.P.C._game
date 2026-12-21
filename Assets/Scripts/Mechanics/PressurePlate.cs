// N.P.C. (Null Pointer Character) - Floor pressure plate holding open a heavy locked door via crate weight
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PressurePlate : MonoBehaviour
{
    [Header("Weight Requirements")]
    [SerializeField, Tooltip("Minimum number of physics crates required on the plate.")]
    private int _requiredCrates = 2;

    [Header("Target Door")]
    [SerializeField, Tooltip("Transform of the heavy locked door that slides open.")]
    private Transform _doorTransform;

    [SerializeField, Tooltip("Local offset applied to the door when unlocked.")]
    private Vector3 _openOffset = new Vector3(0f, 4.3f, 0f);

    [SerializeField, Tooltip("Movement speed of the door in m/s.")]
    private float _doorSpeed = 4.5f;

    [Header("Visual Feedback")]
    [SerializeField, Tooltip("Renderer whose material tints to show plate activation state.")]
    private Renderer _indicatorRenderer;

    [SerializeField]
    private Color _lockedColor = new Color(1f, 0.32f, 0.12f, 1f);

    [SerializeField]
    private Color _unlockedColor = new Color(0.1f, 1f, 0.45f, 1f);

    private readonly HashSet<Rigidbody> _cratesOnPlate = new HashSet<Rigidbody>();
    private int _lastReportedCount = -1;
    private bool _isUnlocked = false;
    private Vector3 _doorClosedPos;
    private Vector3 _doorOpenPos;

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
        }

        if (_doorTransform != null)
        {
            _doorClosedPos = _doorTransform.localPosition;
            _doorOpenPos = _doorClosedPos + _openOffset;
        }

        UpdateVisuals(0, false);
    }

    private void FixedUpdate()
    {
        bool unlockedNow = _cratesOnPlate.Count >= _requiredCrates;

        if (_cratesOnPlate.Count != _lastReportedCount || unlockedNow != _isUnlocked)
        {
            int previousCount = _lastReportedCount;
            bool wasUnlocked = _isUnlocked;
            _lastReportedCount = _cratesOnPlate.Count;
            _isUnlocked = unlockedNow;
            UpdateVisuals(_lastReportedCount, _isUnlocked);

            if (!wasUnlocked && _isUnlocked)
            {
                AudioManager.Instance?.PlayInteract();
            }
            else if (wasUnlocked && !_isUnlocked)
            {
                AudioManager.Instance?.PlayError();
            }
            else if (_lastReportedCount > previousCount && _lastReportedCount > 0)
            {
                AudioManager.Instance?.PlayUIClick();
            }

            if (HUDManager.Instance != null)
            {
                if (_isUnlocked)
                {
                    HUDManager.Instance.SetObjective("DOOR UNLOCKED: Cross into the Exit Chamber before the server wipe!");
                    if (ScreenGlitchEffect.Instance != null)
                    {
                        ScreenGlitchEffect.Instance.TriggerGlitch(0.35f, 0.7f);
                    }
                }
                else if (_lastReportedCount > 0)
                {
                    HUDManager.Instance.SetObjective($"PRESSURE PLATE: {_lastReportedCount}/{_requiredCrates} crates loaded — duplicate another crate [E]!");
                }
            }
        }

        // Reset each physics step; active crates repopulate via OnTriggerStay
        _cratesOnPlate.Clear();
    }

    private void OnTriggerStay(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;

        // Ignore the player; require physics crates spawned with duplication exploit
        if (other.GetComponent<PlayerController>() != null || other.CompareTag("Player")) return;

        _cratesOnPlate.Add(rb);
    }

    private void Update()
    {
        if (_doorTransform == null) return;

        Vector3 targetPos = _isUnlocked ? _doorOpenPos : _doorClosedPos;
        _doorTransform.localPosition = Vector3.MoveTowards(
            _doorTransform.localPosition,
            targetPos,
            _doorSpeed * Time.deltaTime
        );
    }

    private void UpdateVisuals(int count, bool unlocked)
    {
        if (_indicatorRenderer != null)
        {
            Color c = unlocked ? _unlockedColor : _lockedColor;
            Material mat = _indicatorRenderer.material;
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c * 1.8f);
            }
        }
    }
}
