using UnityEngine;

public class UISounds : MonoBehaviour
{
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip moveClip;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private AudioClip backClip;
    [SerializeField] private float backVolume = 1f;
    [SerializeField] private float moveVolume = 0.6f;
    [SerializeField] private float clickVolume = 1f;

    private float lastMoveTime;

    public void PlayMove()
    {
        // Stops a double sound if hover and selection land on the same frame
        if (Time.unscaledTime - lastMoveTime < 0.05f) return;
        lastMoveTime = Time.unscaledTime;
        if (moveClip != null) source.PlayOneShot(moveClip, moveVolume);
    }

    public void PlayClick()
    {
        if (clickClip != null) source.PlayOneShot(clickClip, clickVolume);
    }

    public void PlayBack()
    {
        if (backClip != null) source.PlayOneShot(backClip, backVolume);
    }
}