// N.P.C. (Null Pointer Character) - Main Menu Manager v2.2
// Manages: Splash -> Menu transition, modal panels (Controls, About, Credits), scene fade, keyboard focus.
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    // --- PANELS -------------------------------------------------------------
    [Header("Panels")]
    [SerializeField, Tooltip("Introductory splash panel.")]
    private GameObject _splashPanel;

    [SerializeField, Tooltip("Main menu buttons panel.")]
    private GameObject _menuPanel;

    // --- MODALS -------------------------------------------------------------
    [Header("Modals")]
    [SerializeField] private GameObject _controlsModal;
    [SerializeField] private GameObject _aboutModal;
    [SerializeField, Tooltip("Dedicated modal panel for Credits. If left unassigned, falls back to About modal.")]
    private GameObject _creditsModal;

    [SerializeField, Tooltip("Full-screen dim drawn behind any open modal.")]
    private GameObject _modalDim;

    // --- FADE TRANSITIONS ---------------------------------------------------
    [Header("Fade Transitions")]
    [SerializeField, Tooltip("CanvasGroup on SplashPanel for fade.")]
    private CanvasGroup _splashCanvasGroup;

    [SerializeField, Tooltip("CanvasGroup on MenuPanel for fade.")]
    private CanvasGroup _menuCanvasGroup;

    [SerializeField, Range(0.1f, 1f)]
    private float _fadeDuration = 0.3f;

    // --- SPLASH ANIMATION ---------------------------------------------------
    [Header("Splash Screen")]
    [SerializeField] private TextMeshProUGUI _pressAnyKeyText;
    [SerializeField] private float _pulseSpeed = 3.5f;
    [SerializeField, Range(2f, 10f), Tooltip("Seconds before automatically advancing to the main menu if no key is pressed.")]
    private float _splashAutoAdvanceDelay = 4.0f;

    // --- SCENE LOADING ------------------------------------------------------
    [Header("Scene Loading")]
    [SerializeField] private string _firstLevelSceneName = "Level01_BrokenVillage";

    // --- TERMINAL POLISH ----------------------------------------------------
    [Header("Terminal Visuals")]
    [SerializeField] private TextMeshProUGUI _menuSubtitleText;
    private string _baseSubtitleText;
    private Coroutine _cursorCoroutine;

    // --- FADE OVERLAY (for scene transition) --------------------------------
    [Header("Scene Transition Overlay")]
    [SerializeField, Tooltip("Full-screen black Image with CanvasGroup for fade-to-black. Create as last child of Canvas.")]
    private CanvasGroup _fadeOverlay;

    [SerializeField, Range(0.3f, 2f)]
    private float _sceneTransitionDuration = 0.6f;

    private GameObject _settingsModal;

    // --- PRIVATE STATE ------------------------------------------------------
    private bool _inSplashState = true;
    private bool _isTransitioning;
    private bool _isLoadingScene;
    private Color _pulseBaseColor;
    private float _startTime;

    private GameObject _lastMenuSelection;

    // ========================================================================
    // LIFECYCLE
    // ========================================================================

    private void Start()
    {
        _startTime = Time.time;

        // Panel visibility
        SetPanelActive(_splashPanel, true);
        SetPanelActive(_menuPanel, false);
        SetPanelActive(_controlsModal, false);
        SetPanelActive(_aboutModal, false);
        if (_creditsModal != null && _creditsModal != _aboutModal)
        {
            SetPanelActive(_creditsModal, false);
        }

        // CanvasGroup init
        if (_splashCanvasGroup != null) _splashCanvasGroup.alpha = 1f;
        if (_menuCanvasGroup != null) _menuCanvasGroup.alpha = 0f;
        if (_fadeOverlay != null)
        {
            _fadeOverlay.alpha = 0f;
            _fadeOverlay.gameObject.SetActive(true);
        }

        // Splash pulse color
        if (_pressAnyKeyText != null)
        {
            _pulseBaseColor = _pressAnyKeyText.color;
        }

        // Cache base subtitle text
        if (_menuSubtitleText != null)
        {
            _baseSubtitleText = _menuSubtitleText.text;
        }

        // Cursor
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetPanelActive(_modalDim, false);
        SetMenuDimmed(false);

        // Every button gets the terminal click sound
        foreach (Button btn in GetComponentsInChildren<Button>(true))
        {
            btn.onClick.AddListener(() => AudioManager.Instance?.PlayUIClick());
        }
    }

    private void Update()
    {
        if (_inSplashState)
        {
            PulsePressAnyKey();

            float elapsed = Time.time - _startTime;

            // Advance if user presses any key/click OR if timer expires without input
            if ((elapsed > 0.1f && (Input.anyKeyDown || Input.GetMouseButtonDown(0))) ||
                (elapsed >= _splashAutoAdvanceDelay))
            {
                TransitionToMenu();
            }
        }
        else
        {
            HandleMenuShortcuts();
        }
    }

    // ========================================================================
    // SPLASH -> MENU TRANSITION
    // ========================================================================

    public void TransitionToMenu()
    {
        if (_isTransitioning || !_inSplashState) return;
        _isTransitioning = true;
        _inSplashState = false;
        StartCoroutine(CO_FadeSplashToMenu());
    }

    private IEnumerator CO_FadeSplashToMenu()
    {
        // Fade out splash
        yield return CO_FadeCanvasGroup(_splashCanvasGroup, 1f, 0f, _fadeDuration);

        SetPanelActive(_splashPanel, false);
        SetPanelActive(_menuPanel, true);
        StartTerminalCursor();
        FocusFirstButton(_menuPanel);

        // Fade in menu
        yield return CO_FadeCanvasGroup(_menuCanvasGroup, 0f, 1f, _fadeDuration);

        _isTransitioning = false;
    }

    // ========================================================================
    // MODAL MANAGEMENT
    // ========================================================================

    private GameObject EffectiveCreditsModal => _creditsModal != null ? _creditsModal : _aboutModal;

    public void OpenControls() => OpenModal(_controlsModal);
    public void CloseControls() => CloseModal(_controlsModal);

    public void OpenAbout() => OpenModal(_aboutModal);
    public void CloseAbout() => CloseModal(_aboutModal);

    public void OpenCredits() => OpenModal(EffectiveCreditsModal);
    public void CloseCredits() => CloseModal(EffectiveCreditsModal);

    public void OpenSettings()
    {
        if (_isTransitioning) return;
        if (_settingsModal == null)
        {
            _settingsModal = GameSettings.GetOrCreateSettingsModal(transform, CloseSettings);
        }
        GameSettings.RefreshSettingsModal(_settingsModal);
        if (_settingsModal != null)
        {
            RememberMenuSelection();
            SetPanelActive(_modalDim, true);
            SetMenuDimmed(true);
            _settingsModal.SetActive(true);
            GameSettings.FocusDefaultButton(_settingsModal);
        }
    }

    public void CloseSettings()
    {
        if (_settingsModal != null)
        {
            _settingsModal.SetActive(false);
        }
        SetPanelActive(_modalDim, false);
        SetMenuDimmed(false);
        RestoreMenuSelection();
    }

    private void OpenModal(GameObject modal)
    {
        if (modal == null || _isTransitioning) return;
        RememberMenuSelection();
        SetPanelActive(_modalDim, true);
        SetMenuDimmed(true);
        modal.SetActive(true);
        FocusFirstButton(modal);

        // Reset vertical scroll position to top whenever a modal opens
        ScrollRect[] scrollRects = modal.GetComponentsInChildren<ScrollRect>(true);
        foreach (ScrollRect sr in scrollRects)
        {
            sr.verticalNormalizedPosition = 1f;
            sr.horizontalNormalizedPosition = 0f;
        }

        var cg = modal.GetComponent<CanvasGroup>();
        if (cg != null)
        {
            cg.alpha = 0f;
            StartCoroutine(CO_FadeCanvasGroup(cg, 0f, 1f, _fadeDuration * 0.5f));
        }
    }

    private void CloseModal(GameObject modal)
    {
        if (modal == null) return;
        SetPanelActive(_modalDim, false);
        SetMenuDimmed(false);
        RestoreMenuSelection();

        var cg = modal.GetComponent<CanvasGroup>();
        if (cg != null)
        {
            StartCoroutine(CO_FadeAndDeactivate(cg, modal, _fadeDuration * 0.5f));
        }
        else
        {
            modal.SetActive(false);
        }
    }

    private IEnumerator CO_FadeAndDeactivate(CanvasGroup cg, GameObject go, float duration)
    {
        yield return CO_FadeCanvasGroup(cg, 1f, 0f, duration);
        go.SetActive(false);
        cg.alpha = 1f; // Reset for next open
    }

    // ========================================================================
    // PLAY GAME (with fade-to-black)
    // ========================================================================

    public void PlayGame()
    {
        if (_isLoadingScene) return;
        _isLoadingScene = true;
        ServerCountdown.ResetSessionTimer();
        HUDManager.ResetSessionState();
        StartCoroutine(CO_FadeAndLoadScene());
    }

    private IEnumerator CO_FadeAndLoadScene()
    {
        // Fade overlay to black
        yield return CO_FadeCanvasGroup(_fadeOverlay, 0f, 1f, _sceneTransitionDuration);

        Debug.Log("[MainMenu] Launching: " + _firstLevelSceneName);
        SceneManager.LoadScene(_firstLevelSceneName);
    }

    // ========================================================================
    // QUIT
    // ========================================================================

    public void QuitGame()
    {
        Debug.Log("[MainMenu] Exiting application...");
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ========================================================================
    // MENU SHORTCUTS & NAVIGATION
    // ========================================================================

    private void HandleMenuShortcuts()
    {
        if (_isLoadingScene || _isTransitioning) return;

        GameObject creditsTarget = EffectiveCreditsModal;
        bool isModalOpen = (_controlsModal != null && _controlsModal.activeSelf) ||
                           (_aboutModal != null && _aboutModal.activeSelf) ||
                           (_settingsModal != null && _settingsModal.activeSelf) ||
                           (creditsTarget != null && creditsTarget.activeSelf);

        if (isModalOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_settingsModal != null && _settingsModal.activeSelf) CloseSettings();
                else if (_controlsModal != null && _controlsModal.activeSelf) CloseControls();
                else if (creditsTarget != null && creditsTarget.activeSelf && creditsTarget != _aboutModal) CloseCredits();
                else if (_aboutModal != null && _aboutModal.activeSelf) CloseAbout();
            }
            return;
        }

        // Terminal hotkeys [01] - [05]
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
        {
            PlayGame();
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
        {
            OpenControls();
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
        {
            OpenAbout();
        }
        else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4))
        {
            OpenSettings();
        }
        else if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5))
        {
            QuitGame();
        }

        // Arrow keys / WASD always land on a button, even after clicking empty space
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
            (Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.5f || Input.GetKeyDown(KeyCode.Tab)))
        {
            FocusFirstButton(_menuPanel);
        }
    }

    // ========================================================================
    // KEYBOARD FOCUS
    // ========================================================================

    private void FocusFirstButton(GameObject root)
    {
        if (root == null || EventSystem.current == null) return;
        Button first = root.GetComponentInChildren<Button>();
        if (first != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }

    private void RememberMenuSelection()
    {
        if (EventSystem.current == null) return;
        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null && _menuPanel != null && current.transform.IsChildOf(_menuPanel.transform))
        {
            _lastMenuSelection = current;
        }
    }

    private void RestoreMenuSelection()
    {
        if (EventSystem.current == null) return;
        if (_lastMenuSelection != null && _lastMenuSelection.activeInHierarchy)
        {
            EventSystem.current.SetSelectedGameObject(_lastMenuSelection);
        }
        else
        {
            FocusFirstButton(_menuPanel);
        }
    }

    private void StartTerminalCursor()
    {
        if (_cursorCoroutine != null) StopCoroutine(_cursorCoroutine);
        if (_menuSubtitleText != null)
        {
            _cursorCoroutine = StartCoroutine(CO_TerminalCursor());
        }
    }

    private IEnumerator CO_TerminalCursor()
    {
        bool cursorOn = false;
        while (true)
        {
            cursorOn = !cursorOn;
            if (_menuSubtitleText != null)
            {
                _menuSubtitleText.text = cursorOn
                    ? _baseSubtitleText + " <color=#00F0FF>_</color>"
                    : _baseSubtitleText + " <color=#00000000>_</color>";
            }
            yield return new WaitForSecondsRealtime(0.53f);
        }
    }

    // ========================================================================
    // SPLASH PULSE ANIMATION
    // ========================================================================

    private void PulsePressAnyKey()
    {
        if (_pressAnyKeyText == null) return;
        float alpha = Mathf.PingPong(Time.time * _pulseSpeed, 1f);
        Color c = _pulseBaseColor;
        c.a = Mathf.Lerp(0.25f, 1f, alpha);
        _pressAnyKeyText.color = c;
    }

    // ========================================================================
    // UTILITY
    // ========================================================================

    private IEnumerator CO_FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
    {
        if (cg == null) yield break;
        float elapsed = 0f;
        cg.alpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        cg.alpha = to;
    }

    // Pushes the main menu into the background while a modal is open
    private void SetMenuDimmed(bool dimmed)
    {
        if (_menuCanvasGroup == null || _inSplashState) return;
        _menuCanvasGroup.alpha = dimmed ? 0.25f : 1f;
    }

    private void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null) panel.SetActive(active);
    }
}