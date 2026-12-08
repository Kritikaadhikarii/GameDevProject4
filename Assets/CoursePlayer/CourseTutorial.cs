using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class CourseTutorial : MonoBehaviour
{
    [SerializeField] private CoursePlayerController player;
    [SerializeField] private Camera view;
    [SerializeField] private CourseRewardSafe practiceSafe;
    [SerializeField] private CrumblePlatform[] practiceStrips;
    [SerializeField] private Collider[] lethalProps;
    [SerializeField] private Collider springSurface;
    private int step;
    private Quaternion entryView;
    private bool startedCharge;

    public bool HasCheckpoint => step >= 2;

    public string Instruction => step switch
    {
        0 => "Move along the dock  |  WASD / Left stick",
        1 => "Look around  |  Right mouse drag / Right stick",
        2 => "Jump to the next dock  |  Press Space / A twice",
        3 => "Practice safe  |  Approach and press E / Top face button",
        4 => "Falling platform  |  Jump off before it drops",
        5 => "Rotating prop  |  Try stepping onto a wing as it passes",
        6 when player.transform.position.z < 44.5f => "Blades  |  Wait until the blade lifts before passing",
        6 when player.transform.position.z < 48.5f => "Spike plate  |  Step off before the spikes rise",
        6 when player.transform.position.z < 53f => "Moving block  |  Pass through the opening",
        6 when player.transform.position.z < 58f => "Spring  |  Land on top to bounce",
        6 => "Solid props  |  Weave around the blocks",
        7 => "Moving props  |  Pass when the path opens",
        8 => "Spiked prop  |  Watch the spike cycle, then go around",
        9 => "Sprint  |  Hold Shift / Click left stick while moving",
        10 => "Guard  |  Stand still and hold F / Left shoulder",
        11 => "Attack  |  J / Left click / Left face button",
        12 => "Charge and release  |  Hold Q / Right shoulder",
        _ => "Reach the exit arch  |  E / Top face button to enter"
    };

    private void Start()
    {
        var surfaces = System.Array.ConvertAll(practiceStrips, strip => strip.GetComponent<Collider>());
        player.RegisterExpansionContacts(lethalProps ?? System.Array.Empty<Collider>(), surfaces);
        if (springSurface != null) player.RegisterExpansionContacts(System.Array.Empty<Collider>(), new[] { springSurface });
    }

    public void ResetTraining()
    {
        step = 0;
        startedCharge = false;
        practiceSafe.ResetReward();
        foreach (var strip in practiceStrips) strip.Restore();
    }

    private void Update()
    {
        if (CourseHud.SuppressesGameplay || player.IsRespawning) return;
        Vector3 position = player.transform.position;
        bool interact = Keyboard.current?.eKey.wasPressedThisFrame == true ||
                        Gamepad.current?.buttonNorth.wasPressedThisFrame == true;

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
            case 3 when interact && Vector3.Distance(position, practiceSafe.transform.position) < 2.6f:
                practiceSafe.Open();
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
            case 13 when interact && Reached(position, 114f):
                SceneManager.LoadScene("SampleScene");
                break;
        }
    }

    private static bool Reached(Vector3 position, float z) =>
        position.z >= z && Mathf.Abs(position.x) < 3.75f && position.y >= 1.85f && position.y <= 2.8f;

    private void Advance(float checkpoint)
    {
        player.SetCourseCheckpoint(new Vector3(0f, 2.12f, checkpoint), Quaternion.identity, false);
        step++;
    }
}
