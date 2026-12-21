using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(PersistentID))]
public class EnemyPersistence : MonoBehaviour
{
    [SerializeField] private bool staysDead = true;
    [Tooltip("Exact Animator state name (case-sensitive). Sub-state machine: \"Sub.StateName\"")]
    [SerializeField] private string deathStateName = "Die";
    [SerializeField] private int deathStateLayer = 0;

    private PersistentID pid;
    private EnemyHealth health;
    private bool dead;
    private bool restoredAsCorpse;

    void Awake()
    {
        pid = GetComponent<PersistentID>();
        health = GetComponent<EnemyHealth>();
        if (health != null) health.OnDied += HandleDied;

        if (staysDead && pid.GetBool("enemy.dead"))
            RestoreCorpse();
        SaveSystem.BeforeSave += OnBeforeSave;
    }

    void Start()
    {
        if (!restoredAsCorpse) return;

        foreach (AudioSource src in GetComponentsInChildren<AudioSource>()) src.Stop();

        if (TryGetComponent(out Animator animator))
        {
            animator.Play(deathStateName, deathStateLayer, 1f);   // last frame of the death clip
            animator.Update(0f);
        }
    }

    void OnDestroy()
    {
        if (health != null) health.OnDied -= HandleDied;
        if (dead) SavePose();   // final resting spot, after the death animation played out
        SaveSystem.BeforeSave -= OnBeforeSave;
    }

    void HandleDied()
    {
        if (!staysDead) return;
        dead = true;
        pid.SetBool("enemy.dead", true);
        SavePose();
    }

    void SavePose() => pid.SetPose("enemy.corpse", new Pose(transform.position, transform.rotation));

    void RestoreCorpse()
    {
        dead = true;
        restoredAsCorpse = true;

        if (health != null) health.SetDeadSilent();
        if (TryGetComponent(out MonsterChase chase)) chase.enabled = false;   // its Start never runs
        if (TryGetComponent(out NavMeshAgent agent)) agent.enabled = false;
        foreach (Collider col in GetComponentsInChildren<Collider>()) col.enabled = false;

        if (pid.TryGetPose("enemy.corpse", out Pose pose))
            transform.SetPositionAndRotation(pose.position, pose.rotation);
    }
    void OnBeforeSave()
    {
        if (dead) SavePose();
    }
}