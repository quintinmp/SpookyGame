using UnityEngine;

public class Hitbox : MonoBehaviour
{
    [SerializeField] private float damageMultiplier = 3f;
    [SerializeField] private GameObject hitEffectOverride;   // beefier impact for this spot
    [SerializeField] private GameObject killEffect;          // attached to this bone on a killing hit

    private EnemyHealth _health;
    private EnemyWounds _wounds;

    public GameObject HitEffectOverride => hitEffectOverride;

    private void Awake()
    {
        _health = GetComponentInParent<EnemyHealth>();
        _wounds = GetComponentInParent<EnemyWounds>();
    }

    public void TakeHit(int baseDamage, Vector3 point, Vector3 direction)
    {
        bool wasDead = _health.IsDead;
        _health.TakeDamage(Mathf.RoundToInt(baseDamage * damageMultiplier), point, direction);

        if (!wasDead && _health.IsDead && killEffect != null)
        {
            Instantiate(killEffect, transform);   // parented: follows the head as the body falls

            BloodPool pool = GetComponentInParent<BloodPool>();
            if (pool != null) pool.MarkHeadshotKill();
        }

        if (_wounds != null) _wounds.AddWound(point, direction, transform);
    }
}