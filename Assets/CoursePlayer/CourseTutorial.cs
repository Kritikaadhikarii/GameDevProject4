using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class CourseTutorial : MonoBehaviour
{
    [SerializeField] private CoursePlayerController player;
    [SerializeField] private Camera view;
    [SerializeField] private CourseRewardSafe practiceSafe;
    [SerializeField] private CrumblePlatform practiceStrip;
    [SerializeField] private Collider sweeper;
    private int step;
    private Quaternion entryView;
    private bool startedCharge;

    public bool HasCheckpoint => step >= 2;

    public string Instruction => step switch
    {
        0 => "1/9   Move along the dock   |   WASD / Left stick",
        1 => "2/9   Look around   |   Right mouse drag / Right stick",
        2 => "3/9   Jump the gap   |   Space / A   (press twice for a double jump)",
        3 => "4/9   Open the practice safe   |   E / Top face button",
        4 => "5/9   Jump off the shaking strip and avoid the sweeper",
        5 => "6/9   Sprint   |   Hold Shift / Click left stick while moving",
        6 => "7/9   Guard   |   Stand still and hold F / Left shoulder",
        7 => "8/9   Attack   |   J / Left click / Left face button",
        8 => "9/9   Charge and release   |   Hold Q / Right shoulder",
        _ => "Training complete   |   E / Top face button to start the course"
    };

    private void Start()
    {
        player.RegisterExpansionContacts(new[] { sweeper }, new[] { practiceStrip.GetComponent<Collider>() });
    }

    public void ResetTraining()
    {
        step = 0;
        startedCharge = false;
        practiceSafe.ResetReward();
        practiceStrip.Restore();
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
                Checkpoint(7f);
                step++;
                break;
            case 2 when position.z >= 15.5f && position.y >= 1.8f && position.y <= 2.7f:
                Checkpoint(16f);
                step++;
                break;
            case 3 when interact && Vector3.Distance(position, practiceSafe.transform.position) < 2.6f:
                practiceSafe.Open();
                Checkpoint(20f);
                step++;
                break;
            case 4 when position.z >= 36f && position.y >= 1.8f && position.y <= 3f:
                Checkpoint(36f);
                step++;
                break;
            case 5 when player.IsSprinting:
            case 6 when player.IsGuarding:
            case 7 when player.IsAttacking:
                step++;
                break;
            case 8:
                startedCharge |= player.IsCharging;
                if (startedCharge && player.IsAttacking) step++;
                break;
            case 9 when interact:
                SceneManager.LoadScene("SampleScene");
                break;
        }
    }

    private void Checkpoint(float z)
    {
        player.SetCourseCheckpoint(new Vector3(0f, 2.12f, z), Quaternion.identity, false);
    }
}
