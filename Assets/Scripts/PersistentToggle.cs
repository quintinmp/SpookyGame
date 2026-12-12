using UnityEngine;

// Remembers whether a GameObject is active, or a component (Light etc.) is enabled.
// Put this on an object that is always active, not on the target itself.
[RequireComponent(typeof(PersistentID))]
public class PersistentToggle : MonoBehaviour
{
    [Tooltip("GameObject to turn on/off")]
    [SerializeField] private GameObject targetObject;
    [Tooltip("Or a component to enable/disable (Light, etc.)")]
    [SerializeField] private Behaviour targetComponent;

    private PersistentID pid;

    void Awake()
    {
        pid = GetComponent<PersistentID>();
        Apply(pid.GetBool("toggle.on", CurrentState()));   // nothing recorded = keep scene's state
    }

    public void SetOn(bool on)
    {
        Apply(on);
        pid.SetBool("toggle.on", on);
    }

    public void TurnOn() => SetOn(true);
    public void TurnOff() => SetOn(false);

    void Apply(bool on)
    {
        if (targetObject != null) targetObject.SetActive(on);
        if (targetComponent != null) targetComponent.enabled = on;
    }

    bool CurrentState() =>
        targetObject != null ? targetObject.activeSelf
                             : targetComponent != null && targetComponent.enabled;
}