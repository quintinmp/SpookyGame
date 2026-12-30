using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// One per room/area. Scans every surface inside the box when the scene loads (and again
// if a spider notices something moved) and links the points up, so spiders can find a way across floor, walls, ceiling and props.
public class SpiderSurfaceMap : MonoBehaviour
{
    [Tooltip("Box to scan, centered on this object. Make it just cover the room")]
    [SerializeField] private Vector3 size = new Vector3(10f, 5f, 10f);
    [Tooltip("Same layers as Ground Mask on SpiderLegs")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("Smaller = more accurate, but slower to build")]
    [SerializeField] private float spacing = 0.6f;
    [Tooltip("Room needed above a surface for the spider to use it. Keeps it out of shelf gaps")]
    [SerializeField] private float clearance = 0.5f;
    [Tooltip("Build time per frame in milliseconds")]
    [SerializeField] private float buildBudget = 4f;
    [SerializeField] private bool showPoints = true;
    [Tooltip("Off = scans once when the scene loads. Only turn on for a room with things that move")]
    [SerializeField] private bool allowRescans = false;

    private class Point
    {
        public Vector3 position, normal;
        public int area = -1;
        public float blockedCost, blockedUntil;
        public float penalty => Time.time < blockedUntil ? blockedCost : 0f;
        public readonly List<int> links = new List<int>();
    }

    private static readonly List<SpiderSurfaceMap> maps = new List<SpiderSurfaceMap>();

    // While rescanning, spiders keep using the old points until the new ones are ready
    private List<Point> points = new List<Point>();
    private Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
    private List<Point> newPoints;
    private Dictionary<long, List<int>> newCells;
    private bool building;
    private float lastBuilt;
    private int[] areaSizes = new int[0];
    private int biggestArea;

    private struct AvoidZone
    {
        public Vector3 center;
        public float radius, until;
    }
    private readonly List<AvoidZone> avoided = new List<AvoidZone>();
    private readonly List<int> nearby = new List<int>();
    private float sliceStart;

    public bool IsReady { get; private set; }
    public static bool AnyBuilding
    {
        get
        {
            foreach (SpiderSurfaceMap map in maps)
                if (map.building) return true;
            return false;
        }
    }
    public float Spacing => spacing;
    private float LinkRange => spacing * 1.6f;

    public static SpiderSurfaceMap At(Vector3 position)
    {
        foreach (SpiderSurfaceMap map in maps)
        {
            Vector3 offset = position - map.transform.position;
            if (map.IsReady
                && Mathf.Abs(offset.x) <= map.size.x * 0.5f + 0.5f
                && Mathf.Abs(offset.y) <= map.size.y * 0.5f + 0.5f
                && Mathf.Abs(offset.z) <= map.size.z * 0.5f + 0.5f)
                return map;
        }
        return null;
    }

    private void OnEnable()
    {
        maps.Add(this);
        building = false;
        StartCoroutine(Build());
    }

    private void OnDisable()
    {
        maps.Remove(this);
        IsReady = false;
    }

    // Something moved. Scans again in the background, at most every few seconds
    public void Rescan()
    {
        if (!allowRescans || building || !IsReady || Time.time - lastBuilt < 5f) return;
        StartCoroutine(Build());
    }

    // Does the map know about the surface here? No = something got moved since the last scan
    public bool Knows(Vector3 position, Vector3 normal)
    {
        Nearby(points, cells, position, 1.2f);
        foreach (int i in nearby)
        {
            float height = Mathf.Abs(Vector3.Dot(points[i].position - position, normal));
            bool sameWay = Vector3.Dot(points[i].normal, normal) > 0.5f;
            if (height < (sameWay ? 0.2f : 0.8f)) return true;
        }
        return false;
    }

    // ---- Building ----

    private IEnumerator Build()
    {
        building = true;
        newPoints = new List<Point>();
        newCells = new Dictionary<long, List<int>>();
        yield return null;      // let the rest of the scene finish loading

        float started = Time.realtimeSinceStartup;
        sliceStart = started;

        // Rays both ways along all three axes find every surface
        for (int axis = 0; axis < 3; axis++)
        {
            Vector3 along = Axis(axis), sideA = Axis((axis + 1) % 3), sideB = Axis((axis + 2) % 3);
            float length = Mathf.Abs(Vector3.Dot(size, along));
            float sizeA = Mathf.Abs(Vector3.Dot(size, sideA)), sizeB = Mathf.Abs(Vector3.Dot(size, sideB));

            for (float a = spacing * 0.5f; a < sizeA; a += spacing)
            {
                for (float b = spacing * 0.5f; b < sizeB; b += spacing)
                {
                    Vector3 middle = transform.position + sideA * (a - sizeA * 0.5f) + sideB * (b - sizeB * 0.5f);
                    ScanLine(middle - along * (length * 0.5f), along, length);
                    ScanLine(middle + along * (length * 0.5f), -along, length);
                }
                if (OverBudget()) { yield return null; sliceStart = Time.realtimeSinceStartup; }
            }
        }

        for (int i = 0; i < newPoints.Count; i++)
        {
            Nearby(newPoints, newCells, newPoints[i].position, LinkRange);
            foreach (int other in nearby)
            {
                if (other <= i || !CanLink(newPoints[i], newPoints[other])) continue;
                newPoints[i].links.Add(other);
                newPoints[other].links.Add(i);
            }
            if (OverBudget()) { yield return null; sliceStart = Time.realtimeSinceStartup; }
        }

        int areas = LabelAreas(newPoints);
        points = newPoints;
        cells = newCells;

        areaSizes = new int[areas];
        biggestArea = 0;
        foreach (Point p in points)
            biggestArea = Mathf.Max(biggestArea, ++areaSizes[p.area]);

        IsReady = true;
        building = false;
        lastBuilt = Time.time;
        Debug.Log($"SpiderSurfaceMap: {points.Count} points, {areas} separate areas, {Time.realtimeSinceStartup - started:F1}s", this);
    }

    private bool OverBudget()
    {
        bool black = ScreenFade.Instance != null && ScreenFade.Instance.IsBlack;
        return (Time.realtimeSinceStartup - sliceStart) * 1000f > (black ? 50f : buildBudget);
    }

    private static Vector3 Axis(int i)
    {
        return new Vector3(i == 0 ? 1f : 0f, i == 1 ? 1f : 0f, i == 2 ? 1f : 0f);
    }

    private void ScanLine(Vector3 start, Vector3 direction, float length)
    {
        float travelled = 0f;
        for (int i = 0; i < 64 && travelled < length; i++)
        {
            if (!Cast(start + direction * travelled, direction, length - travelled, out RaycastHit hit)) return;
            travelled = Vector3.Dot(hit.point - start, direction) + 0.02f;

            // Angled surfaces get picked up by whichever axis faces them best
            if (Vector3.Dot(hit.normal, -direction) < 0.7f) continue;

            // Starts just behind the surface so it also catches things pressed flat against it,
            // like the bottom of a crate on the floor or the back of a shelf on a wall
            if (Cast(hit.point - hit.normal * 0.05f, hit.normal, clearance + 0.05f, out _)) continue;
            if (Physics.CheckSphere(hit.point + hit.normal * 0.1f, 0.03f, groundMask, QueryTriggerInteraction.Ignore)) continue;

            newPoints.Add(new Point { position = hit.point, normal = hit.normal });
            long key = Key(hit.point);
            if (!newCells.TryGetValue(key, out List<int> cell)) newCells[key] = cell = new List<int>();
            cell.Add(newPoints.Count - 1);
        }
    }

    private bool CanLink(Point a, Point b)
    {
        Vector3 offset = b.position - a.position;
        float facing = Vector3.Dot(a.normal, b.normal);
        float riseA = Vector3.Dot(offset, a.normal);        // b above a's surface?
        float riseB = -Vector3.Dot(offset, b.normal);       // a above b's surface?
        Vector3 liftedA = a.position + a.normal * 0.1f;
        Vector3 liftedB = b.position + b.normal * 0.1f;

        // Same surface
        if (facing > 0.77f)
        {
            if (Mathf.Abs(riseA) > spacing * 0.3f && facing > 0.99f) return false;
            Vector3 middle = (liftedA + liftedB) * 0.5f;
            return Clear(liftedA, liftedB) && Cast(middle, -a.normal, 0.1f + spacing * 0.4f, out _);
        }

        if (facing < -0.5f) return false;       // opposite sides of something

        // Inside corner, like floor to wall
        if (riseA > 0f && riseB > 0f) return Clear(liftedA, liftedB);

        // Outside corner, like the edge of a crate
        if (riseA < 0f && riseB < 0f)
        {
            Vector3 over = b.position - a.normal * riseA + a.normal * 0.1f + b.normal * 0.1f;
            return Clear(liftedA, over) && Clear(over, liftedB);
        }

        return false;
    }

    private static int LabelAreas(List<Point> points)
    {
        int areas = 0;
        Stack<int> open = new Stack<int>();
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i].area >= 0) continue;
            points[i].area = areas;
            open.Push(i);
            while (open.Count > 0)
            {
                foreach (int link in points[open.Pop()].links)
                {
                    if (points[link].area >= 0) continue;
                    points[link].area = areas;
                    open.Push(link);
                }
            }
            areas++;
        }
        return areas;
    }

    private bool Cast(Vector3 origin, Vector3 direction, float length, out RaycastHit hit)
    {
        return Physics.Raycast(origin, direction, out hit, length, groundMask, QueryTriggerInteraction.Ignore);
    }

    private bool Clear(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        return !Cast(from, offset.normalized, offset.magnitude, out _);
    }

    // ---- Lookup ----

    private long Key(Vector3 p)
    {
        return Key(Mathf.FloorToInt(p.x / LinkRange), Mathf.FloorToInt(p.y / LinkRange), Mathf.FloorToInt(p.z / LinkRange));
    }

    private static long Key(int x, int y, int z)
    {
        return ((long)(uint)(x & 0xFFFFF) << 40) | ((long)(uint)(y & 0xFFFFF) << 20) | (uint)(z & 0xFFFFF);
    }

    private void Nearby(List<Point> points, Dictionary<long, List<int>> cells, Vector3 position, float range)
    {
        nearby.Clear();
        int reach = Mathf.CeilToInt(range / LinkRange);
        int cx = Mathf.FloorToInt(position.x / LinkRange);
        int cy = Mathf.FloorToInt(position.y / LinkRange);
        int cz = Mathf.FloorToInt(position.z / LinkRange);

        for (int x = -reach; x <= reach; x++)
            for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    if (!cells.TryGetValue(Key(cx + x, cy + y, cz + z), out List<int> cell)) continue;
                    foreach (int i in cell)
                        if ((points[i].position - position).sqrMagnitude <= range * range) nearby.Add(i);
                }
    }

    // Closest linked point on a surface facing roughly the same way. area -1 = any
    private int Closest(Vector3 position, Vector3 normal, int area, float facing = 0.5f)
    {
        int best = -1;
        float bestDistance = Mathf.Infinity;
        Nearby(points, cells, position, spacing * 3f);
        foreach (int i in nearby)
        {
            Point p = points[i];
            if (p.links.Count == 0 || (area >= 0 && p.area != area) || Vector3.Dot(p.normal, normal) < facing) continue;
            float distance = (p.position - position).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = i; }
        }
        return best;
    }

    // Where a route from here should begin
    private int StartPoint(Vector3 from, Vector3 normal)
    {
        int start = Closest(from, normal, -1);
        if (start < 0) start = Closest(from, normal, -1, -0.5f);    // on something too thin to have points
        return start;
    }

    // Is it somewhere with no way off, like a grate that isn't joined to anything?
    public bool IsIsland(Vector3 from, Vector3 normal)
    {
        int start = StartPoint(from, normal);
        return start < 0 || !IsMainArea(points[start].area);
    }

    // Anything decently sized counts. Little scraps don't
    private bool IsMainArea(int area)
    {
        return areaSizes[area] >= biggestArea * 0.1f;
    }

    // Keep everyone away from a spot for a while
    public void AvoidArea(Vector3 center, float radius, float seconds)
    {
        avoided.RemoveAll(zone => Time.time > zone.until);
        avoided.Add(new AvoidZone { center = center, radius = radius, until = Time.time + seconds });
    }

    private bool IsAvoided(Vector3 position)
    {
        foreach (AvoidZone zone in avoided)
            if (Time.time <= zone.until && (position - zone.center).sqrMagnitude < zone.radius * zone.radius) return true;
        return false;
    }

    // An open spot it could jump to: in clear view, and part of the main surfaces
    public bool FindLanding(Vector3 body, float minDistance, float maxDistance, out Vector3 position, out Vector3 normal)
    {
        position = body;
        normal = Vector3.up;
        for (int i = 0; i < 300 && points.Count > 0; i++)
        {
            Point p = points[Random.Range(0, points.Count)];
            if (p.links.Count < 5 || !IsMainArea(p.area) || p.penalty > 0f || IsAvoided(p.position)) continue;

            float distance = Vector3.Distance(p.position, body);
            if (distance < minDistance || distance > maxDistance) continue;
            if (Vector3.Dot(p.normal, body - p.position) < 0.2f) continue;      // facing away
            if (!Clear(body, p.position + p.normal * 0.3f)) continue;

            position = p.position;
            normal = p.normal;
            return true;
        }
        return false;
    }

    // Anywhere on the main surfaces that the eyes can't see. For moving a hopelessly stuck one
    public bool FindUnseen(Vector3 eyes, out Vector3 position, out Vector3 normal)
    {
        position = normal = Vector3.zero;
        for (int i = 0; i < 100 && points.Count > 0; i++)
        {
            Point p = points[Random.Range(0, points.Count)];
            if (p.links.Count < 5 || !IsMainArea(p.area) || IsAvoided(p.position) || !IsHidden(p.position, p.normal, eyes)) continue;
            position = p.position;
            normal = p.normal;
            return true;
        }
        return false;
    }

    // A random place it can actually get to from here
    public bool RandomPoint(Vector3 from, Vector3 fromNormal, out Vector3 position, out Vector3 normal)
    {
        position = from;
        normal = fromNormal;
        int start = StartPoint(from, fromNormal);
        if (start < 0) return false;

        for (int i = 0; i < 20; i++)
        {
            Point p = points[Random.Range(0, points.Count)];
            if (p.area != points[start].area || p.penalty > 0f) continue;
            if (Vector3.Distance(p.position, from) < 2f || IsAvoided(p.position)) continue;
            position = p.position;
            normal = p.normal;
            return true;
        }
        return false;
    }

    // A reachable place the threat can't see, preferring ones close to the spider
    public bool FindHidingSpot(Vector3 from, Vector3 fromNormal, Vector3 threatEyes, float minFromThreat, float maxDistance,
        out Vector3 position, out Vector3 normal)
    {
        position = from;
        normal = fromNormal;
        int start = StartPoint(from, fromNormal);
        if (start < 0) return false;

        float best = Mathf.Infinity;
        for (int i = 0; i < 150; i++)
        {
            Point p = points[Random.Range(0, points.Count)];
            if (p.area != points[start].area || p.penalty > 0f) continue;

            float distance = Vector3.Distance(p.position, from);
            if (distance > maxDistance || Vector3.Distance(p.position, threatEyes) < minFromThreat) continue;

            // Don't run past the threat to get there
            Vector3 toThreat = threatEyes - from;
            if (Vector3.Angle(p.position - from, toThreat) < 40f && distance > toThreat.magnitude * 0.7f) continue;

            float score = distance + Random.value * 3f;
            if (score >= best || !IsHidden(p.position, p.normal, threatEyes)) continue;
            best = score;
            position = p.position;
            normal = p.normal;
        }
        return best < Mathf.Infinity;
    }

    // Checks the middle and four points around it, so it isn't half sticking out
    private bool IsHidden(Vector3 position, Vector3 normal, Vector3 eyes)
    {
        Vector3 middle = position + normal * 0.3f;
        Vector3 across = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.7f ? Vector3.forward : Vector3.up).normalized * 0.4f;
        Vector3 along = Vector3.Cross(normal, across);
        return !Clear(eyes, middle)
            && !Clear(eyes, middle + across) && !Clear(eyes, middle - across)
            && !Clear(eyes, middle + along) && !Clear(eyes, middle - along);
    }

    // Makes a spot less attractive after a spider failed to get through it
    public void Discourage(Vector3 position, Vector3 normal)
    {
        int i = Closest(position, normal, -1);
        if (i < 0) return;
        Point p = points[i];
        p.blockedCost = p.penalty + spacing * 10f;
        p.blockedUntil = Time.time + 30f;
    }

    // ---- Pathfinding (A*) ----

    // variety: 0 = always the shortest way, 1 = wanders off it quite a bit
    public bool FindPath(Vector3 from, Vector3 fromNormal, Vector3 to, Vector3 toNormal, float variety,
        List<Vector3> path, List<Vector3> normals)
    {
        path.Clear();
        normals.Clear();
        if (!IsReady) return false;

        int start = StartPoint(from, fromNormal);
        if (start < 0) return false;
        int goal = Closest(to, toNormal, points[start].area);

        // Top too narrow to have points (a thin shelf, say): settle for the side, right next to it
        if (goal < 0 || Mathf.Abs(Vector3.Dot(points[goal].position - to, toNormal)) > 0.4f)
        {
            int beside = Closest(to, toNormal, points[start].area, -0.5f);
            if (beside >= 0) goal = beside;
        }
        if (goal < 0) return false;

        float[] cost = new float[points.Count];
        int[] cameFrom = new int[points.Count];
        bool[] done = new bool[points.Count];
        for (int i = 0; i < cost.Length; i++) { cost[i] = Mathf.Infinity; cameFrom[i] = -1; }

        List<KeyValuePair<float, int>> heap = new List<KeyValuePair<float, int>>();
        cost[start] = 0f;
        Push(heap, 0f, start);

        while (heap.Count > 0)
        {
            int current = Pop(heap);
            if (current == goal) break;
            if (done[current]) continue;
            done[current] = true;

            foreach (int next in points[current].links)
            {
                if (done[next]) continue;
                float step = Vector3.Distance(points[current].position, points[next].position);
                float total = cost[current] + step * (1f + Random.value * variety) + points[next].penalty
                    + (IsAvoided(points[next].position) ? spacing * 5f : 0f);
                if (total >= cost[next]) continue;
                cost[next] = total;
                cameFrom[next] = current;
                Push(heap, total + Vector3.Distance(points[next].position, points[goal].position), next);
            }
        }

        if (start != goal && cameFrom[goal] < 0) return false;

        for (int i = goal; i >= 0; i = cameFrom[i])
        {
            path.Add(points[i].position);
            normals.Add(points[i].normal);
        }
        path.Reverse();
        normals.Reverse();
        return true;
    }

    private static void Push(List<KeyValuePair<float, int>> heap, float priority, int value)
    {
        heap.Add(new KeyValuePair<float, int>(priority, value));
        int i = heap.Count - 1;
        while (i > 0)
        {
            int parent = (i - 1) / 2;
            if (heap[parent].Key <= heap[i].Key) break;
            KeyValuePair<float, int> swap = heap[parent]; heap[parent] = heap[i]; heap[i] = swap;
            i = parent;
        }
    }

    private static int Pop(List<KeyValuePair<float, int>> heap)
    {
        int result = heap[0].Value;
        int last = heap.Count - 1;
        heap[0] = heap[last];
        heap.RemoveAt(last);

        int i = 0;
        while (true)
        {
            int small = i, left = i * 2 + 1, right = left + 1;
            if (left < last && heap[left].Key < heap[small].Key) small = left;
            if (right < last && heap[right].Key < heap[small].Key) small = right;
            if (small == i) return result;
            KeyValuePair<float, int> swap = heap[small]; heap[small] = heap[i]; heap[i] = swap;
            i = small;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.position, size);
        if (!showPoints || !IsReady) return;

        // Green = usable, red = nothing connects to it
        foreach (Point p in points)
        {
            Gizmos.color = p.links.Count > 0 ? Color.green : Color.red;
            Gizmos.DrawLine(p.position, p.position + p.normal * 0.15f);
        }
    }
}