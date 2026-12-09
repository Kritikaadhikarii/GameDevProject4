using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class CourseTutorial : MonoBehaviour
{
    [SerializeField] private CoursePlayerController player;
    [SerializeField] private Camera view;
    [SerializeField] private CourseRewardSafe practiceSafe;
    [SerializeField] private CourseRewardSafe exitSafe;
    [SerializeField] private CourseHud hud;
    [SerializeField] private CrumblePlatform[] practiceStrips;
    [SerializeField] private Collider[] lethalProps;
    [SerializeField] private Transform nonlethalRotatingProp;
    [SerializeField] private Collider springSurface;
    [SerializeField] private Text lessonHeading;
    [SerializeField] private AudioSource completionSound;
    private int displayedStep = -1;
    private float headingAge;
    private int step;
    private const int HitsToOpen = 3;
    private int exitSafeHits;
    private int practiceSafeHits;
    private Quaternion entryView;
    private bool startedCharge;
    private float practiceSafeCalloutUntil;

    public bool HasCheckpoint => step >= 2;
    public bool Complete => step >= 14;

    public string Instruction => !Complete && NearSafe(exitSafe)
        ? SafePrompt("exit safe", exitSafeHits)
        : !Complete && NearSafe(practiceSafe) && !practiceSafe.IsOpen
            ? SafePrompt("practice safe", practiceSafeHits)
            : LessonInstruction;

    private static string SafePrompt(string name, int hits) =>
        $"Hit the {name}  |  J / Left click / Left face button  ({hits}/{HitsToOpen})";

    private string LessonInstruction => step == 4 && Time.unscaledTime < practiceSafeCalloutUntil
        ? "Practice safe opened! Keep going to reach the final exit safe."
        : step switch
    {
        0 => "Move along the dock  |  WASD / Left stick",
        1 => "Look around  |  Right mouse drag / Right stick",
        2 => "Jump to the next dock  |  Press Space / A twice",
        3 => SafePrompt("practice safe", practiceSafeHits),
        4 => "Falling platform  |  Jump off before it drops",
        5 => "Rotating prop  |  Watch the wings as they turn",
        6 when player.transform.position.z < 44.5f => "Blades  |  Wait until the blade lifts before passing",
        6 when player.transform.position.z < 48.5f => "Spike plate  |  Stay clear and cross when it retracts",
        6 when player.transform.position.z < 53f => "Moving block  |  Pass through the opening",
        6 when player.transform.position.z < 58f => "Spring  |  Land on top to bounce",
        6 => "Solid props  |  Weave around the blocks",
        7 => "Moving props  |  Pass when the path opens",
        8 => "Spiked prop  |  Watch the spike cycle, then go around",
        9 => "Sprint  |  Hold Shift / Click left stick while moving",
        10 => "Guard  |  Stand still and hold F / Left shoulder",
        11 => "Attack  |  J / Left click / Left face button",
        12 => "Charge and release  |  Hold Q / Right shoulder",
        13 => "Walk to the blue safe by the exit arch",
        _ => "Training complete"
    };

    private void Start()
    {
        var surfaces = System.Array.ConvertAll(practiceStrips, strip => strip.GetComponent<Collider>());
        var hazards = new HashSet<Collider>(lethalProps ?? System.Array.Empty<Collider>());
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var mover in root.GetComponentsInChildren<OscillateProp>(true))
                hazards.UnionWith(mover.GetComponentsInChildren<Collider>(true));
            foreach (var mover in root.GetComponentsInChildren<RotateProp>(true))
                hazards.UnionWith(mover.GetComponentsInChildren<Collider>(true));
        }

        if (nonlethalRotatingProp != null)
            hazards.ExceptWith(nonlethalRotatingProp.GetComponentsInChildren<Collider>(true));

        player.RegisterExpansionContacts(hazards, surfaces);
        if (springSurface != null) player.RegisterExpansionContacts(System.Array.Empty<Collider>(), new[] { springSurface });
    }

    public void ResetTraining()
    {
        step = 0;
        practiceSafeCalloutUntil = 0f;
        exitSafeHits = 0;
        practiceSafeHits = 0;
        startedCharge = false;
        practiceSafe?.ResetReward();
        exitSafe?.ResetReward();
        foreach (var strip in practiceStrips) strip.Restore();
    }

    private void Update()
    {
        if (CourseHud.SuppressesGameplay || player.IsRespawning) return;

        if (Complete)
        {
            if (exitSafe.RevealFinished) FinishTutorial();
            return;
        }

        Vector3 position = player.transform.position;

        switch (step)
        {
            case 0 when position.z >= 4f:
                entryView = view.transform.rotation;
                step++;
                break;
            case 1 when Quaternion.Angle(entryView, view.transform.rotation) >= 14f:
                Advance(7f);
                break;
            case 2 when Reached(position, 15.5f):
                Advance(16f);
                break;
            case 3 when practiceSafe == null || practiceSafe.IsOpen:
                if (practiceSafe != null) practiceSafeCalloutUntil = Time.unscaledTime + 5f;
                Advance(20f);
                break;
            case 4 when Reached(position, 30.15f):
                Advance(30.2f);
                break;
            case 5 when Reached(position, 36.5f):
                Advance(37f);
                break;
            case 6 when Reached(position, 65f):
                Advance(65f);
                break;
            case 7 when Reached(position, 87f):
                Advance(87f);
                break;
            case 8 when Reached(position, 101f):
                Advance(101f);
                break;
            case 9 when player.IsSprinting && position.z >= 108f:
            case 10 when player.IsGuarding:
            case 11 when player.IsAttacking:
                step++;
                break;
            case 12:
                startedCharge |= player.IsCharging;
                if (startedCharge && player.IsAttacking) step++;
                break;
        }
    }

    private void FinishTutorial()
    {
        if (step >= 15) return;
        step = 15;
        if (completionSound != null)
        {
            completionSound.ignoreListenerPause = true;
            completionSound.Play();
        }
        hud.ShowTutorialWin();
    }

    private bool NearSafe(CourseRewardSafe safe)
    {
        if (safe == null) return false;
        Vector3 offset = safe.transform.position - player.transform.position;
        return Mathf.Abs(offset.y) <= 1.5f && offset.x * offset.x + offset.z * offset.z <= 2.8f * 2.8f;
    }

    public bool TryHitTutorialSafe()
    {
        if (Complete || player.IsRespawning) return false;
        if (NearSafe(exitSafe))
        {
            if (Strike(exitSafe, ref exitSafeHits)) step = 14;
            return true;
        }
        if (NearSafe(practiceSafe) && !practiceSafe.IsOpen)
        {
            Strike(practiceSafe, ref practiceSafeHits);
            return true;
        }
        return false;
    }

    private static bool Strike(CourseRewardSafe safe, ref int hits)
    {
        hits++;
        if (hits < HitsToOpen)
        {
            safe.PlayStrikeFeedback(hits);
            return false;
        }

        safe.Open();
        return true;
    }

    private void LateUpdate()
    {
        if (lessonHeading == null || CourseHud.SuppressesGameplay) return;
        if (displayedStep != step)
        {
            displayedStep = step;
            lessonHeading.text = step < 13 ? $"TRAINING DOCKS  /  LESSON {step + 1:00}" : step == 13 ? "EXIT SAFE" : "TRAINING COMPLETE";
            headingAge = 0f;
        }
        headingAge += Time.deltaTime;
        float pulse = 1f - Mathf.Clamp01(headingAge / 0.24f);
        lessonHeading.rectTransform.localScale = Vector3.one * (1f + 0.065f * pulse * pulse);
    }

    private static bool Reached(Vector3 position, float z) =>
        position.z >= z && Mathf.Abs(position.x) < 3.75f && position.y >= 1.85f && position.y <= 2.8f;

    private void Advance(float checkpoint)
    {
        player.SetCourseCheckpoint(new Vector3(0f, 2.12f, checkpoint), Quaternion.identity, false);
        step++;
    }
}
