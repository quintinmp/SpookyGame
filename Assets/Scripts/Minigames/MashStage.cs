using UnityEngine;

[System.Serializable]
public class MashStage
{
    public int tokenReward = 3;   // paid once, on the first win

    [Header("Buttons")]
    public float minHold = 1.5f;
    public float maxHold = 3.5f;
    public float dropTime = 0.8f;

    [Header("Opponent")]
    public float climbTime = 50f;
    [Range(0f, 1f)] public float catchChance = 0.5f;
}