using UnityEngine;

public class HeadSwap : MonoBehaviour
{
    [SerializeField] private GameObject headIntact;
    [SerializeField] private GameObject headDestroyed;
    public bool IsDestroyed { get; private set; }

    void Awake()
    {
        SetDestroyed(false);
    }

    public void MarkHeadshotKill()
    {
        SetDestroyed(true);
    }

    void SetDestroyed(bool destroyed)
    {
        IsDestroyed = destroyed;
        if (headIntact != null) headIntact.SetActive(!destroyed);
        if (headDestroyed != null) headDestroyed.SetActive(destroyed);
    }

    public void Restore() => SetDestroyed(false);
}