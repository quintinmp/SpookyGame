using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Put this near any surface (a top corner, a vent, a hole). Spiders appear on the closest
// surface and crawl off by themselves. Begin() can be called from a UnityEvent.
public class SpiderSpawner : MonoBehaviour
{
    [SerializeField] private GameObject spiderPrefab;
    [Tooltip("Off = waits for something to call Begin()")]
    [SerializeField] private bool beginOnStart = true;

    [Header("How many")]
    [Tooltip("0 = no limit")]
    [SerializeField] private int total = 3;
    [Tooltip("Waits for one to die before going over this")]
    [SerializeField] private int maxAlive = 3;
    [Tooltip("Random time between spawns, in seconds")]
    [SerializeField] private Vector2 interval = new Vector2(1f, 3f);

    [Header("How")]
    [Tooltip("Already hunting the player when they appear")]
    [SerializeField] private bool startHunting = false;
    [Tooltip("Waits until the player can't see this spot, so nobody watches one pop in")]
    [SerializeField] private bool onlyWhenUnseen = true;
    [Tooltip("What blocks the player's view. Your room and prop layers")]
    [SerializeField] private LayerMask viewBlockers = ~0;
    [Tooltip("Won't spawn while another of its spiders is still this close")]
    [SerializeField] private float clearRadius = 1.5f;

    private readonly List<EnemyHealth> spiders = new List<EnemyHealth>();
    private bool running;
    private int spawned;
    private float timer;

    private void Start()
    {
        if (beginOnStart) Begin();
    }

    // Starts over from zero each time it's called
    public void Begin()
    {
        running = true;
        spawned = 0;
        timer = 0f;
    }

    public void StopSpawning()
    {
        running = false;
    }

    private void Update()
    {
        if (!running) return;

        timer -= Time.deltaTime;
        if (timer > 0f || !HasRoom()) return;
        if (onlyWhenUnseen && PlayerCanSee()) return;

        SpawnOne();
        timer = Random.Range(interval.x, interval.y);
        if (total > 0 && spawned >= total) running = false;
    }

    // Spawns one right now and ignores the limits. Also fine to call from an event
    public void SpawnOne()
    {
        if (spiderPrefab == null) return;

        GameObject spider = Instantiate(spiderPrefab, transform.position, transform.rotation);

        // New objects go to the active scene, which could be Bootstrap. Keep it with this room
        SceneManager.MoveGameObjectToScene(spider, gameObject.scene);
        spawned++;

        EnemyHealth health = spider.GetComponent<EnemyHealth>();
        if (health != null) spiders.Add(health);

        SpiderBrain brain = spider.GetComponent<SpiderBrain>();
        if (startHunting && brain != null) brain.Alert();
    }

    private bool HasRoom()
    {
        int alive = 0;
        foreach (EnemyHealth spider in spiders)
        {
            if (spider == null || spider.IsDead) continue;
            alive++;
            if (Vector3.Distance(spider.transform.position, transform.position) < clearRadius) return false;
        }
        return alive < maxAlive;
    }

    private bool PlayerCanSee()
    {
        Camera view = Camera.main;
        if (view == null) return false;

        Vector3 offset = transform.position - view.transform.position;
        if (Vector3.Angle(view.transform.forward, offset) > view.fieldOfView) return false;     // roughly off screen
        return !Physics.Raycast(view.transform.position, offset.normalized,
            Mathf.Max(offset.magnitude - 0.5f, 0f), viewBlockers, QueryTriggerInteraction.Ignore);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, 0.25f);
    }
}