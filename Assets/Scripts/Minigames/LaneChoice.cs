using System;
using UnityEngine;

public enum LaneChoice { Front, Back, Random }

[Serializable]
public class MoverSpawn
{
    public GameObject prefab;
    public int count = 1;
    public LaneChoice lane = LaneChoice.Random;
    public Vector2 speedRange = new Vector2(1.5f, 2.5f);
}

[Serializable]
public class Lane
{
    public Transform pointA;
    public Transform pointB;   // movers go A→B or B→A at random
}