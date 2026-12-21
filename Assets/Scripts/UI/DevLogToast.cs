// N.P.C. (Null Pointer Character) - "DEV LOG" HUD panel used by the programmer notes left in the levels.
// Instead of floating 3D text in the world, a note slides into the HUD while the player is near it.
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DevLogToast : MonoBehaviour
{
    private const float PanelWidth = 440f;
    private const float SlideDistance = 28f;
    private const float FadeSpeed = 7f;
    private const float CharsPerSecond = 90f;

    private static readonly Color Cyan = new Color(0.13f, 0.83f, 0.93f, 1f);
    private static readonly Color BodyColor = new Color(0.80f, 0.85f, 0.91f, 1f);
    private static readonly Regex KeyTag = new Regex(@"\[([^\]]+)\]");

    private static DevLogToast _instance;

    private CanvasGroup _group;
    private RectTransform _rect;
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _bodyText;
    private Vector2 _restPosition;
    private Object _currentOwner;
    private bool _visible;
    private Coroutine _typeRoutine;

    /// <summary>Shows a note in the HUD. The owner is remembered so only it can hide the note again.</summary>
    public static void Show(Object owner, string rawNote)
    {
        DevLogToast toast = GetOrCreate();
        if (toast == null) return;
        toast.Display(owner, rawNote);
    }

    public static void Hide(Object owner)
    {
        if (_instance == null || _instance._currentOwner != owner) return;
        _instance._visible = false;
        _instance._currentOwner = null;
    }

    private static DevLogToast GetOrCreate()
    {
        if (_instance != null) return _instance;

        HUDManager hud = FindFirstObjectByType<HUDManager>();
        if (hud == null) return null;

        GameObject root = new GameObject("DevLogToast", typeof(RectTransform), typeof(CanvasGroup), typeof(DevLogToast));
        root.transform.SetParent(hud.transform, false);
        // Keep it under the modals (pause, game over...) so it never covers them
        root.transform.SetSiblingIndex(1);
        _instance = root.GetComponent<DevLogToast>();
        _instance.Build();
        return _instance;
    }

    private void Build()
    {
        TMP_FontAsset bodyFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        TMP_FontAsset titleFont = Resources.Load<TMP_FontAsset>("Fonts/Orbitron SDF");
        if (titleFont == null) titleFont = bodyFont;

        _rect = GetComponent<RectTransform>();
        _rect.anchorMin = new Vector2(0f, 1f);
        _rect.anchorMax = new Vector2(0f, 1f);
        _rect.pivot = new Vector2(0f, 1f);
        _restPosition = new Vector2(32f, -172f);
        _rect.anchoredPosition = _restPosition + Vector2.left * SlideDistance;
        _rect.sizeDelta = new Vector2(PanelWidth, 0f);

        _group = GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = false;
        _group.blocksRaycasts = false;

        // Glass background that grows with the text
        Image background = gameObject.AddComponent<Image>();
        background.sprite = Resources.Load<Sprite>("UI/UI_PanelRounded");
        background.type = Image.Type.Sliced;
        background.color = new Color(0.02f, 0.035f, 0.07f, 0.72f);
        background.raycastTarget = false;

        VerticalLayoutGroup layout = gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 18, 14, 16);
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Thin cyan accent on the left edge (ignored by the layout)
        GameObject accent = new GameObject("Accent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        accent.transform.SetParent(transform, false);
        accent.GetComponent<LayoutElement>().ignoreLayout = true;
        RectTransform accentRect = accent.GetComponent<RectTransform>();
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(0f, 1f);
        accentRect.pivot = new Vector2(0f, 0.5f);
        accentRect.offsetMin = new Vector2(0f, 12f);
        accentRect.offsetMax = new Vector2(3f, -12f);
        Image accentImage = accent.GetComponent<Image>();
        accentImage.color = Cyan;
        accentImage.raycastTarget = false;

        TextMeshProUGUI tag = CreateText("Tag", titleFont, 12f, Cyan);
        tag.text = "DEV LOG";
        tag.characterSpacing = 10f;

        _titleText = CreateText("Title", bodyFont, 18f, Color.white);
        _titleText.fontStyle = FontStyles.Bold;

        _bodyText = CreateText("Body", bodyFont, 15.5f, BodyColor);
        _bodyText.lineSpacing = 8f;
    }

    private TextMeshProUGUI CreateText(string name, TMP_FontAsset font, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private void Display(Object owner, string rawNote)
    {
        if (_currentOwner == owner && _visible) return;

        _currentOwner = owner;
        _visible = true;

        SplitNote(rawNote, out string title, out string body);
        _titleText.text = title;
        _bodyText.text = body;
        _bodyText.gameObject.SetActive(!string.IsNullOrEmpty(body));

        // Restart from the slid-out position so a new note always animates in
        _group.alpha = 0f;
        _rect.anchoredPosition = _restPosition + Vector2.left * SlideDistance;

        if (_typeRoutine != null) StopCoroutine(_typeRoutine);
        _typeRoutine = StartCoroutine(CO_TypeBody());
    }

    // "// TITLE\n// line\n// line" -> title + body without the comment slashes, keys highlighted
    private static void SplitNote(string rawNote, out string title, out string body)
    {
        string[] lines = (rawNote ?? string.Empty).Split('\n');
        title = string.Empty;
        StringBuilder sb = new StringBuilder();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.StartsWith("//")) line = line.Substring(2).Trim();
            if (line.Length == 0) continue;

            // Some notes chain two labels with " // " on the same line
            line = line.Replace(" // ", "  •  ");

            if (title.Length == 0)
            {
                title = line;
                continue;
            }

            if (sb.Length > 0) sb.Append('\n');
            sb.Append(KeyTag.Replace(line, "<color=#22D3EE><b>$1</b></color>"));
        }

        body = sb.ToString();
    }

    private IEnumerator CO_TypeBody()
    {
        _bodyText.maxVisibleCharacters = 0;
        yield return null;
        _bodyText.ForceMeshUpdate();
        int total = _bodyText.textInfo.characterCount;

        float shown = 0f;
        while (shown < total)
        {
            shown += CharsPerSecond * Time.unscaledDeltaTime;
            _bodyText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
            yield return null;
        }
        _bodyText.maxVisibleCharacters = 99999;
        _typeRoutine = null;
    }

    private void Update()
    {
        float targetAlpha = _visible ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, targetAlpha, FadeSpeed * Time.unscaledDeltaTime);

        Vector2 target = _visible ? _restPosition : _restPosition + Vector2.left * SlideDistance;
        _rect.anchoredPosition = Vector2.Lerp(_rect.anchoredPosition, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }
}
