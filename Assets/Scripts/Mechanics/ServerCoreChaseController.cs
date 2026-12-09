// N.P.C. (Null Pointer Character) - Stage 04 chase sequence & crumbling runway controller
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ServerCoreChaseController : MonoBehaviour
{
    [Header("Chase Setup")]
    [SerializeField, Tooltip("Oversized Garbage Collector transform translating along +Z.")]
    private Transform _giantCollector;

    [SerializeField, Tooltip("Player transform (auto-found if unassigned).")]
    private Transform _player;

    [SerializeField, Tooltip("Forward translation speed of the Giant Garbage Collector (m/s).")]
    private float _chaseSpeed = 5.8f;

    [SerializeField, Tooltip("Z position where the Giant Collector halts at the final emergency chamber.")]
    private float _maxChaseZ = 95.0f;

    [SerializeField, Tooltip("Distance behind the Giant Collector's center that purges the player.")]
    private float _catchHalfExtentZ = 3.2f;

    [Header("Crumbling Runway Segments")]
    [SerializeField, Tooltip("Ordered list of runway platform tiles that disable one by one behind the player.")]
    private List<GameObject> _runwayTiles = new List<GameObject>();

    [SerializeField, Tooltip("Material applied briefly right before a runway tile de-allocates.")]
    private Material _warningMaterial;

    [SerializeField, Tooltip("Delay in seconds after passing a tile before it disappears.")]
    private float _tileDeallocateDelay = 1.1f;

    [Header("Trigger Bounds")]
    [SerializeField, Tooltip("Z coordinate the player must cross to start the chase.")]
    private float _chaseStartZ = 4.0f;

    private Vector3 _collectorStartPos;
    private readonly List<Material> _originalMaterials = new List<Material>();
    private readonly List<bool> _tileDisabling = new List<bool>();
    private bool _chaseActive = false;
    private bool _isResetting = false;
    private int _chaseGeneration = 0;

    private void Awake()
    {
        if (_giantCollector != null)
        {
            _collectorStartPos = _giantCollector.position;
        }

        if (_player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        for (int i = 0; i < _runwayTiles.Count; i++)
        {
            GameObject tile = _runwayTiles[i];
            Material mat = null;
            if (tile != null)
            {
                MeshRenderer mr = tile.GetComponent<MeshRenderer>();
                if (mr != null) mat = mr.sharedMaterial;
            }
            _originalMaterials.Add(mat);
            _tileDisabling.Add(false);
        }
    }

    private void OnEnable()
    {
        VoidKillplane.OnPlayerFellInVoid += HandleVoidFall;
    }

    private void OnDisable()
    {
        VoidKillplane.OnPlayerFellInVoid -= HandleVoidFall;
    }

    private void Update()
    {
        if (_player == null || _isResetting) return;

        if (!_chaseActive)
        {
            if (_player.position.z >= _chaseStartZ)
            {
                BeginChase();
            }
            return;
        }

        // Translate the oversized Garbage Collector along +Z toward the climax gate
        if (_giantCollector != null && _giantCollector.position.z < _maxChaseZ)
        {
            Vector3 pos = _giantCollector.position;
            pos.z = Mathf.Min(pos.z + _chaseSpeed * Time.deltaTime, _maxChaseZ);
            _giantCollector.position = pos;

            // Check if Giant Collector overtakes the player
            if (_player.position.z <= pos.z + _catchHalfExtentZ)
            {
                StartCoroutine(CO_CatchAndResetPlayer());
                return;
            }
        }

        // Disable runway tiles one by one once the player has cleared them or collector reaches them
        float collectorZ = _giantCollector != null ? _giantCollector.position.z : -999f;
        for (int i = 0; i < _runwayTiles.Count; i++)
        {
            GameObject tile = _runwayTiles[i];
            if (tile == null || !tile.activeSelf || _tileDisabling[i]) continue;

            float tileMaxZ = tile.transform.position.z + (tile.transform.localScale.z * 0.5f);
            if (_player.position.z > tileMaxZ + 1.5f || collectorZ >= tile.transform.position.z - 1.0f)
            {
                _tileDisabling[i] = true;
                StartCoroutine(CO_DeallocateTile(i, tile));
            }
        }
    }

    public void BeginChase()
    {
        if (_chaseActive) return;
        _chaseActive = true;

        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.SetObjective("FINAL ESCAPE: Hold [Shift] to outrun the Giant Garbage Collector!");
        }

        if (ScreenGlitchEffect.Instance != null)
        {
            ScreenGlitchEffect.Instance.TriggerGlitch(0.45f, 0.8f);
        }

        AudioManager.Instance?.PlayGCAlert();
        AudioManager.Instance?.SetChaseTension(true);
    }

    public void StopChase()
    {
        _chaseActive = false;
        AudioManager.Instance?.SetChaseTension(false);
    }

    private IEnumerator CO_DeallocateTile(int index, GameObject tile)
    {
        int gen = _chaseGeneration;
        MeshRenderer mr = tile.GetComponent<MeshRenderer>();
        float warnTime = Mathf.Min(0.45f, _tileDeallocateDelay * 0.5f);
        float waitFirst = Mathf.Max(0f, _tileDeallocateDelay - warnTime);

        if (waitFirst > 0f)
        {
            yield return new WaitForSeconds(waitFirst);
        }

        if (gen != _chaseGeneration || !_chaseActive || tile == null) yield break;

        if (mr != null && _warningMaterial != null)
        {
            mr.sharedMaterial = _warningMaterial;
        }

        yield return new WaitForSeconds(warnTime);

        if (gen != _chaseGeneration || !_chaseActive || tile == null) yield break;

        tile.SetActive(false);
    }

    private void HandleVoidFall()
    {
        ResetChaseState();
    }

    private IEnumerator CO_CatchAndResetPlayer()
    {
        _isResetting = true;
        _chaseActive = false;

        if (ScreenGlitchEffect.Instance != null)
        {
            ScreenGlitchEffect.Instance.TriggerGlitch(0.6f, 1.0f);
        }

        yield return new WaitForSeconds(0.45f);

        ResetChaseState();

        if (CheckpointManager.Instance != null)
        {
            CheckpointManager.Instance.RespawnPlayer();
        }

        _isResetting = false;
    }

    public void ResetChaseState()
    {
        _chaseGeneration++;
        _chaseActive = false;
        _isResetting = false;
        AudioManager.Instance?.SetChaseTension(false);

        if (_giantCollector != null)
        {
            _giantCollector.position = _collectorStartPos;
        }

        for (int i = 0; i < _runwayTiles.Count; i++)
        {
            _tileDisabling[i] = false;
            GameObject tile = _runwayTiles[i];
            if (tile == null) continue;

            tile.SetActive(true);
            MeshRenderer mr = tile.GetComponent<MeshRenderer>();
            if (mr != null && _originalMaterials[i] != null)
            {
                mr.sharedMaterial = _originalMaterials[i];
            }
        }

        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.SetObjective("SECTOR 04: THE SERVER CORE - Sprint [Shift] across the runway and leap into Data_Dump_Portal!");
        }
    }
}
