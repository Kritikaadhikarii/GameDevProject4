using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshCollider))]
public sealed class SpringLaunchPad : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float upwardSpeed = 14f;
    [SerializeField] private Vector2 sidewaysSpeed = new Vector2(4.5f, 8f);

    private Vector3 restPosition;
    private Vector3 restScale;
    private Vector3 anchor;
    private MeshCollider padCollider;
    private float elapsed;
    private const float RecoilDuration = 0.65f;

    private void Awake()
    {
        padCollider = GetComponent<MeshCollider>();
        restPosition = transform.localPosition;
        restScale = transform.localScale;
        Bounds bounds = GetComponent<MeshFilter>().sharedMesh.bounds;
        anchor = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        elapsed = RecoilDuration;
    }

    public bool IsUnderFoot(Vector3 feet)
    {
        var ray = new Ray(feet + Vector3.up * 0.17f, Vector3.down);
        return padCollider.Raycast(ray, out var hit, 0.28f) && hit.normal.y >= 0.6f;
    }

    public Vector3 Launch()
    {
        elapsed = 0f;
        Deform(0.66f);
        float angle = Random.Range(0f, 2f * Mathf.PI);
        float distance = Random.Range(sidewaysSpeed.x, sidewaysSpeed.y);
        return new Vector3(Mathf.Cos(angle) * distance, upwardSpeed, Mathf.Sin(angle) * distance);
    }

    private void Update()
    {
        if (elapsed >= RecoilDuration) return;
        elapsed = Mathf.Min(elapsed + Time.deltaTime, RecoilDuration);
        float envelope = Mathf.Pow(1f - elapsed / RecoilDuration, 2f);
        Deform(1f - 0.34f * Mathf.Cos(elapsed * 24f) * envelope);
    }

    private void Deform(float height)
    {
        Vector3 scale = restScale;
        scale.y *= height;
        transform.localScale = scale;
        transform.localPosition = restPosition + transform.localRotation * Vector3.Scale(anchor, restScale - scale);
    }
}
