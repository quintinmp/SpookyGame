using System.Collections;
using UnityEngine;

public class HingeOpen : MonoBehaviour
{
    [SerializeField] private Vector3 openAngles = new Vector3(0f, -100f, 0f); // relative to closed
    [SerializeField] private float duration = 0.6f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openClip;

    private Quaternion closedRot;
    private bool isOpen;

    void Awake() => closedRot = transform.localRotation;

    public void Open()
    {
        if (isOpen) return;
        isOpen = true;
        if (audioSource != null && openClip != null) audioSource.PlayOneShot(openClip);
        StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        Quaternion openRot = closedRot * Quaternion.Euler(openAngles);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            transform.localRotation = Quaternion.Slerp(closedRot, openRot, k);
            yield return null;
        }
        transform.localRotation = openRot;
    }
}