// N.P.C. (Null Pointer Character) - In-game HUD Manager (timer, RAM meter, prompts, modals)
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HUDManager : MonoBehaviour
{
    public static HUDManager Instance;

    [Header("Server Countdown (Top Right)")]
    [SerializeField, Tooltip("Text displaying 'SERVER WIPE IN MM:SS'.")]
    private TextMeshProUGUI _countdownText;

    [SerializeField, Tooltip("Color of the countdown text.")]
    private Color _countdownNormalColor = new Color(0.95f, 0.97f, 1f, 1f);

    [SerializeField, Tooltip("Flash color when under 1 minute.")]
    private Color _countdownUrgentColor = new Color(0.96f, 0.25f, 0.37f, 1f);

    [Header("Memory Leak (Top Left)")]
    [SerializeField, Tooltip("Slider or fill bar showing RAM usage.")]
    private Slider _ramSlider;

    [SerializeField, Tooltip("Text showing RAM usage percentage.")]
    private TextMeshProUGUI _ramUsageText;

    [SerializeField, Tooltip("Text showing active crates (e.g. 'Active Crates: 3/5').")]
    private TextMeshProUGUI _crateCounterText;

    [SerializeField, Tooltip("Warning banner text (e.g. 'MEM_LEAK: OOM WARN').")]
    private TextMeshProUGUI _warningBannerText;

    [Header("RAM Meter Tuning")]
    [SerializeField, Tooltip("Base RAM percentage with 0 crates.")]
    private float _baseRamPercent = 18f;

    [SerializeField, Tooltip("Additional RAM percentage per spawned crate.")]
    private float _ramPerCrate = 16f;

    [SerializeField, Tooltip("Max crates allowed (synced at runtime with the ItemDuplication cap).")]
    private int _maxCrates = 5;

    private Coroutine _limitFlashRoutine;
    private int _lastCrateCount;
    private Color _crateCounterBaseColor = Color.white;

    [Header("Reticle & Prompts")]
    [SerializeField, Tooltip("Center crosshair or reticle dot.")]
    private GameObject _centerReticle;

    [SerializeField, Tooltip("Contextual action prompt (e.g. '[E] Interact / Duplicate Crate').")]
    private TextMeshProUGUI _actionPromptText;

    [Header("Corrupted Dialogue Popup")]
    [SerializeField, Tooltip("Panel for corrupted NPC dialogue.")]
    private GameObject _dialoguePanel;

    [SerializeField, Tooltip("Text inside the corrupted dialogue panel.")]
    private TextMeshProUGUI _dialogueText;

    [Header("Crash Log Modal (Lore)")]
    [SerializeField, Tooltip("Popup modal window for developer crash logs.")]
    private GameObject _crashLogPanel;

    [SerializeField, Tooltip("Title text of crash log.")]
    private TextMeshProUGUI _crashLogTitleText;

    [SerializeField, Tooltip("Body text of crash log.")]
    private TextMeshProUGUI _crashLogBodyText;

    [Header("Sector Victory / Transition Banner")]
    [SerializeField, Tooltip("Banner shown when escaping a sector.")]
    private GameObject _sectorCompleteBanner;

    [SerializeField, Tooltip("Text in the sector complete banner.")]
    private TextMeshProUGUI _sectorCompleteText;

    [Header("Objective Tracker (Top Center)")]
    [SerializeField, Tooltip("Container panel for the active objective.")]
    private GameObject _objectivePanel;

    [SerializeField, Tooltip("Text displaying current objective / protocol.")]
    private TextMeshProUGUI _objectiveText;

    [Header("Pause Menu Modal (Esc)")]
    [SerializeField, Tooltip("Modal window for the pause / debug menu.")]
    private GameObject _pauseMenuPanel;

    [SerializeField, Tooltip("Optional sub-panel displaying keyboard controls & exploit guide.")]
    private GameObject _controlsSubPanel;

    [Header("Prologue Intro Modal")]
    [SerializeField, Tooltip("Modal window shown on level start to introduce world lore.")]
    private GameObject _prologueModal;

    [SerializeField, Tooltip("Show the prologue intro modal on first start.")]
    private bool _showPrologueOnStart = true;

    [Header("Game Over Modal")]
    [SerializeField, Tooltip("Modal window shown when the 20-minute server wipe countdown reaches 00:00.")]
    private GameObject _gameOverModal;

    private static bool _hasShownPrologueThisSession = false;

    private bool _isPaused = false;
    private bool _isGameOver = false;
    private int _lastUnpausedFrame = -1;
    private GameObject _settingsModal;
    private const string CountdownLabel = "<size=34%><color=#94A3B8>SERVER WIPE IN</color></size>\n";
    private static readonly Regex KeyPrefix = new Regex(@"^\s*\[([^\]]+)\]\s*");
    private static readonly Regex KeyTag = new Regex(@"\[([^\]]+)\]");

    public static void ResetSessionState()
    {
        _hasShownPrologueThisSession = false;
        IntroBriefing.ResetSessionState();
    }

    public bool IsPaused
    {
        get
        {
            return _isPaused || _isGameOver || IntroBriefing.IsPlaying ||
                   (_prologueModal != null && _prologueModal.activeSelf) ||
                   Time.frameCount == _lastUnpausedFrame;
        }
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnEnable()
    {
        ItemDuplication.OnCrateDuplicated += HandleCrateCountChanged;
        ItemDuplication.OnCrateLimitReached += HandleCrateLimitReached;
    }

    private void OnDisable()
    {
        ItemDuplication.OnCrateDuplicated -= HandleCrateCountChanged;
        ItemDuplication.OnCrateLimitReached -= HandleCrateLimitReached;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        if (_crateCounterText != null)
        {
            _crateCounterBaseColor = _crateCounterText.color;
        }
        UpdateCrateAndRamDisplay(0);

        if (_gameOverModal != null)
        {
            _gameOverModal.SetActive(false);
        }

        HidePrompt();

        if (_objectiveText != null && string.IsNullOrEmpty(_objectiveText.text))
        {
            SetDefaultObjectiveForScene();
        }
        else if (_objectiveText != null)
        {
            SetObjective(_objectiveText.text);
        }

        UpdateRestartSectorLabel();

        Canvas canvas = GetComponentInParent<Canvas>();
        TMP_FontAsset hudFont = _actionPromptText != null ? _actionPromptText.font : null;

        ControlsHintBar.Create(canvas, hudFont);

        // Sector 01 opens with the spoken intro, which replaces the written prologue
        if (SceneManager.GetActiveScene().name.StartsWith("Level01") && IntroBriefing.TryPlay(canvas, hudFont))
        {
            _hasShownPrologueThisSession = true;
        }

        if (_showPrologueOnStart && _prologueModal != null && !_hasShownPrologueThisSession)
        {
            _hasShownPrologueThisSession = true;
            StartCoroutine(CO_ShowPrologueDelayed());
        }
    }

    private void Update()
    {
        if (_isGameOver) return;

        if (_prologueModal != null && _prologueModal.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                ClosePrologue();
            }
            return;
        }

        UpdateCountdownDisplay();

        // ESC / SPACE belong to the intro while it is playing
        if (IntroBriefing.IsPlaying) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (_settingsModal != null && _settingsModal.activeSelf)
            {
                CloseSettings();
            }
            else if (_controlsSubPanel != null && _controlsSubPanel.activeSelf)
            {
                ToggleControlsModal();
            }
            else
            {
                TogglePause();
            }
        }
    }

    // Update the server wipe timer in the top-right
    private void UpdateCountdownDisplay()
    {
        if (_countdownText == null) return;

        if (ServerCountdown.Instance != null)
        {
            _countdownText.text = CountdownLabel + ServerCountdown.Instance.FormattedTime;

            // Flash red if remaining time is under 1 minute
            if (ServerCountdown.Instance.RemainingTime <= 60f)
            {
                float t = Mathf.PingPong(Time.time * 3f, 1f);
                _countdownText.color = Color.Lerp(_countdownNormalColor, _countdownUrgentColor, t);
            }
            else
            {
                _countdownText.color = _countdownNormalColor;
            }
        }
        else
        {
            _countdownText.text = CountdownLabel + "20:00";
        }
    }

    private void HandleCrateCountChanged(int currentCount)
    {
        UpdateCrateAndRamDisplay(currentCount);
    }

    private void HandleCrateLimitReached()
    {
        if (_limitFlashRoutine != null)
        {
            StopCoroutine(_limitFlashRoutine);
        }
        _limitFlashRoutine = StartCoroutine(FlashCrateLimit());
    }

    // Brief red pulse on the memory meter when a duplication is refused
    private System.Collections.IEnumerator FlashCrateLimit()
    {
        if (_warningBannerText != null)
        {
            _warningBannerText.text = "OUT OF MEMORY  \u2022  PRESS [R]";
        }

        Graphic fill = _ramSlider != null && _ramSlider.fillRect != null ? _ramSlider.fillRect.GetComponent<Graphic>() : null;
        Color baseColor = fill != null ? fill.color : Color.white;
        Color alert = new Color(0.96f, 0.25f, 0.37f);

        for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime)
        {
            float pulse = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3.3f));
            if (fill != null) fill.color = Color.Lerp(baseColor, alert, pulse);
            if (_crateCounterText != null) _crateCounterText.color = Color.Lerp(Color.white, alert, pulse);
            yield return null;
        }

        if (fill != null) fill.color = baseColor;
        if (_crateCounterText != null) _crateCounterText.color = _crateCounterBaseColor;
        _limitFlashRoutine = null;
        UpdateCrateAndRamDisplay(_lastCrateCount);
    }

    // Updates the RAM bar and active crates counter based on current active crates
    public void UpdateCrateAndRamDisplay(int crateCount)
    {
        _maxCrates = ItemDuplication.MaxCrates;
        crateCount = Mathf.Clamp(crateCount, 0, _maxCrates);
        _lastCrateCount = crateCount;
        float ramPercent = Mathf.Clamp(_baseRamPercent + (crateCount * _ramPerCrate), 0f, 100f);

        if (_ramSlider != null)
        {
            _ramSlider.value = ramPercent / 100f;
        }

        if (_ramUsageText != null)
        {
            _ramUsageText.text = Mathf.RoundToInt(ramPercent) + "%";
        }

        if (_crateCounterText != null)
        {
            _crateCounterText.text = "CRATES  " + crateCount + " / " + _maxCrates;
        }

        if (_warningBannerText != null)
        {
            if (crateCount >= _maxCrates)
            {
                _warningBannerText.text = "CRATE LIMIT  \u2022  [R] FREE MEMORY";
                _warningBannerText.color = new Color(0.96f, 0.25f, 0.37f);
                _warningBannerText.gameObject.SetActive(true);
            }
            else if (crateCount >= 3)
            {
                _warningBannerText.text = "HEAP PRESSURE HIGH";
                _warningBannerText.color = new Color(0.98f, 0.57f, 0.24f);
                _warningBannerText.gameObject.SetActive(true);
            }
            else
            {
                _warningBannerText.text = "LEAK STABLE";
                _warningBannerText.color = new Color(0.58f, 0.64f, 0.72f);
                _warningBannerText.gameObject.SetActive(true);
            }
        }
    }

    // --- Action Prompts ---

    public void ShowPrompt(string promptText)
    {
        if (_actionPromptText != null)
        {
            // "[E] Talk to Barkeep" -> highlighted key cap followed by the action
            _actionPromptText.text = KeyPrefix.Replace(promptText ?? string.Empty,
                "<color=#22D3EE><b>$1</b></color>   ", 1);
            _actionPromptText.gameObject.SetActive(true);
        }
    }

    public void HidePrompt()
    {
        if (_actionPromptText != null)
        {
            _actionPromptText.text = string.Empty;
            _actionPromptText.gameObject.SetActive(false);
        }
    }

    // Backward-compatible helpers for callers passing a source
    public void SetPrompt(string promptText, object source = null)
    {
        ShowPrompt(promptText);
    }

    public void ClearPrompt(object source = null)
    {
        HidePrompt();
    }

    // --- Corrupted NPC Dialogue Popup ---

    public void ShowCorruptedDialogue(string message = "Error 404: DialogueString Missing\n[Uncaught NullPointerException]", float duration = 4f)
    {
        if (_dialoguePanel != null && _dialogueText != null)
        {
            _dialogueText.text = message;
            _dialoguePanel.SetActive(true);

            CancelInvoke(nameof(HideDialogue));
            Invoke(nameof(HideDialogue), duration);
        }
    }

    public void HideDialogue()
    {
        if (_dialoguePanel != null)
        {
            _dialoguePanel.SetActive(false);
        }
    }

    // --- Crash Log Modal ---

    public void ShowCrashLog(string title, string content)
    {
        if (_crashLogPanel != null)
        {
            if (_crashLogTitleText != null) _crashLogTitleText.text = title;
            if (_crashLogBodyText != null) _crashLogBodyText.text = content;
            _crashLogPanel.SetActive(true);
        }
    }

    public void HideCrashLog()
    {
        if (_crashLogPanel != null)
        {
            _crashLogPanel.SetActive(false);
        }
    }

    // --- Sector Complete Banner ---

    public void ShowSectorComplete(string message = "SECTOR 01 ESCAPED\nENTERING WIREFRAME BACKSTAGE", float duration = 5f)
    {
        if (_sectorCompleteBanner != null && _sectorCompleteText != null)
        {
            _sectorCompleteText.text = message;
            _sectorCompleteBanner.SetActive(true);

            CancelInvoke(nameof(HideSectorComplete));
            if (duration > 0f)
            {
                Invoke(nameof(HideSectorComplete), duration);
            }
        }
    }

    public void HideSectorComplete()
    {
        if (_sectorCompleteBanner != null)
        {
            _sectorCompleteBanner.SetActive(false);
        }
    }

    private void UpdateRestartSectorLabel()
    {
        if (_pauseMenuPanel == null) return;

        Transform textTf = _pauseMenuPanel.transform.Find("Button_RestartSector/Text");
        if (textTf == null || !textTf.TryGetComponent<TextMeshProUGUI>(out var label)) return;

        string number = CurrentSectorNumber();
        label.text = string.IsNullOrEmpty(number) ? "RESTART SECTOR" : "RESTART SECTOR " + number;

        Transform subtitleTf = _pauseMenuPanel.transform.Find("Subtitle");
        if (subtitleTf != null && subtitleTf.TryGetComponent<TextMeshProUGUI>(out var subtitle))
        {
            subtitle.text = string.IsNullOrEmpty(number)
                ? "SERVER EU-04  \u2022  EXECUTION SUSPENDED"
                : "SECTOR " + number + "  \u2022  " + CurrentSectorName();
        }
    }

    private static string CurrentSectorNumber()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName.StartsWith("Level01")) return "01";
        if (sceneName.StartsWith("Level02")) return "02";
        if (sceneName.StartsWith("Level03")) return "03";
        if (sceneName.StartsWith("Level04")) return "04";
        return string.Empty;
    }

    private static string CurrentSectorName()
    {
        switch (CurrentSectorNumber())
        {
            case "01": return "THE BROKEN VILLAGE";
            case "02": return "WIREFRAME BACKSTAGE";
            case "03": return "DE-ALLOCATED ABYSS";
            case "04": return "SERVER CORE";
            default: return string.Empty;
        }
    }

    private void FocusButton(GameObject root, string childName = null)
    {
        if (root == null || EventSystem.current == null) return;
        Button target = null;
        if (!string.IsNullOrEmpty(childName))
        {
            Transform t = root.transform.Find(childName);
            if (t != null) target = t.GetComponent<Button>();
        }
        if (target == null) target = root.GetComponentInChildren<Button>();
        if (target == null) return;
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(target.gameObject);
    }

    private void SetDefaultObjectiveForScene()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName.StartsWith("Level02"))
            SetObjective("SECTOR 02: Navigate the wireframe backstage and evade Garbage Collectors.");
        else if (sceneName.StartsWith("Level03"))
            SetObjective("SECTOR 03: Ascend the abyss and unlock the pressure-plate bulkhead.");
        else if (sceneName.StartsWith("Level04"))
            SetObjective("SECTOR 04: THE SERVER CORE - Sprint [Shift] to Data_Dump_Portal!");
        else
            SetObjective("PROTOCOL 01: Find an exploit to bypass village perimeter before server wipe.");
    }

    // --- Objective Tracker ---

    public void SetObjective(string objective)
    {
        if (_objectiveText != null)
        {
            _objectiveText.text = FormatObjective(objective);
            FitObjectivePanel();
        }
        if (_objectivePanel != null)
        {
            _objectivePanel.SetActive(!string.IsNullOrEmpty(objective));
        }
    }

    // "SECTOR 02: WIREFRAME BACKSTAGE - Do this ([E])" -> cyan sector tag + task, keys highlighted
    private static string FormatObjective(string objective)
    {
        if (string.IsNullOrEmpty(objective)) return string.Empty;
        if (objective.Contains("\n")) return objective;

        string tag = null;
        string task = objective;
        int dash = objective.IndexOf(" - ", System.StringComparison.Ordinal);
        int colon = objective.IndexOf(": ", System.StringComparison.Ordinal);
        if (dash > 0)
        {
            tag = objective.Substring(0, dash);
            task = objective.Substring(dash + 3);
        }
        else if (colon > 0)
        {
            tag = objective.Substring(0, colon);
            task = objective.Substring(colon + 2);
        }

        task = KeyTag.Replace(task, "<color=#22D3EE><b>$1</b></color>");
        return tag == null
            ? task
            : "<color=#22D3EE><b>" + tag.Replace(":", " •") + "</b></color>   " + task;
    }

    // Grows the objective box with its text instead of letting it overflow
    private void FitObjectivePanel()
    {
        if (_objectivePanel == null || _objectiveText == null) return;
        RectTransform panel = _objectivePanel.GetComponent<RectTransform>();
        if (panel == null) return;

        const float maxWidth = 1100f;
        const float padding = 48f;
        Vector2 single = _objectiveText.GetPreferredValues(_objectiveText.text, 10000f, 0f);
        float width = Mathf.Min(single.x + padding, maxWidth);
        Vector2 wrapped = _objectiveText.GetPreferredValues(_objectiveText.text, width - padding + 18f, 0f);
        panel.sizeDelta = new Vector2(width, Mathf.Max(42f, wrapped.y + 18f));
    }

    // --- Pause Menu ---

    public void TogglePause()
    {
        AudioManager.Instance?.PlayUIClick();
        SetPaused(!_isPaused);
    }

    public void ResumeGame()
    {
        AudioManager.Instance?.PlayUIClick();
        SetPaused(false);
    }

    public void SetPaused(bool pause)
    {
        _isPaused = pause;
        Time.timeScale = _isPaused ? 0f : 1f;

        if (_pauseMenuPanel != null)
        {
            _pauseMenuPanel.SetActive(_isPaused);
            if (_isPaused) FocusButton(_pauseMenuPanel, "Button_Resume");
        }

        if (!_isPaused && _controlsSubPanel != null)
        {
            _controlsSubPanel.SetActive(false);
        }

        if (!_isPaused && _settingsModal != null)
        {
            _settingsModal.SetActive(false);
        }

        if (!_isPaused)
        {
            _lastUnpausedFrame = Time.frameCount;
        }

        Cursor.lockState = _isPaused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = _isPaused;
    }

    public void RespawnFromCheckpoint()
    {
        ResumeGame();
        if (CheckpointManager.Instance != null)
        {
            CheckpointManager.Instance.RespawnPlayer();
        }
    }

    public void RestartSector()
    {
        AudioManager.Instance?.PlayUIClick();
        _isGameOver = false;
        ServerCountdown.PrepareSectorRetry();
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex
        );
    }

    public void RetryAfterGameOver()
    {
        RestartSector();
    }

    public void ReturnToMainMenu()
    {
        AudioManager.Instance?.PlayUIClick();
        _isGameOver = false;
        _hasShownPrologueThisSession = false;
        ServerCountdown.ResetSessionTimer();
        ItemDuplication.ResetAllBlocks();
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    public void ShowGameOver()
    {
        if (_isGameOver) return;
        _isGameOver = true;
        _isPaused = false;

        if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(false);
        if (_controlsSubPanel != null) _controlsSubPanel.SetActive(false);
        if (_crashLogPanel != null) _crashLogPanel.SetActive(false);
        if (_prologueModal != null) _prologueModal.SetActive(false);

        if (_gameOverModal != null)
        {
            _gameOverModal.SetActive(true);
            FocusButton(_gameOverModal);
        }

        if (ScreenGlitchEffect.Instance != null)
        {
            ScreenGlitchEffect.Instance.TriggerGlitch(0.6f, 1.0f);
        }

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ToggleControlsModal()
    {
        AudioManager.Instance?.PlayUIClick();
        if (_controlsSubPanel == null) return;

        bool open = !_controlsSubPanel.activeSelf;
        _controlsSubPanel.SetActive(open);

        // The manual replaces the pause card instead of stacking on top of it
        if (_pauseMenuPanel != null && _isPaused)
        {
            _pauseMenuPanel.SetActive(!open);
            if (open) FocusButton(_controlsSubPanel);
            else FocusButton(_pauseMenuPanel, "Button_Controls");
        }
    }

    public void OpenSettings()
    {
        AudioManager.Instance?.PlayUIClick();
        if (_settingsModal == null)
        {
            _settingsModal = GameSettings.GetOrCreateSettingsModal(transform, CloseSettings);
        }
        GameSettings.RefreshSettingsModal(_settingsModal);
        if (_settingsModal != null)
        {
            if (_pauseMenuPanel != null) _pauseMenuPanel.SetActive(false);
            if (_controlsSubPanel != null) _controlsSubPanel.SetActive(false);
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
        if (_isPaused && _pauseMenuPanel != null)
        {
            _pauseMenuPanel.SetActive(true);
            FocusButton(_pauseMenuPanel, "Button_Settings");
        }
    }

    // --- Prologue Modal ---

    private System.Collections.IEnumerator CO_ShowPrologueDelayed()
    {
        yield return new WaitForEndOfFrame();
        ShowPrologue();
    }

    public void NotifyIntroFinished()
    {
        // Swallow the key press that closed the intro so the player doesn't jump
        _lastUnpausedFrame = Time.frameCount;
    }

    public void ShowPrologue()
    {
        if (_prologueModal != null)
        {
            _prologueModal.SetActive(true);
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void ClosePrologue()
    {
        AudioManager.Instance?.PlayUIClick();
        _lastUnpausedFrame = Time.frameCount;
        if (_prologueModal != null)
        {
            _prologueModal.SetActive(false);
        }
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
