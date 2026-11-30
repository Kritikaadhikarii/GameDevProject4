using UnityEngine;

[DisallowMultipleComponent]
public sealed class RotateProp : MonoBehaviour
{
    [SerializeField] private Vector3 localAxis = Vector3.up;
    [SerializeField] private float degreesPerSecond = 60f;

    public void Configure(float speed) => degreesPerSecond = speed;

    private void Update()
    {
        transform.Rotate(localAxis.normalized, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
