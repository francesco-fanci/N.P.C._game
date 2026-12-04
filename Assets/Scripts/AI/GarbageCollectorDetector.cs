// N.P.C. (Null Pointer Character) - Detection trigger for Garbage Collector enemies
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class GarbageCollectorDetector : MonoBehaviour
{
    [SerializeField]
    private GarbageCollectorFSM _fsm;

    private void Awake()
    {
        // Try to find the FSM on the parent if not assigned in the inspector
        if (_fsm == null)
        {
            _fsm = GetComponentInParent<GarbageCollectorFSM>();
        }

        // Make sure collider is a trigger so OnTriggerEnter works
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryDetectPlayer(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryDetectPlayer(other);
    }

    private void TryDetectPlayer(Collider other)
    {
        if (_fsm == null) return;

        // Only react to the player inside the detection zone
        PlayerController pc = other.GetComponent<PlayerController>();
        if (pc == null) pc = other.GetComponentInParent<PlayerController>();

        if (!other.CompareTag("Player") && pc == null) return;

        GameObject playerObj = pc != null ? pc.gameObject : other.gameObject;

        // Verify unobstructed line of sight so pillars provide reliable stealth cover
        Vector3 eyeOrigin = _fsm.transform.position + Vector3.up * 2.2f;
        Vector3 targetCenter = playerObj.transform.position + Vector3.up * 1.0f;

        if (Physics.Linecast(eyeOrigin, targetCenter, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = hit.collider.transform;
            if (!hitTransform.IsChildOf(_fsm.transform) &&
                hitTransform != playerObj.transform &&
                !hitTransform.IsChildOf(playerObj.transform))
            {
                return;
            }
        }

        _fsm.OnPlayerDetected(playerObj);
    }
}
