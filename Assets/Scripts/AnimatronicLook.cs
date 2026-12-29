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
    [SerializeField] private float switchTime = 0.4f;   // turning from one target to another

    private Animator animator;
    private float weight;
    private Transform lookOverride;
    private Vector3 lookPoint, switchFrom;
    private float switchT = 1f;

    void Start()
    {
        animator = GetComponent<Animator>();
        if (target == null && Camera.main != null) target = Camera.main.transform;
        weight = tracking ? 1f : 0f;
    }

    void Update()
    {
        weight = Mathf.MoveTowards(weight, tracking ? 1f : 0f, blendSpeed * Time.deltaTime);
        Transform current = lookOverride != null ? lookOverride : target;
        if (current == null) return;
        switchT = Mathf.MoveTowards(switchT, 1f, Time.deltaTime / switchTime);
        lookPoint = Vector3.Lerp(switchFrom, current.position, Mathf.SmoothStep(0f, 1f, switchT));
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (target == null) return;
        animator.SetLookAtWeight(weight, bodyWeight, headWeight, 0f, clampWeight);
        animator.SetLookAtPosition(lookPoint);
    }

    // null = back to the normal target
    public void SetTarget(Transform t)
    {
        if (t == lookOverride) return;
        lookOverride = t;
        switchFrom = lookPoint;
        switchT = 0f;
    }

    public void SetTracking(bool on) => tracking = on;
}