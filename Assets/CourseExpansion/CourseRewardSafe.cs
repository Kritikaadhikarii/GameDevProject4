using UnityEngine;

public sealed class CourseRewardSafe : MonoBehaviour
{
    public const int FinishMilestone = 5;
    private const float RevealDuration = 1.65f;

    [SerializeField] private int milestone;
    [SerializeField] private Transform hinge;
    [SerializeField] private Transform dial;
    [SerializeField] private float swingAngle;
    [SerializeField] private Transform[] treasure;
    [SerializeField] private Light glow;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip latch;
    [SerializeField] private AudioClip reveal;

    private Quaternion dialRest;
    private Vector3[] treasureScales;
    private float elapsed;
    private bool opened;
    private bool playedReveal;

    public int Milestone => milestone;
    public bool IsOpen => opened;
    public bool RevealFinished => opened && elapsed >= RevealDuration;

    private void Awake()
    {
        if (dial != null) dialRest = dial.localRotation;
        treasureScales = new Vector3[treasure.Length];
        for (int i = 0; i < treasure.Length; i++) treasureScales[i] = treasure[i].localScale;
        ResetReward();
    }

    public void PlayStrikeFeedback(int hit)
    {
        if (opened || latch == null) return;
        audioSource.PlayOneShot(latch, 0.24f + hit * 0.11f);
    }

    public void Open()
    {
        if (opened) return;
        opened = true;
        audioSource.PlayOneShot(latch, 0.55f);
    }

    public void ResetReward()
    {
        elapsed = 0f;
        opened = playedReveal = false;
        hinge.localRotation = Quaternion.identity;
        if (dial != null) dial.localRotation = dialRest;
        foreach (var piece in treasure) piece.gameObject.SetActive(false);
        glow.enabled = false;
        audioSource.Stop();
    }

    private void Update()
    {
        if (!opened || elapsed >= RevealDuration) return;
        elapsed += Time.deltaTime;
        if (dial != null)
        {
            float turn = Mathf.SmoothStep(0f, 360f, elapsed / 0.28f);
            dial.localRotation = dialRest * Quaternion.AngleAxis(turn, Vector3.forward);
        }
        float opening = Mathf.SmoothStep(0f, 1f, (elapsed - 0.20f) / 0.54f);
        hinge.localRotation = Quaternion.AngleAxis(swingAngle * opening, Vector3.up);
        if (elapsed < 0.48f) return;
        if (!playedReveal)
        {
            playedReveal = true;
            audioSource.PlayOneShot(reveal, 0.65f);
        }

        float progress = Mathf.Clamp01((elapsed - 0.48f) / 1.07f);
        glow.enabled = progress < 1f;
        glow.intensity = Mathf.Sin(progress * Mathf.PI) * 2.3f;
        for (int i = 0; i < treasure.Length; i++)
        {
            Transform piece = treasure[i];
            float t = Mathf.Clamp01((progress - i * 0.07f) / (0.76f + i * 0.04f));
            float angle = i * 2.39996f;
            piece.gameObject.SetActive(progress < 1f && t > 0f);
            piece.localPosition = new Vector3(Mathf.Cos(angle) * t * 0.8f, 1.08f + Mathf.Sin(t * Mathf.PI) * (0.7f + i * 0.1f), Mathf.Sin(angle) * t * 0.65f);
            piece.localRotation = Quaternion.Euler(22f + t * 200f, i * 71f + t * 410f, t * 105f);
            piece.localScale = treasureScales[i] * Mathf.Clamp01(Mathf.Min(t * 8f, (1f - t) * 6f));
        }
    }
}
