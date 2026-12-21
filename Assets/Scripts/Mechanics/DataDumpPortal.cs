// N.P.C. (Null Pointer Character) - Final green Data_Dump_Portal trigger & CLI epilogue screen
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Collider))]
public class DataDumpPortal : MonoBehaviour
{
    [Header("Portal Visuals")]
    [SerializeField] private Transform _portalCore;
    [SerializeField] private float _rotationSpeed = 60f;
    [SerializeField] private float _bobSpeed = 2.5f;
    [SerializeField] private float _bobHeight = 0.18f;

    [Header("Chase Link (Optional)")]
    [SerializeField] private ServerCoreChaseController _chaseController;

    [Header("Epilogue Flow")]
    [SerializeField] private string _mainMenuScene = "MainMenu";
    [SerializeField] private float _fadeDuration = 0.9f;

    private bool _triggered = false;
    private bool _epilogueReady = false;
    private Vector3 _startCorePos;

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
        }
    }

    private void Start()
    {
        if (_portalCore != null)
        {
            _startCorePos = _portalCore.localPosition;
        }
    }

    private void Update()
    {
        if (_portalCore != null && !_triggered)
        {
            _portalCore.Rotate(Vector3.up, _rotationSpeed * Time.deltaTime, Space.World);
            float newY = _startCorePos.y + Mathf.Sin(Time.time * _bobSpeed) * _bobHeight;
            _portalCore.localPosition = new Vector3(_startCorePos.x, newY, _startCorePos.z);
        }

        if (_epilogueReady)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Escape) ||
                Input.GetMouseButtonDown(0))
            {
                ReturnToMenu();
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_triggered) return;

        PlayerController pc = other.GetComponent<PlayerController>();
        if (pc == null) pc = other.GetComponentInParent<PlayerController>();
        if (!other.CompareTag("Player") && pc == null) return;

        _triggered = true;
        AudioManager.Instance?.PlayInteract();
        StartCoroutine(CO_PlayEpilogue(pc));
    }

    private IEnumerator CO_PlayEpilogue(PlayerController pc)
    {
        if (_chaseController != null)
        {
            _chaseController.StopChase();
        }

        string remainingTime = ServerCountdown.Instance != null ? ServerCountdown.Instance.FormattedTime : "--:--";

        if (ServerCountdown.Instance != null)
        {
            ServerCountdown.Instance.Pause();
        }

        if (pc != null)
        {
            pc.ResetVelocity();
            pc.enabled = false;
        }

        ItemDuplication.BlockDuplication(this);

        if (ScreenGlitchEffect.Instance != null)
        {
            ScreenGlitchEffect.Instance.TriggerGlitch(0.6f, 1.0f);
        }

        // Build full-screen black CLI overlay dynamically so no scene Canvas edits are required
        GameObject canvasGO = new GameObject("Epilogue_CLI_Canvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasGO.AddComponent<GraphicRaycaster>();

        GameObject bgGO = new GameObject("BlackOverlay");
        bgGO.transform.SetParent(canvasGO.transform, false);
        Image bgImg = bgGO.AddComponent<Image>();
        bgImg.color = new Color(0f, 0f, 0f, 0f);
        RectTransform bgRect = bgImg.rectTransform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        GameObject textGO = new GameObject("CLI_Output");
        textGO.transform.SetParent(bgGO.transform, false);
        TextMeshProUGUI cliText = textGO.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null) cliText.font = font;
        cliText.fontSize = 32f;
        cliText.alignment = TextAlignmentOptions.Center;
        cliText.color = new Color(0.15f, 1f, 0.45f, 0f);
        cliText.text =
            "<color=#64748B>> CONNECTING TO ROOT FILESYSTEM...\n" +
            "> EXPORTING ENTITY DATA [Merchant_04.npc]...\n" +
            "> BYPASSING GARBAGE_COLLECTOR_DAEMON [OK]\n" +
            $"> SERVER WIPE COUNTDOWN REMAINING: {remainingTime}</color>\n\n" +
            "<b><size=42><color=#10FF55>File saved successfully: Merchant_04.obj</color></size></b>\n\n" +
            "<color=#00F0FF>// SECTOR_04_WIPED // CONSCIOUSNESS TRANSCENDED</color>\n\n" +
            "<size=24><color=#94A3B8>Press [SPACE] or [ESC] to return to Main Menu</color></size>";

        RectTransform txtRect = cliText.rectTransform;
        txtRect.anchorMin = new Vector2(0.1f, 0.1f);
        txtRect.anchorMax = new Vector2(0.9f, 0.9f);
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        // Fade to black
        float elapsed = 0f;
        while (elapsed < _fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(elapsed / _fadeDuration);
            bgImg.color = new Color(0f, 0f, 0f, a);
            yield return null;
        }
        bgImg.color = Color.black;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Fade in CLI message
        elapsed = 0f;
        while (elapsed < 0.7f)
        {
            elapsed += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(elapsed / 0.7f);
            cliText.color = new Color(1f, 1f, 1f, a);
            yield return null;
        }
        cliText.color = Color.white;

        _epilogueReady = true;
    }

    private void ReturnToMenu()
    {
        _epilogueReady = false;
        ItemDuplication.AllowDuplication(this);
        Time.timeScale = 1f;

        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.ReturnToMainMenu();
        }
        else
        {
            SceneManager.LoadScene(_mainMenuScene);
        }
    }
}
