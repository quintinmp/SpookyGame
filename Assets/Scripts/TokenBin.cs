using System.Collections.Generic;
using UnityEngine;

// "Take all" for tokens lying in the bin. Single tokens can still be grabbed directly.
public class TokenBin : MonoBehaviour, IInteractable
{
    [Tooltip("Inside of the tray, in local space. Not a collider, so it never blocks the interact ray.")]
    [SerializeField] private Vector3 areaCenter = new Vector3(0f, 0.1f, 0f);
    [SerializeField] private Vector3 areaSize = new Vector3(0.5f, 0.3f, 0.5f);
    [SerializeField] private LayerMask mask = ~0;
    [SerializeField] private AudioClip collectSound;
    [SerializeField, Range(0f, 1f)] private float collectVolume = 1f;

    private readonly Collider[] _hits = new Collider[64];
    private readonly List<ItemPickup> _found = new List<ItemPickup>();

    public string InteractPrompt
    {
        get
        {
            int n = CountTokens();
            return n == 0 ? "" : n == 1 ? "Take Token" : $"Take {n} Tokens";
        }
    }

    public bool ShowButton => CountTokens() > 0;

    public void Interact()
    {
        int total = 0;
        foreach (ItemPickup p in FindTokens())
        {
            total += p.Amount;
            p.Collect(true);
        }
        if (total == 0) return;

        if (PickupPopup.Instance != null)
            PickupPopup.Instance.Show(total == 1 ? "Picked up a Token" : $"Picked up {total} Tokens");

        if (collectSound != null)
            AudioSource.PlayClipAtPoint(collectSound, transform.position, collectVolume);
    }

    private int CountTokens()
    {
        int n = 0;
        foreach (ItemPickup p in FindTokens()) n += p.Amount;
        return n;
    }

    private List<ItemPickup> FindTokens()
    {
        _found.Clear();
        Vector3 half = Vector3.Scale(areaSize * 0.5f, transform.lossyScale);
        int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(areaCenter), half, _hits,
                                               transform.rotation, mask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            ItemPickup p = _hits[i].GetComponentInParent<ItemPickup>();
            if (p != null && p.Type == ItemPickup.ItemType.Token && !_found.Contains(p))
                _found.Add(p);
        }
        return _found;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(areaCenter, areaSize);
    }
}