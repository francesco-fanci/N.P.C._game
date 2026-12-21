// N.P.C. (Null Pointer Character) - Shared hover / selection feedback for menu buttons
// Works with mouse and keyboard/gamepad navigation and keeps animating while the game is paused.
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class MenuButtonFX : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public enum Accent { Cyan, Danger }

    [SerializeField] private Accent _accent = Accent.Cyan;
    [SerializeField, Tooltip("Horizontal shift of the label when the button is focused.")]
    private float _labelShift = 12f;
    [SerializeField] private float _animSpeed = 14f;

    private static readonly Color Cyan = new Color(0.13f, 0.83f, 0.93f);
    private static readonly Color Danger = new Color(0.96f, 0.25f, 0.37f);
    private static readonly Color LabelIdle = new Color(0.80f, 0.85f, 0.91f);
    private static readonly Color LabelFocus = Color.white;

    private Button _button;
    private Image _background;
    private RectTransform _bar;
    private Image _barImage;
    private TextMeshProUGUI _label;
    private RectTransform _labelRect;
    private Vector2 _labelBasePos;
    private float _focus;
    private bool _hovered;
    private bool _selected;

    private Color AccentColor => _accent == Accent.Danger ? Danger : Cyan;

    public void SetAccent(Accent accent)
    {
        _accent = accent;
        if (_barImage != null) Apply(_focus);
    }

    private void Awake()
    {
        _button = GetComponent<Button>();
        _button.transition = Selectable.Transition.None;
        _background = GetComponent<Image>();
        _label = GetComponentInChildren<TextMeshProUGUI>(true);
        if (_label != null)
        {
            _labelRect = _label.rectTransform;
            _labelBasePos = _labelRect.anchoredPosition;
        }

        Transform existing = transform.Find("Accent");
        if (existing != null)
        {
            _bar = (RectTransform)existing;
            _barImage = existing.GetComponent<Image>();
        }
        else
        {
            var go = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            _bar = (RectTransform)go.transform;
            _bar.SetParent(transform, false);
            _bar.SetAsFirstSibling();
            _bar.anchorMin = new Vector2(0f, 0.18f);
            _bar.anchorMax = new Vector2(0f, 0.82f);
            _bar.pivot = new Vector2(0f, 0.5f);
            _bar.anchoredPosition = Vector2.zero;
            _bar.sizeDelta = new Vector2(3f, 0f);
            _barImage = go.GetComponent<Image>();
            _barImage.raycastTarget = false;
        }
        _barImage.color = AccentColor;
        Apply(0f);
    }

    private void OnDisable()
    {
        _hovered = false;
        _selected = false;
        _focus = 0f;
        Apply(0f);
    }

    private void Update()
    {
        float target = (_hovered || _selected) && _button.interactable ? 1f : 0f;
        if (Mathf.Abs(_focus - target) < 0.001f) return;
        _focus = Mathf.MoveTowards(_focus, target, Time.unscaledDeltaTime * _animSpeed * 0.5f);
        Apply(Mathf.SmoothStep(0f, 1f, _focus));
    }

    private void Apply(float t)
    {
        if (_bar != null)
        {
            _bar.localScale = new Vector3(1f, Mathf.Lerp(0.2f, 1f, t), 1f);
            Color c = AccentColor;
            c.a = t;
            _barImage.color = c;
        }

        if (_background != null)
        {
            Color bg = AccentColor;
            bg.a = Mathf.Lerp(0f, 0.14f, t);
            _background.color = bg;
        }

        if (_label != null)
        {
            _label.color = Color.Lerp(LabelIdle, _accent == Accent.Danger ? Color.Lerp(LabelFocus, Danger, 0.35f) : LabelFocus, t);
            _labelRect.anchoredPosition = _labelBasePos + new Vector2(_labelShift * t, 0f);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovered = true;
        // Keep mouse and keyboard focus in sync so only one button looks active
        if (EventSystem.current != null && _button.interactable)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }

    public void OnPointerExit(PointerEventData eventData) => _hovered = false;
    public void OnSelect(BaseEventData eventData) => _selected = true;
    public void OnDeselect(BaseEventData eventData) => _selected = false;
}
