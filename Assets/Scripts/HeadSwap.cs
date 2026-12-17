using UnityEngine;

public class HeadSwap : MonoBehaviour
{
    [SerializeField] private GameObject headIntact;
    [SerializeField] private GameObject headDestroyed;

    private EnemyHealth health;

    void Awake()
    {
        health = GetComponent<EnemyHealth>();
        SetDestroyed(false);
    }

    void OnEnable()
    {
        if (health != null) health.OnDied += HandleDied;
    }

    void OnDisable()
    {
        if (health != null) health.OnDied -= HandleDied;
    }

    void HandleDied()
    {
        SetDestroyed(true);
    }

    void SetDestroyed(bool destroyed)
    {
        if (headIntact != null) headIntact.SetActive(!destroyed);
        if (headDestroyed != null) headDestroyed.SetActive(destroyed);
    }
}