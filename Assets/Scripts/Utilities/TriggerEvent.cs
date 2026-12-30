using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider))]
public class TriggerEvent : MonoBehaviour
{
    [SerializeField] string playerTag = "Player";
    [SerializeField] bool startArmed = true;
    [SerializeField] bool fireOnce = true;
    [SerializeField] UnityEvent onEnter;

    bool armed;
    bool hasFired;
    bool playerInside;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void Awake()
    {
        armed = startArmed;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        playerInside = true;
        TryFire();
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag)) playerInside = false;
    }

    public void Arm()
    {
        armed = true;
        TryFire();
    }

    public void Disarm() => armed = false;

    public void ResetTrigger() => hasFired = false;

    void TryFire()
    {
        if (!armed || !playerInside) return;
        if (fireOnce && hasFired) return;

        hasFired = true;
        onEnter.Invoke();
    }
}