// N.P.C. (Null Pointer Character) - Pulsing highlight shown while the player can interact with an object
using System.Collections.Generic;
using UnityEngine;

public class InteractHighlight : MonoBehaviour
{
    [Header("Target")]
    [SerializeField, Tooltip("Root whose renderers get highlighted. Empty = this object (or its parent if this object has no renderers).")]
    private Transform _highlightRoot;

    [Header("Look")]
    [SerializeField, Tooltip("Emission colour added to the highlighted materials.")]
    private Color _highlightColor = new Color(0.25f, 0.9f, 1f);

    [SerializeField, Tooltip("Peak emission intensity of the pulse.")]
    private float _emissionIntensity = 0.9f;

    [SerializeField, Tooltip("Pulses per second.")]
    private float _pulseSpeed = 2.2f;

    [SerializeField, Tooltip("Spawn a small point light under the object while highlighted.")]
    private bool _useGlowLight = true;

    [SerializeField, Tooltip("Range of the glow light.")]
    private float _lightRange = 3.5f;

    [SerializeField, Tooltip("Peak intensity of the glow light.")]
    private float _lightIntensity = 2.5f;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private struct MaterialState
    {
        public Material Material;
        public Color OriginalEmission;
        public bool HadEmissionKeyword;
    }

    private readonly List<MaterialState> _materials = new List<MaterialState>();
    private bool _materialsCached;
    private bool _isHighlighted;
    private float _blend;
    private Light _glowLight;

    public bool IsHighlighted => _isHighlighted;

    public void SetHighlighted(bool value)
    {
        if (_isHighlighted == value) return;
        _isHighlighted = value;

        if (value)
        {
            CacheMaterials();
            enabled = true;
        }
    }

    private void Awake()
    {
        if (_highlightRoot == null)
        {
            _highlightRoot = GetComponentInChildren<Renderer>() != null || transform.parent == null
                ? transform
                : transform.parent;
        }

        // Nothing to animate until the player gets close
        enabled = false;
    }

    private void CacheMaterials()
    {
        if (_materialsCached) return;
        _materialsCached = true;

        foreach (Renderer r in _highlightRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            // .materials creates per-renderer instances, so shared assets are never modified
            foreach (Material m in r.materials)
            {
                if (m == null || !m.HasProperty(EmissionColorId)) continue;

                _materials.Add(new MaterialState
                {
                    Material = m,
                    OriginalEmission = m.GetColor(EmissionColorId),
                    HadEmissionKeyword = m.IsKeywordEnabled("_EMISSION")
                });
            }
        }

        if (_useGlowLight)
        {
            GameObject lightObject = new GameObject("InteractGlow");
            lightObject.transform.SetParent(_highlightRoot, false);
            lightObject.transform.localPosition = Vector3.up * 0.5f;
            _glowLight = lightObject.AddComponent<Light>();
            _glowLight.type = LightType.Point;
            _glowLight.color = _highlightColor;
            _glowLight.range = _lightRange;
            _glowLight.intensity = 0f;
            _glowLight.shadows = LightShadows.None;
        }
    }

    private void Update()
    {
        _blend = Mathf.MoveTowards(_blend, _isHighlighted ? 1f : 0f, Time.unscaledDeltaTime * 4f);

        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * _pulseSpeed * Mathf.PI * 2f);
        float strength = _blend * pulse;

        for (int i = 0; i < _materials.Count; i++)
        {
            MaterialState state = _materials[i];
            if (state.Material == null) continue;

            if (_blend > 0f) state.Material.EnableKeyword("_EMISSION");
            state.Material.SetColor(EmissionColorId, state.OriginalEmission + _highlightColor * (_emissionIntensity * strength));
        }

        if (_glowLight != null)
        {
            _glowLight.intensity = _lightIntensity * strength;
        }

        if (!_isHighlighted && _blend <= 0f)
        {
            RestoreMaterials();
            enabled = false;
        }
    }

    private void RestoreMaterials()
    {
        for (int i = 0; i < _materials.Count; i++)
        {
            MaterialState state = _materials[i];
            if (state.Material == null) continue;

            state.Material.SetColor(EmissionColorId, state.OriginalEmission);
            if (!state.HadEmissionKeyword) state.Material.DisableKeyword("_EMISSION");
        }

        if (_glowLight != null) _glowLight.intensity = 0f;
    }

    private void OnDisable()
    {
        if (!_isHighlighted) return;
        _isHighlighted = false;
        _blend = 0f;
        RestoreMaterials();
    }

    // Helper used by the interactable scripts so they don't need to add the component in the editor
    public static InteractHighlight For(Component owner)
    {
        InteractHighlight highlight = owner.GetComponent<InteractHighlight>();
        return highlight != null ? highlight : owner.gameObject.AddComponent<InteractHighlight>();
    }
}
