using UnityEngine;

public class RandomIdleStart : MonoBehaviour
{
    [SerializeField] private float minSpeed = 0.9f;
    [SerializeField] private float maxSpeed = 1.1f;

    private void Start()
    {
        foreach (Animator animator in GetComponentsInChildren<Animator>())
        {
            // 0 = whatever state it's already in, Random.value = how far into the clip
            animator.Play(0, 0, Random.value);
            animator.speed = Random.Range(minSpeed, maxSpeed);
        }
    }
}