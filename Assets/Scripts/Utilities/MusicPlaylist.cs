using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class MusicPlaylist : MonoBehaviour
{
    [SerializeField] private AudioClip[] songs;
    [SerializeField] private bool randomOrder;

    private readonly List<int> remaining = new List<int>();
    private AudioSource source;
    private int index = -1;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.loop = false;
        source.playOnAwake = false;
    }

    private void Update()
    {
        if (songs.Length == 0 || AudioListener.pause || source.isPlaying) return;

        index = randomOrder ? NextRandom() : (index + 1) % songs.Length;
        remaining.Remove(index);

        source.clip = songs[index];
        source.Play();
    }

    private int NextRandom()
    {
        // Everything has played, so start a new round
        if (remaining.Count == 0)
        {
            for (int i = 0; i < songs.Length; i++)
                remaining.Add(i);
        }

        int pick = Random.Range(0, remaining.Count);

        // Don't start a new round with the song that just ended
        if (remaining[pick] == index && remaining.Count > 1)
            pick = (pick + 1) % remaining.Count;

        return remaining[pick];
    }
}