using UnityEngine;

// Scene-side bridge to Bootstrap's game state. Wire UnityEvents (switches, triggers) to these.
public class GameStateActions : MonoBehaviour
{
    public void PowerElevator() => SetPower(true);
    public void UnpowerElevator() => SetPower(false);

    public void UnlockFloor(string scene) => SetFloor(scene, true);
    public void LockFloor(string scene) => SetFloor(scene, false);

    void SetPower(bool on)
    {
        if (GameStateManager.Instance != null) GameStateManager.Instance.SetElevatorPowered(on);
    }

    void SetFloor(string scene, bool unlocked)
    {
        if (GameStateManager.Instance != null) GameStateManager.Instance.SetFloorUnlocked(scene, unlocked);
    }
}