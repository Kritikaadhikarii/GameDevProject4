using UnityEngine;

[DisallowMultipleComponent]
public sealed class OscillateProp : MonoBehaviour
{
    [SerializeField] private Vector3 offsetInParentSpace;
    [SerializeField] private Vector3 localSwingDegrees;
    [SerializeField, Min(0.1f)] private float periodSeconds = 3f;
    [SerializeField] private bool startAtEndpoint;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private float elapsed;
    public float TravelAmount { get; private set; }

    public void Configure(Vector3 offset, float period, bool fromEndpoint)
    {
        offsetInParentSpace = offset;
        periodSeconds = period;
        startAtEndpoint = fromEndpoint;
    }

    private void OnEnable()
    {
        startPosition = transform.localPosition;
        startRotation = transform.localRotation;
        elapsed = 0f;
        TravelAmount = 0f;
    }

    private void Update()
    {
        elapsed = Mathf.Repeat(elapsed + Time.deltaTime, Mathf.Max(0.1f, periodSeconds));
        float angle = elapsed / Mathf.Max(0.1f, periodSeconds) * 2f * Mathf.PI;
        float amount = startAtEndpoint ? (1f - Mathf.Cos(angle)) * 0.5f : Mathf.Sin(angle);

        TravelAmount = amount;
        transform.localPosition = startPosition + offsetInParentSpace * amount;
        if (localSwingDegrees != Vector3.zero)
            transform.localRotation = startRotation * Quaternion.Euler(localSwingDegrees * amount);
    }

    private void OnDisable()
    {
        transform.localPosition = startPosition;
        if (localSwingDegrees != Vector3.zero)
            transform.localRotation = startRotation;
    }
}
