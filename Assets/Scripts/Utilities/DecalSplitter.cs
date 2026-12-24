using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class DecalSplitter
{
    private static readonly Collider[] _results = new Collider[16];

    // Call after the decal's mask is set, before parenting it
    public static void SplitAcrossSurfaces(GameObject decal, Collider hitCollider, LayerMask mask)
    {
        if (!decal.TryGetComponent(out DecalProjector projector)) return;

        Transform t = decal.transform;
        Vector3 center = t.TransformPoint(projector.pivot);
        Vector3 halfExtents = projector.size * 0.5f;

        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, _results, t.rotation,
            mask, QueryTriggerInteraction.Ignore);

        uint handled = projector.renderingLayerMask;

        for (int i = 0; i < count; i++)
        {
            Collider col = _results[i];
            if (col == hitCollider) continue;
            if (!col.TryGetComponent(out Renderer rend)) continue;

            uint layers = rend.renderingLayerMask;
            if ((layers & ~handled) == 0) continue;   // this layer already has a decal

            GameObject copy = DecalPool.SpawnCopy(projector, t.position, t.rotation);
            copy.GetComponent<DecalProjector>().renderingLayerMask = layers;
            copy.transform.SetParent(col.transform, true);
            handled |= layers;
        }
    }
}