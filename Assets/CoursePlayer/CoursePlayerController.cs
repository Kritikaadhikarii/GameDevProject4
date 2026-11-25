using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(CharacterController))]
public sealed class CoursePlayerController : MonoBehaviour
{
    public enum Pose
    {
        Idle, BattleIdle, Walk, Run, Sprint, Back, Left, Right,
        JumpStart, JumpAir, DoubleJump, SpinJump, Land,
        Attack1, Attack2, Attack3, Attack4, ChargeStart, ChargeSpin,
        Guard, GuardHit, Hit, Dizzy, Die, Down, GetUp, Victory, LevelUp
    }

    [SerializeField] private Animator animator;
    [SerializeField] private Camera view;
    [SerializeField] private AnimationClip[] clips;
    [SerializeField] private Collider[] hazards;

    private readonly Collider[] nearby = new Collider[32];
    private readonly RaycastHit[] cameraHits = new RaycastHit[16];
    private CharacterController motor;
    private Vector3 spawn;
    private Quaternion spawnFacing;
    private Vector3 cameraVelocity;
    private Vector3 carriedPoint;
    private Transform surface;
    private Pose current = (Pose)(-1);
    private Pose? action;
    private float actionTime;
    private float verticalSpeed;
    private float immunity;
    private float battle;
    private float pitch = 36f;
    private float yaw = 90f;
    private int jumps;
    private int attackStep;
    private int consecutiveHits;
    private bool queuedAttack;
    private bool wasGrounded;
    private bool wasCharging;
    private bool resetting;

    public void Configure(Animator character, Camera camera, AnimationClip[] animationClips, Collider[] courseHazards)
    {
        animator = character;
        view = camera;
        clips = animationClips;
        hazards = courseHazards;
    }

    private void Awake()
    {
        motor = GetComponent<CharacterController>();
        spawn = transform.position;
        spawnFacing = transform.rotation;
        yaw = spawnFacing.eulerAngles.y;
        PlaceCamera(true);
    }

    private void Update()
    {
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;
        float dt = Time.deltaTime;

        if (keys?.rKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true)
        {
            Respawn();
            return;
        }

        if (mouse?.rightButton.isPressed == true)
        {
            Vector2 look = mouse.delta.ReadValue();
            yaw += look.x * 0.15f;
            pitch -= look.y * 0.12f;
        }
        if (pad != null)
        {
            Vector2 look = pad.rightStick.ReadValue();
            yaw += look.x * 130f * dt;
            pitch -= look.y * 100f * dt;
        }
        pitch = Mathf.Clamp(pitch, 8f, 65f);

        Vector2 input = pad?.leftStick.ReadValue() ?? Vector2.zero;
        if (keys != null)
        {
            input.x += Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed);
            input.y += Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed);
        }
        input = Vector2.ClampMagnitude(input, 1f);

        bool sprint = keys?.leftShiftKey.isPressed == true || pad?.leftStickButton.isPressed == true;
        bool walk = keys?.leftCtrlKey.isPressed == true;
        bool jump = keys?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;
        bool guard = keys?.fKey.isPressed == true || pad?.leftShoulder.isPressed == true;
        bool attack = keys?.jKey.wasPressedThisFrame == true || mouse?.leftButton.wasPressedThisFrame == true ||
                      pad?.buttonWest.wasPressedThisFrame == true;
        bool charge = keys?.qKey.isPressed == true || pad?.rightShoulder.isPressed == true;

        Physics.SyncTransforms();
        immunity = Mathf.Max(0f, immunity - dt);
        battle = Mathf.Max(0f, battle - dt);
        actionTime -= dt;

        if (resetting)
        {
            if (actionTime <= 0f)
            {
                if (action == Pose.Die) StartAction(Pose.Down, 0.18f);
                else Respawn();
            }
            return;
        }
        if (transform.position.y < -1.5f)
        {
            resetting = true;
            StartAction(Pose.Die, 0.65f);
            return;
        }

        if (surface != null)
            motor.Move(surface.TransformPoint(carriedPoint) - transform.position);

        bool grounded = wasGrounded;
        if (grounded)
        {
            if (verticalSpeed < 0f) verticalSpeed = -2f;
            jumps = 0;
        }

        if (actionTime <= 0f)
        {
            if (action == Pose.ChargeStart && charge) StartAction(Pose.ChargeSpin, 0.2f);
            else if (action == Pose.ChargeSpin && charge) actionTime = 0.2f;
            else if (queuedAttack && grounded) Attack();
            else action = null;
        }

        if (attack && grounded && !guard)
        {
            if (action is Pose.Attack1 or Pose.Attack2 or Pose.Attack3) queuedAttack = true;
            else if (action == null) { attackStep = 0; Attack(); }
        }
        if (charge && !wasCharging && grounded && action == null)
            StartAction(Pose.ChargeStart);
        if (!charge && wasCharging && action is Pose.ChargeSpin or Pose.ChargeStart)
            StartAction(Pose.Attack4);
        wasCharging = charge;
        if (grounded && action == null)
        {
            if (keys?.vKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) StartAction(Pose.Victory);
            if (keys?.lKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) StartAction(Pose.LevelUp);
        }

        if (jump && (grounded || jumps < 2) && action is not (Pose.Hit or Pose.Dizzy or Pose.GetUp))
        {
            queuedAttack = false;
            verticalSpeed = grounded ? 9.5f : 8.7f;
            jumps = grounded ? 1 : 2;
            grounded = false;
            surface = null;
            StartAction(jumps == 1 ? Pose.JumpStart : (sprint ? Pose.SpinJump : Pose.DoubleJump), 0.28f);
        }

        Quaternion viewHeading = Quaternion.Euler(0f, yaw, 0f);
        Vector3 heading = viewHeading * new Vector3(input.x, 0f, input.y);
        Vector3 facing = guard ? viewHeading * Vector3.forward : heading;
        if (facing.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), 950f * dt);

        float moveSpeed = guard || walk ? 3.1f : sprint ? 10.2f : 6.5f;
        if (action is Pose.ChargeStart or Pose.ChargeSpin or Pose.Hit or Pose.GuardHit or Pose.Dizzy or Pose.GetUp)
            moveSpeed *= 0.25f;
        verticalSpeed = Mathf.Max(verticalSpeed - 22f * dt, -20f);
        var flags = motor.Move((heading * moveSpeed + Vector3.up * verticalSpeed) * dt);
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

        bool landed = verticalSpeed <= 0f && (flags & CollisionFlags.Below) != 0;
        if (!grounded && landed && action is not (Pose.Hit or Pose.GuardHit or Pose.Dizzy))
            StartAction(Pose.Land, 0.18f);
        wasGrounded = landed;
        surface = null;
        if (landed && Physics.Raycast(transform.position + Vector3.up * 0.35f, Vector3.down,
                out var floor, 0.75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            floor.collider != motor)
        {
            surface = floor.transform;
            carriedPoint = surface.InverseTransformPoint(transform.position);
        }

        if (immunity <= 0f && TouchingHazard())
        {
            immunity = 1.15f;
            queuedAttack = false;
            if (guard) StartAction(Pose.GuardHit, 0.35f);
            else
            {
                consecutiveHits++;
                if (consecutiveHits % 3 == 0) StartAction(Pose.Dizzy, 0.65f);
                else StartAction(Pose.Hit, 0.35f);
            }
        }

        Pose locomotion = Pose.Idle;
        if (!landed) locomotion = Pose.JumpAir;
        else if (guard)
        {
            if (input.sqrMagnitude < 0.04f) locomotion = Pose.Guard;
            else if (Mathf.Abs(input.x) > Mathf.Abs(input.y)) locomotion = input.x < 0f ? Pose.Left : Pose.Right;
            else locomotion = input.y < 0f ? Pose.Back : Pose.Walk;
        }
        else if (input.sqrMagnitude > 0.04f) locomotion = sprint ? Pose.Sprint : walk ? Pose.Walk : Pose.Run;
        else if (battle > 0f) locomotion = Pose.BattleIdle;
        Play(action ?? locomotion, false);
    }

    private void LateUpdate() => PlaceCamera(false);

    private void PlaceCamera(bool immediate)
    {
        Vector3 focus = transform.position + Vector3.up * 1.05f;
        Vector3 offset = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back * 6.4f;

        int hitCount = Physics.SphereCastNonAlloc(focus, 0.22f, offset.normalized, cameraHits, offset.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float distance = offset.magnitude;
        for (int i = 0; i < hitCount; i++)
        {
            var hit = cameraHits[i];
            if (hit.collider != motor && hit.distance > 0.1f)
                distance = Mathf.Min(distance, Mathf.Max(0.7f, hit.distance - 0.2f));
        }
        Vector3 target = focus + offset.normalized * distance;
        view.transform.position = immediate ? target : Vector3.SmoothDamp(view.transform.position, target, ref cameraVelocity, 0.12f);
        view.transform.rotation = Quaternion.LookRotation(focus - view.transform.position, Vector3.up);
    }

    private bool TouchingHazard()
    {
        Vector3 foot = transform.position + Vector3.up * (motor.radius + 0.08f);
        Vector3 head = transform.position + Vector3.up * (motor.height - motor.radius - 0.04f);
        int count = Physics.OverlapCapsuleNonAlloc(foot, head, motor.radius * 0.88f, nearby,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            var hit = nearby[i];
            if (!hit.isTrigger) continue;
            foreach (var hazard in hazards)
                if (hit == hazard) return true;
        }
        return false;
    }

    private void Attack()
    {
        queuedAttack = false;
        battle = 4f;
        attackStep = attackStep % 4 + 1;
        StartAction((Pose)((int)Pose.Attack1 + attackStep - 1));
    }

    private void StartAction(Pose pose, float duration = 0f)
    {
        action = pose;
        actionTime = duration > 0f ? duration : Mathf.Max(0.12f, clips[(int)pose].length * 0.92f);
        Play(pose, true);
    }

    private void Play(Pose pose, bool restart)
    {
        if (!restart && current == pose) return;
        current = pose;
        animator.CrossFadeInFixedTime(pose.ToString(), 0.09f, 0, 0f);
    }

    private void Respawn()
    {
        motor.enabled = false;
        transform.SetPositionAndRotation(spawn, spawnFacing);
        motor.enabled = true;
        surface = null;
        jumps = 0;
        verticalSpeed = -2f;
        immunity = 1f;
        battle = 0f;
        consecutiveHits = 0;
        wasGrounded = false;
        resetting = false;
        queuedAttack = false;
        yaw = spawnFacing.eulerAngles.y;
        StartAction(Pose.GetUp, 0.55f);
        cameraVelocity = Vector3.zero;
        PlaceCamera(true);
    }

    private static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
}


