using UnityEngine;

[DefaultExecutionOrder(20)]
[RequireComponent(typeof(AudioSource), typeof(ParticleSystem))]
public sealed class TrainingObstacleFeedback : MonoBehaviour
{
    [SerializeField] private OscillateProp motion;
    [SerializeField] private AudioClip warningSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField] private bool warnOnRise;
    [SerializeField] private Color warningColor = new Color(1f, 0.56f, 0.16f);

    private AudioSource speaker;
    private ParticleSystem sparks;
    private float previousTravel;

    private void Awake()
    {
        speaker = GetComponent<AudioSource>();
        sparks = GetComponent<ParticleSystem>();
    }

    private void Update()
    {
        if (motion == null || CourseHud.SuppressesGameplay) return;
        float travel = warnOnRise ? motion.TravelAmount : Mathf.Abs(motion.TravelAmount);
        float threshold = warnOnRise ? 0.035f : 0.87f;
        if (previousTravel < threshold && travel >= threshold) PlayWarning();
        previousTravel = travel;
    }

    public void PlayWarning()
    {
        speaker.pitch = warnOnRise ? 1.3f : 0.91f;
        if (warningSound != null) speaker.PlayOneShot(warningSound, warnOnRise ? 0.43f : 0.34f);
        Emit(5, warningColor, 0.35f);
    }

    public void PlayDrop()
    {
        speaker.pitch = 0.83f;
        if (impactSound != null) speaker.PlayOneShot(impactSound, 0.52f);
        Emit(12, new Color(0.84f, 0.72f, 0.56f), 0.54f);
    }

    private void Emit(int count, Color color, float lifetime)
    {
        if (!sparks.isPlaying) sparks.Play();
        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Random.insideUnitCircle;
            var particle = new ParticleSystem.EmitParams
            {
                position = transform.position + new Vector3(direction.x * 0.23f, 0.08f, direction.y * 0.23f),
                velocity = new Vector3(direction.x * 1.6f, Random.Range(0.5f, 1.65f), direction.y * 1.6f),
                startColor = color,
                startLifetime = lifetime,
                startSize = Random.Range(0.045f, 0.11f)
            };
            sparks.Emit(particle, 1);
        }
    }
}
