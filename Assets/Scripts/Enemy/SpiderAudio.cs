using UnityEngine;

// Ambient loop while it's alive, plus chase sounds while it's hunting the player.
public class SpiderAudio : MonoBehaviour
{
    [Header("Ambient: loops the clip on this source while alive")]
    [SerializeField] private AudioSource ambientSource;
    [SerializeField] private float ambientVolume = 0.6f;
    [Tooltip("Ambient volume while hunting. Same as above = no change")]
    [SerializeField] private float ambientHuntVolume = 0.6f;

    [Header("Chase: loops the clip on this source while hunting, if it has one")]
    [SerializeField] private AudioSource chaseSource;
    [SerializeField] private float chaseVolume = 1f;
    [Tooltip("Played once when it first notices the player")]
    [SerializeField] private AudioClip[] spottedClips;
    [Tooltip("Played at random while hunting")]
    [SerializeField] private AudioClip[] chaseClips;
    [Tooltip("Random pause between chase clips, in seconds")]
    [SerializeField] private Vector2 chaseInterval = new Vector2(2f, 6f);

    [Header("Fades")]
    [Tooltip("Volume change per second")]
    [SerializeField] private float fadeSpeed = 2f;

    private SpiderBrain brain;
    private EnemyHealth health;
    private float nextChaseClip;

    private void Awake()
    {
        brain = GetComponent<SpiderBrain>();
        health = GetComponent<EnemyHealth>();
    }

    private void OnEnable()
    {
        if (brain != null) brain.Spotted += HandleSpotted;
        StartLoop(ambientSource, health != null && health.IsDead ? 0f : ambientVolume);
        StartLoop(chaseSource, 0f);
    }

    private void OnDisable()
    {
        if (brain != null) brain.Spotted -= HandleSpotted;
        if (ambientSource != null) ambientSource.Stop();
        if (chaseSource != null) chaseSource.Stop();
    }

    private void Update()
    {
        bool dead = health != null && health.IsDead;
        bool hunting = !dead && brain != null && brain.IsHunting;

        Fade(ambientSource, dead ? 0f : hunting ? ambientHuntVolume : ambientVolume);
        Fade(chaseSource, hunting ? chaseVolume : 0f);

        if (dead)
        {
            bool ambientDone = ambientSource == null || ambientSource.volume <= 0f;
            bool chaseDone = chaseSource == null || chaseSource.volume <= 0f;
            if (ambientDone && chaseDone) enabled = false;      // stops both sources
            return;
        }

        if (hunting && Time.time >= nextChaseClip) PlayChase(chaseClips);
    }

    private void HandleSpotted()
    {
        if (chaseSource != null) chaseSource.volume = chaseVolume;
        PlayChase(spottedClips);
    }

    private void PlayChase(AudioClip[] clips)
    {
        float length = 0f;
        if (chaseSource != null && clips != null && clips.Length > 0)
        {
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                chaseSource.PlayOneShot(clip);
                length = clip.length;
            }
        }
        nextChaseClip = Time.time + length + Random.Range(chaseInterval.x, chaseInterval.y);
    }

    private static void StartLoop(AudioSource source, float volume)
    {
        if (source == null) return;
        source.volume = volume;
        if (source.clip == null) return;
        source.loop = true;
        source.time = Random.Range(0f, source.clip.length * 0.95f);     // so several spiders don't sync up
        source.Play();
    }

    private void Fade(AudioSource source, float target)
    {
        if (source != null) source.volume = Mathf.MoveTowards(source.volume, target, fadeSpeed * Time.deltaTime);
    }
}