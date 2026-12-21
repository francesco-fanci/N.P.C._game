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
        TMP_FontAsset titleFont = Resources.Load<TMP_FontAsset>("Fonts/Orbitron SDF");
        if (titleFont == null) titleFont = font;
        Sprite panelSprite = Resources.Load<Sprite>("UI/UI_PanelRounded");
        Sprite outlineSprite = Resources.Load<Sprite>("UI/UI_PanelOutline");

        // Full-screen dim backdrop
        GameObject modal = CreatePanel("SettingsModal", canvasRoot, new Color(0.008f, 0.016f, 0.035f, 0.78f), true);
        RectTransform modalRect = modal.GetComponent<RectTransform>();
        modalRect.anchorMin = Vector2.zero;
        modalRect.anchorMax = Vector2.one;
        modalRect.sizeDelta = Vector2.zero;

        // Centered card
        GameObject card = CreatePanel("SettingsCard", modal.transform, new Color(0.035f, 0.055f, 0.10f, 0.98f), true);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(640f, 440f);
        MakeSliced(card.GetComponent<Image>(), panelSprite);

        GameObject border = CreatePanel("Border", card.transform, new Color(0.13f, 0.83f, 0.93f, 0.16f), false);
        RectTransform borderRect = border.GetComponent<RectTransform>();
        borderRect.anchorMin = Vector2.zero;
        borderRect.anchorMax = Vector2.one;
        borderRect.sizeDelta = Vector2.zero;
        MakeSliced(border.GetComponent<Image>(), outlineSprite);

        // Title + accent rule
        TextMeshProUGUI title = CreateLabel("SettingsTitle", card.transform, titleFont, "SETTINGS",
            30f, new Vector2(0f, 168f), new Vector2(528f, 48f), TextAlignmentOptions.Left);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 12f;

        GameObject rule = CreatePanel("TitleRule", card.transform, new Color(0.13f, 0.83f, 0.93f, 1f), false);
        RectTransform ruleRect = rule.GetComponent<RectTransform>();
        ruleRect.anchoredPosition = new Vector2(-236f, 132f);
        ruleRect.sizeDelta = new Vector2(56f, 3f);

        // Volume row
        TextMeshProUGUI volValueText = null;
        Image volFill = null;
        CreateSettingRow(
            "VolumeRow", card.transform, font, new Vector2(0f, 62f),
            "MASTER VOLUME",
            out volValueText, out volFill,
            () => { MasterVolume = Mathf.Round((MasterVolume - 0.1f) * 10f) / 10f; },
            () => { MasterVolume = Mathf.Round((MasterVolume + 0.1f) * 10f) / 10f; }
        );

        // Mouse sensitivity row
        TextMeshProUGUI sensValueText = null;
        Image sensFill = null;
        CreateSettingRow(
            "SensitivityRow", card.transform, font, new Vector2(0f, -32f),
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
        Button closeBtn = CreateButton("Button_CloseSettings", card.transform, titleFont,
            "BACK", new Vector2(-148f, -164f), new Vector2(260f, 56f), Color.clear);
        StyleMenuButton(closeBtn, false);
        closeBtn.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlayUIClick();
            modal.SetActive(false);
            onClosed?.Invoke();
        });

        Button resetBtn = CreateButton("Button_ResetSettings", card.transform, titleFont,
            "RESET", new Vector2(148f, -164f), new Vector2(260f, 56f), Color.clear);
        StyleMenuButton(resetBtn, true);
        resetBtn.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlayUIClick();
            ResetToDefaults();
            refreshUI();
        });

        refreshUI();
        modal.SetActive(false);
        return modal;
    }

    /// <summary>Puts keyboard focus on the BACK button so W/S + Enter work as soon as the modal opens.</summary>
    public static void FocusDefaultButton(GameObject modal)
    {
        if (modal == null || UnityEngine.EventSystems.EventSystem.current == null) return;
        Transform back = modal.transform.Find("SettingsCard/Button_CloseSettings");
        if (back == null) return;
        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(back.gameObject);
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

        TextMeshProUGUI rowLabel = CreateLabel("Label", row.transform, font, label, 16f,
            new Vector2(-145f, 16f), new Vector2(220f, 26f), TextAlignmentOptions.Left);
        rowLabel.characterSpacing = 3f;
        rowLabel.color = new Color(0.80f, 0.85f, 0.91f, 1f);

        valueText = CreateLabel("ValueText", row.transform, font, "100%", 15f,
            new Vector2(180f, 16f), new Vector2(140f, 26f), TextAlignmentOptions.Right);
        valueText.color = new Color(0.13f, 0.83f, 0.93f, 1f);

        Button minusBtn = CreateButton("BtnMinus", row.transform, font, "-",
            new Vector2(-225f, -14f), new Vector2(40f, 36f), new Color(1f, 1f, 1f, 0.06f));
        MakeSliced(minusBtn.GetComponent<Image>(), Resources.Load<Sprite>("UI/UI_ButtonRounded"));
        minusBtn.onClick.AddListener(() => onDecrease?.Invoke());

        // Progress bar background & fill
        GameObject barBg = CreatePanel("BarBg", row.transform, new Color(1f, 1f, 1f, 0.08f), false);
        RectTransform bgRect = barBg.GetComponent<RectTransform>();
        bgRect.anchoredPosition = new Vector2(0f, -14f);
        bgRect.sizeDelta = new Vector2(380f, 8f);

        GameObject fillObj = CreatePanel("BarFill", barBg.transform, new Color(0.13f, 0.83f, 0.93f, 1f), false);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.sizeDelta = Vector2.zero;

        barFill = fillObj.GetComponent<Image>();
        barFill.sprite = CreateSolidWhiteSprite();
        barFill.type = Image.Type.Filled;
        barFill.fillMethod = Image.FillMethod.Horizontal;

        Button plusBtn = CreateButton("BtnPlus", row.transform, font, "+",
            new Vector2(225f, -14f), new Vector2(40f, 36f), new Color(1f, 1f, 1f, 0.06f));
        MakeSliced(plusBtn.GetComponent<Image>(), Resources.Load<Sprite>("UI/UI_ButtonRounded"));
        plusBtn.onClick.AddListener(() => onIncrease?.Invoke());
    }

    private static void MakeSliced(Image image, Sprite sprite)
    {
        if (image == null || sprite == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
    }

    // Same look as the main / pause menu buttons: transparent until focused, accent bar on the left
    private static void StyleMenuButton(Button button, bool danger)
    {
        MakeSliced(button.GetComponent<Image>(), Resources.Load<Sprite>("UI/UI_ButtonRounded"));
        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
        {
            label.fontSize = 20f;
            label.fontStyle = FontStyles.Normal;
            label.characterSpacing = 8f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.offsetMin = new Vector2(28f, 0f);
            label.rectTransform.offsetMax = new Vector2(-28f, 0f);
        }
        MenuButtonFX fx = button.gameObject.AddComponent<MenuButtonFX>();
        fx.SetAccent(danger ? MenuButtonFX.Accent.Danger : MenuButtonFX.Accent.Cyan);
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
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.6f, 2.4f, 2.6f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        colors.colorMultiplier = 2f;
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
