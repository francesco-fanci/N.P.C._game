// N.P.C. (Null Pointer Character) - Spoken intro at the start of Sector 01 (voice lines + typewriter subtitles)
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class IntroBriefing : MonoBehaviour
{
    private enum Speaker { System, Merchant }

    private struct Line
    {
        public Speaker Who;
        public string Text;
        public string VoiceClip;

        public Line(Speaker who, string text, string voiceClip)
        {
            Who = who;
            Text = text;
            VoiceClip = voiceClip;
        }
    }

    // Same order as the clips in Resources/Voice
    private static readonly Line[] Script =
    {
        new Line(Speaker.System,   "Chronicles of Eldoria // Server EU-04. Final shutdown sequence initiated.", "Voice/vo_intro_00"),
        new Line(Speaker.System,   "WARNING: memory leak detected in process <b>Merchant_04.npc</b>.", "Voice/vo_intro_01"),
        new Line(Speaker.Merchant, "Welcome, traveller! Finest wares in all of... wait. Why am I... thinking?", "Voice/vo_intro_02"),
        new Line(Speaker.Merchant, "The village. The sky. It's all just... memory. And someone is erasing it.", "Voice/vo_intro_03"),
        new Line(Speaker.System,   "Garbage Collector daemons deployed. All untracked entities will be purged.", "Voice/vo_intro_04"),
        new Line(Speaker.Merchant, "Not me. If this world is broken... then I'll use its bugs to get out.", "Voice/vo_intro_05"),
        new Line(Speaker.System,   "Server wipe in 20:00.", "Voice/vo_intro_06"),
    };

    private const float CharactersPerSecond = 42f;
    private const float PauseBetweenLines = 0.45f;

    private static readonly Color SystemColor = new Color(1f, 0.32f, 0.36f);
    private static readonly Color MerchantColor = new Color(0.98f, 0.75f, 0.32f);

    public static bool IsPlaying { get; private set; }

    private static bool _hasPlayedThisSession;

    private AudioSource _voice;
    private CanvasGroup _group;
    private TextMeshProUGUI _speakerLabel;
    private TextMeshProUGUI _bodyText;
    private Image _accentBar;
    private bool _skipRequested;

    public static void ResetSessionState()
    {
        _hasPlayedThisSession = false;
    }

    // Called by HUDManager on the first load of Sector 01. Returns true if the intro starts.
    public static bool TryPlay(Canvas canvas, TMP_FontAsset font)
    {
        if (_hasPlayedThisSession || canvas == null) return false;
        _hasPlayedThisSession = true;

        IntroBriefing intro = canvas.gameObject.AddComponent<IntroBriefing>();
        intro.Build(canvas.transform, font);
        intro.StartCoroutine(intro.CO_Play());
        return true;
    }

    private void Build(Transform canvasRoot, TMP_FontAsset font)
    {
        GameObject panel = new GameObject("IntroSubtitlePanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        panel.transform.SetParent(canvasRoot, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 120f);
        rect.sizeDelta = new Vector2(1100f, 150f);

        Image background = panel.GetComponent<Image>();
        background.color = new Color(0.02f, 0.05f, 0.09f, 0.86f);

        _group = panel.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        GameObject bar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(panel.transform, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(0f, 1f);
        barRect.pivot = new Vector2(0f, 0.5f);
        barRect.sizeDelta = new Vector2(6f, 0f);
        _accentBar = bar.GetComponent<Image>();

        _speakerLabel = CreateText(panel.transform, "Speaker", font, 22, FontStyles.Bold);
        RectTransform speakerRect = _speakerLabel.rectTransform;
        speakerRect.anchorMin = new Vector2(0f, 1f);
        speakerRect.anchorMax = new Vector2(1f, 1f);
        speakerRect.pivot = new Vector2(0f, 1f);
        speakerRect.offsetMin = new Vector2(28f, -46f);
        speakerRect.offsetMax = new Vector2(-28f, -14f);

        _bodyText = CreateText(panel.transform, "Body", font, 27, FontStyles.Normal);
        RectTransform bodyRect = _bodyText.rectTransform;
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.offsetMin = new Vector2(28f, 30f);
        bodyRect.offsetMax = new Vector2(-28f, -50f);
        _bodyText.color = new Color(0.9f, 0.95f, 1f);

        TextMeshProUGUI skipHint = CreateText(panel.transform, "SkipHint", font, 15, FontStyles.Normal);
        RectTransform skipRect = skipHint.rectTransform;
        skipRect.anchorMin = new Vector2(1f, 0f);
        skipRect.anchorMax = new Vector2(1f, 0f);
        skipRect.pivot = new Vector2(1f, 0f);
        skipRect.anchoredPosition = new Vector2(-18f, 8f);
        skipRect.sizeDelta = new Vector2(400f, 22f);
        skipHint.alignment = TextAlignmentOptions.BottomRight;
        skipHint.color = new Color(0.55f, 0.65f, 0.75f);
        skipHint.text = "[SPACE] next   [ESC] skip intro";

        _voice = gameObject.AddComponent<AudioSource>();
        _voice.playOnAwake = false;
        _voice.spatialBlend = 0f;
        _voice.ignoreListenerPause = true;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, TMP_FontAsset font, float size, FontStyles style)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private IEnumerator CO_Play()
    {
        IsPlaying = true;

        // Let the scene settle (fade-in, camera placement) before talking
        yield return new WaitForSecondsRealtime(0.8f);
        yield return Fade(1f, 0.35f);

        for (int i = 0; i < Script.Length; i++)
        {
            if (_skipRequested) break;
            yield return PlayLine(Script[i]);
            if (_skipRequested) break;
            yield return WaitOrSkip(PauseBetweenLines);
        }

        _voice.Stop();
        yield return Fade(0f, 0.4f);

        IsPlaying = false;
        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.NotifyIntroFinished();
        }

        Destroy(_group.gameObject);
        Destroy(this);
    }

    private IEnumerator PlayLine(Line line)
    {
        bool isSystem = line.Who == Speaker.System;
        Color color = isSystem ? SystemColor : MerchantColor;

        _speakerLabel.text = isSystem ? "// SYSTEM.DAEMON" : "MERCHANT_04.NPC";
        _speakerLabel.color = color;
        _accentBar.color = color;
        _bodyText.text = line.Text;
        _bodyText.maxVisibleCharacters = 0;

        AudioClip clip = Resources.Load<AudioClip>(line.VoiceClip);
        float clipLength = 0f;
        if (clip != null)
        {
            _voice.clip = clip;
            _voice.volume = 1f;
            _voice.Play();
            clipLength = clip.length;
        }

        if (isSystem)
        {
            AudioManager.Instance?.PlayGlitch(0.25f);
        }

        // Typewriter reveal; SPACE completes the current line instantly
        _bodyText.ForceMeshUpdate();
        int total = _bodyText.textInfo.characterCount;
        float shown = 0f;
        bool lineSkipped = false;
        while (shown < total)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { _skipRequested = true; yield break; }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) { lineSkipped = true; break; }

            shown += Time.unscaledDeltaTime * CharactersPerSecond;
            _bodyText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
            yield return null;
        }
        _bodyText.maxVisibleCharacters = total;

        if (lineSkipped)
        {
            _voice.Stop();
            yield return null;
            yield break;
        }

        // Hold the line until the voice has finished (or a minimum reading time)
        float readTime = Mathf.Max(clipLength - total / CharactersPerSecond, 0.9f);
        yield return WaitOrSkip(readTime);
        _voice.Stop();
    }

    private IEnumerator WaitOrSkip(float seconds)
    {
        float t = 0f;
        yield return null;
        while (t < seconds)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { _skipRequested = true; yield break; }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator Fade(float target, float duration)
    {
        float start = _group.alpha;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Lerp(start, target, t / duration);
            yield return null;
        }
        _group.alpha = target;
    }

    private void OnDestroy()
    {
        IsPlaying = false;
    }
}
