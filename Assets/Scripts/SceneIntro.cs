using UnityEngine;

public class SceneIntro : MonoBehaviour
{
    [SerializeField] private string spawnID = "Default";
    [SerializeField] private bool hasElevator = true;

    public string SpawnID => spawnID;
    public bool HasElevator => hasElevator;
}