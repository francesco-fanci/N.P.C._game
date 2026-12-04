// N.P.C. (Null Pointer Character) - Floating 3D programmer debug note in Backstage sectors
using TMPro;
using UnityEngine;

public class DebugFloatingNote : MonoBehaviour
{
    [Header("Debug Note Content")]
    [TextArea(2, 6)]
    [SerializeField]
    private string _noteText = "// DEBUG_NOTE: Sector 02 Backstage";

    [SerializeField]
    private Color _textColor = new Color(0.2f, 0.95f, 1f, 1f);

    [SerializeField]
    private float _fontSize = 3.2f;

    [SerializeField]
    private float _boxWidth = 8f;

    [Header("Floating Motion")]
    [SerializeField]
    private float _bobSpeed = 1.6f;

    [SerializeField]
    private float _bobAmplitude = 0.08f;

    private Vector3 _baseLocalPosition;
    private Transform _textTransform;

    private void Awake()
    {
        GameObject textChild = new GameObject("DebugText_3D");
        textChild.transform.SetParent(transform, false);
        _textTransform = textChild.transform;
        _baseLocalPosition = Vector3.zero;

        TextMeshPro tmp = textChild.AddComponent<TextMeshPro>();
        tmp.text = _noteText;
        tmp.fontSize = _fontSize;
        tmp.color = _textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.textWrappingMode = TextWrappingModes.Normal;

        RectTransform rect = tmp.rectTransform;
        rect.sizeDelta = new Vector2(_boxWidth, 4f);
    }

    private void Update()
    {
        if (_textTransform == null) return;

        float offset = Mathf.Sin(Time.time * _bobSpeed) * _bobAmplitude;
        _textTransform.localPosition = _baseLocalPosition + Vector3.up * offset;
    }
}
