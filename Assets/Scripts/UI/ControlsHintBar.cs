// N.P.C. (Null Pointer Character) - Always-visible strip with the player's controls and exploits
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ControlsHintBar : MonoBehaviour
{
    private struct Hint
    {
        public string Key;
        public string Action;

        public Hint(string key, string action)
        {
            Key = key;
            Action = action;
        }
    }

    private static readonly Hint[] Hints =
    {
        new Hint("WASD", "Move"),
        new Hint("SHIFT", "Sprint"),
        new Hint("SPACE", "Jump"),
        new Hint("SPACE x2", "Double Jump"),
        new Hint("E / LMB", "Duplicate Crate"),
        new Hint("Hold E", "Grab"),
        new Hint("R", "Free Crates"),
        new Hint("E", "Interact / Phase"),
        new Hint("ESC", "Pause"),
    };

    private static readonly Color KeyColor = new Color(0.25f, 0.9f, 1f);
    private static readonly Color ActionColor = new Color(0.82f, 0.88f, 0.94f);

    private CanvasGroup _group;

    public static ControlsHintBar Create(Canvas canvas, TMP_FontAsset font)
    {
        if (canvas == null) return null;

        GameObject bar = new GameObject("ControlsHintBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                                        typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        bar.transform.SetParent(canvas.transform, false);

        RectTransform rect = bar.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 22f);

        bar.GetComponent<Image>().color = new Color(0.02f, 0.05f, 0.09f, 0.65f);

        HorizontalLayoutGroup layout = bar.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 8, 8);
        layout.spacing = 26f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = bar.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        string keyHex = ColorUtility.ToHtmlStringRGB(KeyColor);
        string actionHex = ColorUtility.ToHtmlStringRGB(ActionColor);

        foreach (Hint hint in Hints)
        {
            GameObject item = new GameObject(hint.Action, typeof(RectTransform), typeof(TextMeshProUGUI));
            item.transform.SetParent(bar.transform, false);
            TextMeshProUGUI text = item.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = 17f;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = $"<color=#{keyHex}><b>[{hint.Key}]</b></color> <color=#{actionHex}>{hint.Action}</color>";
        }

        // Keep it behind the modal windows (pause, crash logs, game over)
        bar.transform.SetAsFirstSibling();

        ControlsHintBar component = bar.AddComponent<ControlsHintBar>();
        component._group = bar.GetComponent<CanvasGroup>();
        component._group.blocksRaycasts = false;
        component._group.interactable = false;
        return component;
    }

    private void Update()
    {
        // Fade out while a menu, the intro or the game over screen is on top
        bool hidden = HUDManager.Instance != null && HUDManager.Instance.IsPaused;
        float target = hidden ? 0f : 1f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime * 4f);
    }
}
