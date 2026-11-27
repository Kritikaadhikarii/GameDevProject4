using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class CourseFeedback : MonoBehaviour
{
    public enum Cue { Jump, Land, Spring, Hit, Fall, Return }

    [SerializeField] private Material particleMaterial;
    [SerializeField] private AudioClip[] sounds;

    private ParticleSystem particles;
    private AudioSource speaker;

    private void Awake()
    {
        speaker = GetComponent<AudioSource>();
        var emitter = new GameObject("Player Feedback Particles");
        emitter.transform.SetParent(transform, false);
        particles = emitter.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = 144;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.42f;
        var emission = particles.emission;
        emission.enabled = false;
        var lifetime = particles.colorOverLifetime;
        lifetime.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0.78f, 0.44f), new GradientAlphaKey(0f, 1f) });
        lifetime.color = fade;
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
        particles.Play();
    }

    public void Play(Cue cue)
    {
        speaker.pitch = Random.Range(0.95f, 1.05f);
        speaker.PlayOneShot(sounds[(int)cue]);
        Vector3 center = transform.position + Vector3.up * (cue is Cue.Hit or Cue.Fall ? 0.75f : 0.12f);
        switch (cue)
        {
            case Cue.Jump: Burst(center, new Color32(216, 236, 228, 255), 6, 0.12f, 1.4f, 0.35f); break;
            case Cue.Land: Burst(center, new Color32(242, 211, 168, 255), 8, 0.14f, 1.8f, 0.38f); break;
            case Cue.Spring: Burst(center, new Color32(81, 255, 208, 255), 18, 0.18f, 3.8f, 0.64f); break;
            case Cue.Hit: Burst(center, new Color32(255, 191, 88, 255), 11, 0.16f, 2.8f, 0.43f); break;
            case Cue.Fall: Burst(center, new Color32(255, 109, 81, 255), 17, 0.19f, 2.6f, 0.52f); break;
            case Cue.Return: Burst(center, new Color32(113, 242, 255, 255), 18, 0.16f, 2.3f, 0.65f); break;
        }
    }

    private void Burst(Vector3 center, Color color, int count, float size, float speed, float life)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 planar = Random.insideUnitCircle;
            var direction = new Vector3(planar.x, Random.Range(0.23f, 0.95f), planar.y).normalized;
            var particle = new ParticleSystem.EmitParams
            {
                position = center + new Vector3(planar.x, 0f, planar.y) * 0.24f,
                velocity = direction * Random.Range(speed * 0.45f, speed),
                startColor = color,
                startSize = Random.Range(size * 0.5f, size),
                startLifetime = Random.Range(life * 0.72f, life),
                rotation = Random.Range(0f, 90f)
            };
            particles.Emit(particle, 1);
        }
    }
}
