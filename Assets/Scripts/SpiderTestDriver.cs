using UnityEngine;
using UnityEngine.AI;

// Test room only: gives SpiderMovement somewhere to go. SpiderBrain replaces this later.
public class SpiderTestDriver : MonoBehaviour
{
    public enum Mode { Stay, Wander, FollowPlayer, Roam, DropOnPlayer }

    [Tooltip("Can be changed during Play")]
    public Mode mode = Mode.Wander;

    public float wanderSpeed = 2f;
    public float wanderRadius = 6f;
    public float wanderWait = 1.5f;

    [Tooltip("Roam = crawl over floor, walls and ceiling")]
    public float roamSpeed = 2.5f;

    public float followSpeed = 4f;
    public float followStopDistance = 2f;

    [Header("Drop On Player")]
    [Tooltip("How close to right above you it needs to be")]
    public float dropRange = 1f;
    [Tooltip("Seconds of climbing before it settles for dropping from farther away")]
    public float patience = 8f;
    [Tooltip("Freezes this long before letting go")]
    public float dropDelay = 0.5f;
    [Tooltip("Lands this far from you rather than inside you")]
    public float landDistance = 1f;
    public float landRecover = 0.6f;
    [Tooltip("Chases on the floor this long after a drop, then climbs again")]
    public float chaseTime = 6f;

    private enum DropStep { Climb, Wait, Fall, Recover, Chase }
    private DropStep dropStep;
    private float dropTimer;
    private float climbTimer;
    private SpiderLegs legs;

    private SpiderAttack attack;
    private SpiderMovement movement;
    private Vector3 startPosition;
    private float waitTimer;
    private Mode lastMode;

    private void Start()
    {
        movement = GetComponent<SpiderMovement>();
        legs = GetComponent<SpiderLegs>();
        attack = GetComponent<SpiderAttack>();
        startPosition = transform.position;
        lastMode = mode;
    }

    private void Update()
    {
        if (attack != null && attack.IsBusy) return;     // mid-lunge, leave it alone

        if (mode != lastMode)
        {
            lastMode = mode;
            waitTimer = 0f;
            dropStep = DropStep.Climb;
            climbTimer = 0f;
            movement.Stop();
            if (mode == Mode.Wander) PickWanderPoint();
        }

        if (mode == Mode.Wander) Wander();
        else if (mode == Mode.FollowPlayer) Follow();
        else if (mode == Mode.Roam) movement.Roam(roamSpeed);
        else if (mode == Mode.DropOnPlayer) DropOnPlayer();
    }

    private void DropOnPlayer()
    {
        if (BootstrapLoader.Instance == null || BootstrapLoader.Instance.Player == null) return;

        Vector3 player = BootstrapLoader.Instance.Player.position;
        Vector3 away = Vector3.ProjectOnPlane(transform.position - player, Vector3.up);
        dropTimer -= Time.deltaTime;

        switch (dropStep)
        {
            case DropStep.Climb:
                climbTimer += Time.deltaTime;
                float range = dropRange + Mathf.Clamp((climbTimer - patience) * 0.25f, 0f, 2f);
                if (movement.IsOnCeiling && away.magnitude <= range && transform.position.y > player.y + 1.5f)
                {
                    movement.Stop();
                    dropTimer = dropDelay;
                    dropStep = DropStep.Wait;
                }
                else if (!CeilingAbove(player, out RaycastHit ceiling) || !movement.CrawlTo(ceiling.point, ceiling.normal, followSpeed))
                {
                    Follow();       // no ceiling, no map or no way up: stay on the floor
                }
                break;

            case DropStep.Wait:
                if (dropTimer > 0f) break;
                Vector3 side = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
                movement.Drop(player + side * landDistance);
                dropStep = DropStep.Fall;
                break;

            case DropStep.Fall:
                if (movement.IsFalling) break;
                dropTimer = landRecover;
                dropStep = DropStep.Recover;
                break;

            case DropStep.Recover:
                movement.Watch(player);
                if (dropTimer > 0f) break;
                dropTimer = chaseTime;
                dropStep = DropStep.Chase;
                break;

            case DropStep.Chase:
                Follow();
                if (dropTimer > 0f) break;
                climbTimer = 0f;
                dropStep = DropStep.Climb;
                break;
        }
    }

    private bool CeilingAbove(Vector3 player, out RaycastHit hit)
    {
        return Physics.Raycast(player + Vector3.up, Vector3.up, out hit, 30f, legs.GroundMask, QueryTriggerInteraction.Ignore)
            && hit.normal.y < -0.7f;
    }

    private void Wander()
    {
        if (!movement.HasArrived) return;

        waitTimer -= Time.deltaTime;
        if (waitTimer <= 0f) PickWanderPoint();
    }

    private void PickWanderPoint()
    {
        waitTimer = wanderWait;
        Vector3 point = startPosition + Random.insideUnitSphere * wanderRadius;
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, wanderRadius, NavMesh.AllAreas))
            movement.MoveTo(hit.position, wanderSpeed);
    }

    private void Follow()
    {
        if (attack != null && attack.TryLunge()) return;

        if (BootstrapLoader.Instance == null || BootstrapLoader.Instance.Player == null) return;

        Vector3 player = BootstrapLoader.Instance.Player.position;
        if (Vector3.Distance(transform.position, player) <= followStopDistance)
        {
            movement.Stop();
            movement.Watch(player);
        }
        else
            movement.MoveTo(player, followSpeed);
    }
}