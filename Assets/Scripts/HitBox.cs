using UnityEngine;

public class Hitbox : MonoBehaviour
{
    [SerializeField] private float damageMultiplier = 3f;
    [SerializeField] private GameObject hitEffectOverride;   // beefier impact for this spot
    [SerializeField] private GameObject killEffect;          // attached to this bone on a killing hit
    [SerializeField] private bool isHead = false;
    [SerializeField] private Transform killEffectPoint;
    [SerializeField] private AudioClip headBurstClip;
    [SerializeField] private float headBurstVolume = 1f;

    private EnemyHealth _health;
    private EnemyWounds _wounds;
    private int _killFrame = -1;

    public GameObject HitEffectOverride => hitEffectOverride;
    public bool IsHead => isHead;
    public bool IsDead => _health.IsDead;

    private void Awake()
    {
        _health = GetComponentInParent<EnemyHealth>();
        _wounds = GetComponentInParent<EnemyWounds>();
    }

    public void TakeHit(int baseDamage, Vector3 point, Vector3 direction)
    {
        bool wasDead = _health.IsDead;
        _health.TakeDamage(Mathf.RoundToInt(baseDamage * damageMultiplier), point, direction);

        if (!wasDead && _health.IsDead)
        {
            _killFrame = Time.frameCount;
            if (killEffect != null)
                Instantiate(killEffect, killEffectPoint != null ? killEffectPoint : transform);

            if (isHead)
            {
                BloodPool pool = GetComponentInParent<BloodPool>();
                if (pool != null) pool.MarkHeadshotKill();
            }
        }

        if (_wounds != null) _wounds.AddWound(point, direction, transform);
    }

    public void HeadBurst(Vector3 direction)
    {
        HeadSwap swap = GetComponentInParent<HeadSwap>();
        if (swap != null && swap.IsDestroyed) return;   // already burst

        if (headBurstClip != null)
            AudioSource.PlayClipAtPoint(headBurstClip, transform.position, headBurstVolume);

        // Kill effect, unless this same shot's kill already spawned it
        if (killEffect != null && Time.frameCount != _killFrame)
            Instantiate(killEffect, killEffectPoint != null ? killEffectPoint : transform);

        if (swap != null) swap.MarkHeadshotKill();

        FlyingParts flying = GetComponentInParent<FlyingParts>();
        if (flying != null) flying.Launch(direction);

        GibBurst gibs = GetComponentInParent<GibBurst>();
        if (gibs != null) gibs.Burst(direction);

        HeadlessRevive revive = GetComponentInParent<HeadlessRevive>();
        if (revive != null) revive.Begin();
    }
}