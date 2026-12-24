using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// A one-time event. Fires once when all requirements are met, then stays fired forever (saved).
[RequireComponent(typeof(PersistentID))]
public class ScriptedEvent : MonoBehaviour
{
    [Serializable]
    public class Requirement
    {
        public PersistentID target;
        public string field = "door.locked";
        public bool value;

        // Fallback is the opposite of what we need, so "never recorded" = not met
        public bool IsMet => target != null && target.GetBool(field, !value) == value;
    }

    [SerializeField] private List<Requirement> requirements = new List<Requirement>();
    public UnityEvent onFire;

    private PersistentID pid;

    void Awake()
    {
        pid = GetComponent<PersistentID>();
    }

    public bool HasFired => pid.GetBool("event.fired");

    public void TryFire()
    {
        if (HasFired) return;

        foreach (Requirement r in requirements)
            if (!r.IsMet) return;

        pid.SetBool("event.fired", true);
        onFire.Invoke();
    }
}