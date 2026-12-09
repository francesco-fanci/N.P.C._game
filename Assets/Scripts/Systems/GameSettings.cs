// N.P.C. (Null Pointer Character) - Persistent user settings (Master Volume & Mouse Sensitivity) and modal builder
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class GameSettings
{
    private const string VolumeKey = "NPC_MasterVolume";
    private const string SensitivityKey = "NPC_MouseSensitivity";

    public const float DefaultVolume = 0.80f;
    public const float DefaultSensitivity = 2.0f;
    public const float MinSensitivity = 0.5f;
    public const float MaxSensitivity = 5.0f;

    public static float MasterVolume
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
        set
        {
            PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            ApplyAudio();
        }
    }

    public static float MouseSensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity), MinSensitivity, MaxSensitivity);
        set
        {
            PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
            PlayerPrefs.Save();
            ApplyCamera();
        }
    }

    public static void ResetToDefaults()
    {
        MasterVolume = DefaultVolume;
        MouseSensitivity = DefaultSensitivity;
    }

    public static void ApplyAll()
    {
        ApplyAudio();
        ApplyCamera();
    }

    private static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;
    }

    private static void ApplyCamera()
    {
        PlayerCamera[] cameras = UnityEngine.Object.FindObjectsByType<PlayerCamera>(FindObjectsSortMode.None);
        float sens = MouseSensitivity;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null)
            {
                cameras[i].MouseSensitivity = sens;
            }
        }
    }

    /// <summary>
    /// Creates (once) or toggles the cyber-terminal Settings modal under the provided Canvas transform.
    /// </summary>
    public static GameObject GetOrCreateSettingsModal(Transform canvasRoot, Action onClosed = null)
    {
        if (canvasRoot == null) return null;

        Transform existing = canvasRoot.Find("SettingsModal");
        if (existing != null)
        {
            return existing.gameObject;
        }

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        // Full-screen dim backdrop
        GameObject modal = CreatePanel("SettingsModal", canvasRoot, new Color(0.01f, 0.02f, 0.05f, 0.88f), true);
        RectTransform modalRect = modal.GetComponent<RectTransform>();
        modalRect.anchorMin = Vector2.zero;
        modalRect.anchorMax = Vector2.one;
        modalRect.sizeDelta = Vector2.zero;

        // Centered card
        GameObject card = CreatePanel("SettingsCard", modal.transform, new Color(0.02f, 0.05f, 0.10f, 0.98f), true);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(600f, 380f);

        // Top cyan accent bar
        GameObject topBar = CreatePanel("TopBar", card.transform, new Color(0f, 0.94f, 1f, 1f), false);
        RectTransform barRect = topBar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.anchoredPosition = Vector2.zero;
        barRect.sizeDelta = new Vector2(0f, 4f);

        // Title
        CreateLabel("SettingsTitle", card.transform, font,
            "<b><color=#00F0FF>[ SYSTEM SETTINGS // AUDIO & INPUT ]</color></b>",
            20f, new Vector2(0f, 138f), new Vector2(540f, 40f), TextAlignmentOptions.Center);

        // Volume row
        TextMeshProUGUI volValueText = null;
        Image volFill = null;
        CreateSettingRow(
            "VolumeRow", card.transform, font, new Vector2(0f, 52f),
            "MASTER VOLUME",
            out volValueText, out volFill,
            () => { MasterVolume = Mathf.Round((MasterVolume - 0.1f) * 10f) / 10f; },
            () => { MasterVolume = Mathf.Round((MasterVolume + 0.1f) * 10f) / 10f; }
        );

        // Mouse sensitivity row
        TextMeshProUGUI sensValueText = null;
        Image sensFill = null;
        CreateSettingRow(
            "SensitivityRow", card.transform, font, new Vector2(0f, -34f),
            "MOUSE SENSITIVITY",
            out sensValueText, out sensFill,
            () => { MouseSensitivity = Mathf.Round((MouseSensitivity - 0.25f) * 4f) / 4f; },
            () => { MouseSensitivity = Mathf.Round((MouseSensitivity + 0.25f) * 4f) / 4f; }
        );

        Action refreshUI = () =>
        {
            if (volValueText != null) volValueText.text = Mathf.RoundToInt(MasterVolume * 100f) + "%";
            if (volFill != null) volFill.fillAmount = MasterVolume;

            if (sensValueText != null) sensValueText.text = MouseSensitivity.ToString("0.00") + "x";
            if (sensFill != null) sensFill.fillAmount = Mathf.InverseLerp(MinSensitivity, MaxSensitivity, MouseSensitivity);
        };

        // Wire refresh into step buttons
        Button[] rowButtons = card.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < rowButtons.Length; i++)
        {
            rowButtons[i].onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlayUIClick();
                refreshUI();
            });
        }

        // Bottom buttons
        Button resetBtn = CreateButton("Button_ResetSettings", card.transform, font,
            "[ RESET DEFAULTS ]", new Vector2(-125f, -135f), new Vector2(220f, 42f),
            new Color(0.12f, 0.18f, 0.26f, 0.95f));
        resetBtn.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlayUIClick();
            ResetToDefaults();
            refreshUI();
        });

        Button closeBtn = CreateButton("Button_CloseSettings", card.transform, font,
            "<b>[ CLOSE ]</b>", new Vector2(125f, -135f), new Vector2(220f, 42f),
            new Color(0.08f, 0.26f, 0.36f, 0.95f));
        closeBtn.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlayUIClick();
            modal.SetActive(false);
            onClosed?.Invoke();
        });

        refreshUI();
        modal.SetActive(false);
        return modal;
    }

    public static void RefreshSettingsModal(GameObject modal)
    {
        if (modal == null) return;
        Transform volVal = modal.transform.Find("SettingsCard/VolumeRow/ValueText");
        Transform volFillTf = modal.transform.Find("SettingsCard/VolumeRow/BarBg/BarFill");
        if (volVal != null && volVal.TryGetComponent<TextMeshProUGUI>(out var vt))
            vt.text = Mathf.RoundToInt(MasterVolume * 100f) + "%";
        if (volFillTf != null && volFillTf.TryGetComponent<Image>(out var vf))
            vf.fillAmount = MasterVolume;

        Transform sensVal = modal.transform.Find("SettingsCard/SensitivityRow/ValueText");
        Transform sensFillTf = modal.transform.Find("SettingsCard/SensitivityRow/BarBg/BarFill");
        if (sensVal != null && sensVal.TryGetComponent<TextMeshProUGUI>(out var st))
            st.text = MouseSensitivity.ToString("0.00") + "x";
        if (sensFillTf != null && sensFillTf.TryGetComponent<Image>(out var sf))
            sf.fillAmount = Mathf.InverseLerp(MinSensitivity, MaxSensitivity, MouseSensitivity);
    }

    private static void CreateSettingRow(
        string name, Transform parent, TMP_FontAsset font, Vector2 anchoredPos, string label,
        out TextMeshProUGUI valueText, out Image barFill, Action onDecrease, Action onIncrease)
    {
        GameObject row = new GameObject(name, typeof(RectTransform));
        row.transform.SetParent(parent, false);
        RectTransform rect = row.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(520f, 64f);

        CreateLabel("Label", row.transform, font, label, 15f,
            new Vector2(-145f, 16f), new Vector2(220f, 26f), TextAlignmentOptions.Left);

        valueText = CreateLabel("ValueText", row.transform, font, "100%", 15f,
            new Vector2(180f, 16f), new Vector2(140f, 26f), TextAlignmentOptions.Right);
        valueText.color = new Color(0.22f, 0.94f, 1f, 1f);

        Button minusBtn = CreateButton("BtnMinus", row.transform, font, "-",
            new Vector2(-225f, -14f), new Vector2(44f, 32f), new Color(0.10f, 0.20f, 0.32f, 0.95f));
        minusBtn.onClick.AddListener(() => onDecrease?.Invoke());

        // Progress bar background & fill
        GameObject barBg = CreatePanel("BarBg", row.transform, new Color(0.08f, 0.12f, 0.18f, 1f), false);
        RectTransform bgRect = barBg.GetComponent<RectTransform>();
        bgRect.anchoredPosition = new Vector2(0f, -14f);
        bgRect.sizeDelta = new Vector2(380f, 14f);

        GameObject fillObj = CreatePanel("BarFill", barBg.transform, new Color(0f, 0.85f, 1f, 1f), false);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.sizeDelta = Vector2.zero;

        barFill = fillObj.GetComponent<Image>();
        barFill.sprite = CreateSolidWhiteSprite();
        barFill.type = Image.Type.Filled;
        barFill.fillMethod = Image.FillMethod.Horizontal;

        Button plusBtn = CreateButton("BtnPlus", row.transform, font, "+",
            new Vector2(225f, -14f), new Vector2(44f, 32f), new Color(0.10f, 0.20f, 0.32f, 0.95f));
        plusBtn.onClick.AddListener(() => onIncrease?.Invoke());
    }

    private static Sprite _cachedWhiteSprite;

    private static Sprite CreateSolidWhiteSprite()
    {
        if (_cachedWhiteSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            _cachedWhiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        return _cachedWhiteSprite;
    }

    private static GameObject CreatePanel(string name, Transform parent, Color color, bool raycast)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return go;
    }

    private static TextMeshProUGUI CreateLabel(
        string name, Transform parent, TMP_FontAsset font, string text,
        float fontSize, Vector2 pos, Vector2 size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = new Color(0.90f, 0.95f, 1f, 1f);
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button CreateButton(
        string name, Transform parent, TMP_FontAsset font, string label,
        Vector2 pos, Vector2 size, Color normalColor)
    {
        GameObject go = CreatePanel(name, parent, normalColor, true);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        Button btn = go.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = normalColor;
        colors.highlightedColor = new Color(normalColor.r + 0.12f, normalColor.g + 0.18f, normalColor.b + 0.25f, 1f);
        colors.pressedColor = new Color(normalColor.r * 0.6f, normalColor.g * 0.6f, normalColor.b * 0.6f, 1f);
        btn.colors = colors;

        TextMeshProUGUI txt = CreateLabel("Text", go.transform, font, label, 16f, Vector2.zero, size, TextAlignmentOptions.Center);
        txt.fontStyle = FontStyles.Bold;
        RectTransform txtRect = txt.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.sizeDelta = Vector2.zero;

        return btn;
    }
}
