using UnityEngine;
using UnityEngine.Audio;

public static class AudioUtil
{
    // Like AudioSource.PlayClipAtPoint, but routed to a mixer group
    public static AudioSource PlayClipAt(AudioClip clip, Vector3 position, float volume,
                                         AudioMixerGroup group, float pitch = 1f)
    {
        if (clip == null) return null;

        GameObject go = new GameObject("OneShot_" + clip.name);
        go.transform.position = position;

        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.spatialBlend = 1f;
        source.outputAudioMixerGroup = group;
        source.Play();

        Object.Destroy(go, clip.length / Mathf.Max(0.01f, Mathf.Abs(pitch)) + 0.1f);
        return source;
    }
}