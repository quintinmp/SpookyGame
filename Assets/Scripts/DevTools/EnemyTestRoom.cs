using UnityEngine;

// One enemy test room: its spawn area, the cube that blocks its hallway, and the light over its door.
public class EnemyTestRoom : MonoBehaviour
{
    [SerializeField] private EnemySpawnArea area;
    [SerializeField] private GameObject blocker;     // hallway cube, on when this room is closed
    [SerializeField] private GameObject indicator;   // light/bulb over the door, on when active
    [SerializeField] private bool startsActive;      // set on exactly one room

    [SerializeField] private string roomName = "Room";
    public string RoomName => roomName;

    private void OnEnable()
    {
        DevSpawn.Changed += Refresh;
        Refresh();
    }

    private void OnDisable() => DevSpawn.Changed -= Refresh;

    private void Start()
    {
        if (startsActive && DevSpawn.ActiveRoom == null) DevSpawn.SetRoom(this);
    }

    public void Spawn(GameObject prefab, int count) => area.Spawn(prefab, count);

    private void Refresh()
    {
        bool active = DevSpawn.ActiveRoom == this;
        if (blocker != null) blocker.SetActive(!active);
        if (indicator != null) indicator.SetActive(active);
    }
}