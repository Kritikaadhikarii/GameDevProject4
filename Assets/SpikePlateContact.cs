using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshCollider))]
public sealed class SpikePlateContact : MonoBehaviour
{
    private const float ExposureTolerance = 0.005f;
    private readonly Collider[] overlaps = new Collider[32];
    private MeshCollider spikes;
    private MeshCollider plate;

    private void OnEnable()
    {
        spikes = GetComponent<MeshCollider>();
        plate = GetComponentInParent<MeshCollider>(true);
        if (plate == spikes)
            plate = transform.parent != null ? transform.parent.GetComponent<MeshCollider>() : null;
    }

    public bool IsExposedContact(Vector3 point)
    {
        return isActiveAndEnabled && plate != null && point.y > plate.bounds.max.y + ExposureTolerance;
    }

    public bool TouchesExposedSpikes(Vector3 feet, float height, float radius)
    {
        if (plate == null || !isActiveAndEnabled) return false;
        float exposedFrom = plate.bounds.max.y + ExposureTolerance;
        if (spikes.bounds.max.y <= exposedFrom) return false;

        Vector3 bottom = feet + Vector3.up * radius;
        Vector3 top = feet + Vector3.up * (height - radius);
        bottom.y = Mathf.Max(bottom.y, exposedFrom + radius);
        if (bottom.y > top.y) return false;

        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlaps,
            1 << gameObject.layer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (overlaps[i] == spikes) return true;
        return false;
    }
}
