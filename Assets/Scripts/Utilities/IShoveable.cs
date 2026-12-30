using UnityEngine;

public interface IShoveable
{
    void GetShoved(Vector3 direction, float distance, bool canStun);
}