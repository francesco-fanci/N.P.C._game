// N.P.C. (Null Pointer Character) - Persistent audio manager for music, ambient drone, SFX, and listener safety
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    private const string ResourcePath = "AudioManager";

    public static AudioManager Instance { get; private set; }

    [Header("Clips")]
    [SerializeField] private AudioClip _ambientDroneClip;
    [SerializeField] private AudioClip _uiClickClip;
    [SerializeField] private AudioClip _duplicateClip;
    [SerializeField] private AudioClip _errorClip;
    [SerializeField] private AudioClip _jumpClip;
    [SerializeField] private AudioClip _landClip;
    [SerializeField] private AudioClip _interactClip;
    [SerializeField] private AudioClip _gcAlertClip;
    [SerializeField] private AudioClip _glitchClip;

    [Header("Music")]
    [SerializeField, Tooltip("Calm synth loop for the main menu.")]
    private AudioClip _menuMusic;

    [SerializeField, Tooltip("Warm fantasy loop for the rendered village (Level 01).")]
    private AudioClip _villageMusic;

    [SerializeField, Tooltip("Synthwave loop for the backstage levels (Level 02-04).")]
    private AudioClip _backstageMusic;

    [SerializeField, Range(0f, 1f)] private float _musicVolume = 0.32f;
    [SerializeField] private float _musicFadeTime = 1.2f;

    [Header("Mix")]
    [SerializeField] private float _menuAmbientVolume = 0.12f;
    [SerializeField] private float _levelAmbientVolume = 0.20f;
    [SerializeField] private float _climaxAmbientVolume = 0.28f;

    private AudioSource _ambientSource;
    private AudioSource _sfxSource;
    private AudioSource _musicSource;
    private Coroutine _musicFade;
    private bool _isChaseTensionActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static AudioManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameObject prefab = Resources.Load<GameObject>(ResourcePath);
        if (prefab != null)
        {
            GameObject instance = Instantiate(prefab);
            instance.name = "AudioManager";
            return instance.GetComponent<AudioManager>();
        }

        GameObject fallback = new GameObject("AudioManager");
        return fallback.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        SetupSources();
        GameSettings.ApplyAll();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void Start()
    {
        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void SetupSources()
    {
        _ambientSource = gameObject.AddComponent<AudioSource>();
        _ambientSource.loop = true;
        _ambientSource.playOnAwake = false;
        _ambientSource.spatialBlend = 0f;
        _ambientSource.clip = _ambientDroneClip;

        _musicSource = gameObject.AddComponent<AudioSource>();
        _musicSource.loop = true;
        _musicSource.playOnAwake = false;
        _musicSource.spatialBlend = 0f;
        _musicSource.volume = 0f;
        _musicSource.ignoreListenerPause = true;

        _sfxSource = gameObject.AddComponent<AudioSource>();
        _sfxSource.loop = false;
        _sfxSource.playOnAwake = false;
        _sfxSource.spatialBlend = 0f;
        _sfxSource.ignoreListenerPause = true;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _isChaseTensionActive = false;
        EnsureSingleAudioListener();
        GameSettings.ApplyAll();
        UpdateAmbientForScene(scene.name);
        UpdateMusicForScene(scene.name);
    }

    private void UpdateMusicForScene(string sceneName)
    {
        AudioClip clip = sceneName == "MainMenu" ? _menuMusic
            : sceneName == "Level01_BrokenVillage" ? _villageMusic
            : _backstageMusic;

        if (_musicSource == null || clip == null) return;
        if (_musicSource.clip == clip && _musicSource.isPlaying)
        {
            _musicSource.pitch = 1f;
            return;
        }

        if (_musicFade != null) StopCoroutine(_musicFade);
        _musicFade = StartCoroutine(CrossfadeMusic(clip));
    }

    private System.Collections.IEnumerator CrossfadeMusic(AudioClip next)
    {
        float start = _musicSource.volume;
        for (float t = 0f; t < _musicFadeTime * 0.5f && _musicSource.isPlaying; t += Time.unscaledDeltaTime)
        {
            _musicSource.volume = Mathf.Lerp(start, 0f, t / (_musicFadeTime * 0.5f));
            yield return null;
        }

        _musicSource.clip = next;
        _musicSource.pitch = 1f;
        _musicSource.volume = 0f;
        _musicSource.Play();

        for (float t = 0f; t < _musicFadeTime; t += Time.unscaledDeltaTime)
        {
            _musicSource.volume = Mathf.Lerp(0f, _musicVolume, t / _musicFadeTime);
            yield return null;
        }
        _musicSource.volume = _musicVolume;
        _musicFade = null;
    }

    private void EnsureSingleAudioListener()
    {
        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        if (listeners.Length == 0)
        {
            Camera mainCam = Camera.main;
            GameObject host = mainCam != null ? mainCam.gameObject : gameObject;
            host.AddComponent<AudioListener>();
            return;
        }

        // Keep the first enabled listener and disable duplicates to avoid Unity console warnings.
        bool keptOne = false;
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] == null) continue;
            if (!keptOne && listeners[i].enabled)
            {
                keptOne = true;
            }
            else if (keptOne)
            {
                listeners[i].enabled = false;
            }
        }

        if (!keptOne && listeners[0] != null)
        {
            listeners[0].enabled = true;
        }
    }

    private void UpdateAmbientForScene(string sceneName)
    {
        if (_ambientSource == null || _ambientDroneClip == null) return;

        if (sceneName == "MainMenu")
        {
            _ambientSource.volume = _menuAmbientVolume;
            _ambientSource.pitch = 0.94f;
        }
        else if (sceneName == "Level01_BrokenVillage")
        {
            // The rendered village keeps only a faint hum under the fantasy music
            _ambientSource.volume = _levelAmbientVolume * 0.35f;
            _ambientSource.pitch = 1.0f;
        }
        else if (sceneName == "Level04_ServerCore")
        {
            _ambientSource.volume = _climaxAmbientVolume;
            _ambientSource.pitch = 1.08f;
        }
        else
        {
            _ambientSource.volume = _levelAmbientVolume;
            _ambientSource.pitch = 1.0f;
        }

        if (!_ambientSource.isPlaying)
        {
            _ambientSource.Play();
        }
    }

    public void SetChaseTension(bool active)
    {
        _isChaseTensionActive = active;
        if (_musicSource != null && _musicSource.clip == _backstageMusic)
        {
            _musicSource.pitch = active ? 1.12f : 1f;
        }
        if (_ambientSource == null) return;

        _ambientSource.pitch = _isChaseTensionActive ? 1.18f : 1.05f;
        _ambientSource.volume = _isChaseTensionActive ? _climaxAmbientVolume * 1.2f : _levelAmbientVolume;
    }

    private void PlayClip(AudioClip clip, float volume = 1f, float pitchMin = 1f, float pitchMax = 1f)
    {
        if (_sfxSource == null || clip == null) return;
        _sfxSource.pitch = pitchMin == pitchMax ? pitchMin : Random.Range(pitchMin, pitchMax);
        _sfxSource.PlayOneShot(clip, volume);
    }

    public void PlayUIClick() => PlayClip(_uiClickClip, 0.7f, 0.98f, 1.03f);
    public void PlayDuplicate() => PlayClip(_duplicateClip, 0.75f, 0.96f, 1.05f);
    public void PlayError() => PlayClip(_errorClip, 0.7f, 1f, 1f);
    public void PlayJump() => PlayClip(_jumpClip, 0.55f, 0.96f, 1.04f);
    public void PlayLand() => PlayClip(_landClip, 0.45f, 0.92f, 1.05f);
    public void PlayInteract() => PlayClip(_interactClip, 0.75f, 0.98f, 1.03f);
    public void PlayGCAlert() => PlayClip(_gcAlertClip, 0.85f, 0.98f, 1.02f);
    public void PlayGlitch(float volume = 0.65f) => PlayClip(_glitchClip, volume, 0.95f, 1.05f);
}
