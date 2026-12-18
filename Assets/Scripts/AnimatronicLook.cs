using UnityEngine;

[RequireComponent(typeof(Animator))]
public class AnimatronicLook : MonoBehaviour
{
    [SerializeField] private Transform target;      // leave empty to use the main camera
    [SerializeField] private bool tracking = true;
    [SerializeField] private float blendSpeed = 2f; // how fast tracking fades in/out
    [Range(0f, 1f)][SerializeField] private float bodyWeight = 0.1f;
    [Range(0f, 1f)][SerializeField] private float headWeight = 1f;
    [Range(0f, 1f)][SerializeField] private float clampWeight = 0.5f;

    private Animator animator;
    private float weight;

    void Start()
    {
        animator = GetComponent<Animator>();
        if (target == null && Camera.main != null) target = Camera.main.transform;
        weight = tracking ? 1f : 0f;
    }

    void Update()
    {
        weight = Mathf.MoveTowards(weight, tracking ? 1f : 0f, blendSpeed * Time.deltaTime);
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (target == null) return;
        animator.SetLookAtWeight(weight, bodyWeight, headWeight, 0f, clampWeight);
        animator.SetLookAtPosition(target.position);
    }

    public void SetTracking(bool on) => tracking = on;
}