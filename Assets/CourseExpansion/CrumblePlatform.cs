using UnityEngine;

[DisallowMultipleComponent]
public sealed class CrumblePlatform : MonoBehaviour
{
    private enum State { Ready, Warning, Dropping, Recovering }

    [SerializeField, Min(0.15f)] private float delay = 0.95f;
    [SerializeField] private Collider surface;
    [SerializeField] private Transform artwork;
    private Vector3 rest;
    private Vector3 artRest;
    private State state;
    private float elapsed;
    private float fallSpeed;
    private TrainingObstacleFeedback feedback;

    public bool HasDropped => state is State.Dropping or State.Recovering;

    public void Configure(Collider floor, Transform visual, float holdTime)
    {
        surface = floor;
        artwork = visual;
        delay = holdTime;
        CaptureRestPose();
    }

    private void Start()
    {
        feedback = GetComponentInChildren<TrainingObstacleFeedback>();
        if (surface == null) surface = GetComponent<Collider>();
        if (artwork == null && transform.childCount > 0) artwork = transform.GetChild(0);
        if (artwork != null) CaptureRestPose();
    }

    private void CaptureRestPose()
    {
        rest = transform.localPosition;
        artRest = artwork.localPosition;
    }

    public void Arm()
    {
        if (state != State.Ready) return;
        state = State.Warning;
        feedback?.PlayWarning();
        elapsed = 0f;
    }

    public void Restore()
    {
        if (surface == null) return;
        state = State.Ready;
        elapsed = fallSpeed = 0f;
        transform.localPosition = rest;
        artwork.localPosition = artRest;
        surface.enabled = true;
    }

    private void Update()
    {
        if (state == State.Ready) return;
        elapsed += Time.deltaTime;

        switch (state)
        {
            case State.Warning:
                float shake = 0.045f * Mathf.Clamp01(elapsed / delay);
                artwork.localPosition = artRest + Vector3.right * (Mathf.Sin(elapsed * 65f) * shake);
                if (elapsed < delay) break;
                artwork.localPosition = artRest;
                state = State.Dropping;
                feedback?.PlayDrop();
                elapsed = 0f;
                break;
            case State.Dropping:
                fallSpeed += 18f * Time.deltaTime;
                transform.localPosition += Vector3.down * (fallSpeed * Time.deltaTime);
                if (elapsed < 1.32f) break;
                surface.enabled = false;
                state = State.Recovering;
                elapsed = 0f;
                break;
            case State.Recovering:
                if (elapsed >= 1.6f) Restore();
                break;
        }
    }
}
