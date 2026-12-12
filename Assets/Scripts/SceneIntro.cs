using UnityEngine;

public class SceneIntro : MonoBehaviour
{
    [SerializeField] private bool startInElevator = false;
    [SerializeField] private string spawnID = "Default";   // used when not starting in the elevator

    public bool StartInElevator => startInElevator;
    public string SpawnID => spawnID;
}