// N.P.C. (Null Pointer Character) - Programmer debug note left in the Backstage sectors.
// When the player walks close to it, the note is shown in the HUD "DEV LOG" panel (see DevLogToast).
using UnityEngine;

public class DebugFloatingNote : MonoBehaviour
{
    [Header("Debug Note Content")]
    [TextArea(2, 6)]
    [SerializeField, Tooltip("First line = title, other lines = body. Leading // are stripped, [KEY] is highlighted.")]
    private string _noteText = "// DEBUG_NOTE: Sector 02 Backstage";

    [Header("Trigger")]
    [SerializeField, Tooltip("Horizontal distance at which the note appears in the HUD.")]
    private float _showRadius = 7f;

    [SerializeField, Tooltip("Extra distance before the note is hidden again (avoids flickering at the border).")]
    private float _hideMargin = 2f;

    [SerializeField, Tooltip("Ignore the player when the height difference is bigger than this (other floors).")]
    private float _maxHeightDifference = 6f;

    private Transform _player;
    private bool _isShown;

    private void Start()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null) _player = playerObject.transform;
    }

    private void Update()
    {
        if (_player == null) return;

        Vector3 delta = _player.position - transform.position;
        float heightDifference = Mathf.Abs(delta.y);
        delta.y = 0f;
        float distance = delta.magnitude;

        bool inRange = heightDifference <= _maxHeightDifference &&
                       distance <= (_isShown ? _showRadius + _hideMargin : _showRadius);

        if (inRange && !_isShown)
        {
            _isShown = true;
            DevLogToast.Show(this, _noteText);
        }
        else if (!inRange && _isShown)
        {
            _isShown = false;
            DevLogToast.Hide(this);
        }
    }

    private void OnDisable()
    {
        if (_isShown)
        {
            _isShown = false;
            DevLogToast.Hide(this);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.13f, 0.83f, 0.93f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, _showRadius);
    }
#endif
}
