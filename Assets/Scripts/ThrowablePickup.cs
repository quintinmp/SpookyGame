using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

[RequireComponent(typeof(Rigidbody))]
public class ThrowablePickup : MonoBehaviour, IInteractable
{
    [SerializeField] private string displayName = "Can";
    [SerializeField] private Vector3 holdOffset;      // local position on the anchor
    [SerializeField] private Vector3 holdRotation;    // local euler on the anchor
    [SerializeField] private Sprite hudIcon;
    public Sprite HudIcon => hudIcon;

    public Vector3 HoldOffset => holdOffset;
    public Vector3 HoldRotation => holdRotation;
    public string InteractPrompt => $"Pick up {displayName}";

    private Rigidbody _rb;
    private Collider[] _colliders;
    private Scene _homeScene;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _colliders = GetComponentsInChildren<Collider>();
        _homeScene = gameObject.scene;
    }

    public void Interact()
    {
        if (ThrowableHolder.Instance != null)
            ThrowableHolder.Instance.PickUp(this);
    }

    public void SetHeld(bool held)
    {
        // Kinematic bodies don't support Continuous Dynamic, and interpolation fights parenting
        if (held)
        {
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _rb.interpolation = RigidbodyInterpolation.None;
        }

        _rb.isKinematic = held;
        foreach (Collider c in _colliders) c.enabled = !held;

        if (!held)
        {
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;

            if (_homeScene.IsValid() && gameObject.scene != _homeScene)
                SceneManager.MoveGameObjectToScene(gameObject, _homeScene);
        }
    }

    public void Launch(Vector3 velocity, Vector3 angularVelocity)
    {
        _rb.linearVelocity = velocity;
        _rb.angularVelocity = angularVelocity;
    }

    // Stops it colliding with the player's capsule right after leaving the hand
    public void IgnoreCollisionFor(Collider[] others, float seconds)
    {
        StartCoroutine(IgnoreRoutine(others, seconds));
    }

    private IEnumerator IgnoreRoutine(Collider[] others, float seconds)
    {
        SetIgnore(others, true);
        yield return new WaitForSeconds(seconds);
        SetIgnore(others, false);
    }

    private void SetIgnore(Collider[] others, bool ignore)
    {
        foreach (Collider mine in _colliders)
        {
            if (mine == null) continue;
            foreach (Collider other in others)
                if (other != null) Physics.IgnoreCollision(mine, other, ignore);
        }
    }
}