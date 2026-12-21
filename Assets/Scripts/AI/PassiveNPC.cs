// N.P.C. (Null Pointer Character) - Passive NPC that shows corrupted dialogue when spoken to
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PassiveNPC : MonoBehaviour
{
    [Header("NPC Setup")]
    [SerializeField, Tooltip("NPC identifier (e.g. 'Barkeep_01.npc').")]
    private string _npcName = "Barkeep_01.npc";

    [TextArea(2, 4)]
    [SerializeField, Tooltip("Corrupted error string displayed when spoken to.")]
    private string _corruptedDialogue = "Error 404: DialogueString Missing\n[Uncaught NullPointerException: Pointer 0x00FF8B4C de-allocated]";

    [SerializeField, Tooltip("Duration in seconds the dialogue popup stays visible.")]
    private float _displayDuration = 4.5f;

    private Collider _triggerCollider;
    private Transform _trackedPlayer;
    private bool _playerInRange = false;
    private InteractHighlight _highlight;

    private void Awake()
    {
        _triggerCollider = GetComponent<Collider>();
        _highlight = InteractHighlight.For(this);
        if (_triggerCollider != null)
        {
            _triggerCollider.isTrigger = true;
        }
    }

    private void Update()
    {
        if (_playerInRange && !ItemDuplication.IsPlayerStillInside(_triggerCollider, _trackedPlayer))
        {
            ExitPlayerRange();
            return;
        }

        if (_playerInRange && (HUDManager.Instance == null || !HUDManager.Instance.IsPaused) && Input.GetKeyDown(KeyCode.E))
        {
            Speak();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Transform player = ItemDuplication.FindPlayerTransform(other);
        if (player != null)
        {
            _trackedPlayer = player;
            _playerInRange = true;

            // Block item duplication while near an NPC
            ItemDuplication.BlockDuplication(this);

            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.ShowPrompt($"[E] Talk to {_npcName}");
            }

            _highlight.SetHighlighted(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (ItemDuplication.FindPlayerTransform(other) != null)
        {
            ExitPlayerRange();
        }
    }

    private void OnDisable()
    {
        ExitPlayerRange();
    }

    private void ExitPlayerRange()
    {
        bool wasInRange = _playerInRange;
        _playerInRange = false;
        _trackedPlayer = null;
        ItemDuplication.AllowDuplication(this);
        if (_highlight != null) _highlight.SetHighlighted(false);

        if (wasInRange && HUDManager.Instance != null)
        {
            HUDManager.Instance.HidePrompt();
        }
    }

    public void Speak()
    {
        Debug.Log($"<color=cyan>[NPC {_npcName}] Dialogue requested -> CORRUPTED_STRING_RETURNED</color>");
        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.ShowCorruptedDialogue(_corruptedDialogue, _displayDuration);
        }
    }
}
