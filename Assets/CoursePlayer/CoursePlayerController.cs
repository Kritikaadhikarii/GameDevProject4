using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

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
    [SerializeField] private Collider hitReactionObstacle;
    [SerializeField] private Collider[] rideablePlatforms;

    private readonly Collider[] nearby = new Collider[128];
    private HashSet<Collider> lethalColliders;
    private HashSet<Collider> rideableColliders;
    private Transform platform;
    private Transform landingPlatform;
    private Vector3 platformAnchor;
    private Vector3 previousAnchorPosition;
    private readonly RaycastHit[] cameraHits = new RaycastHit[16];
    private CharacterController motor;
    private CourseFeedback feedback;
    private Vector3 spawn;
    private Quaternion spawnFacing;
    private Vector3 checkpoint;
    private Quaternion checkpointFacing;
    private CourseExpansion expansion;
    [SerializeField] private CourseTutorial tutorial;
    private const float DefaultPitch = 36f;
    private const float DefaultDistance = 6.4f;
    private const float OrbitSmoothTime = 0.085f;
    private Vector3 cameraFocus;
    private Vector3 focusVelocity;
    private float yawVelocity;
    private float pitchVelocity;
    private float zoomVelocity;
    private float clearanceVelocity;
    private Pose current = (Pose)(-1);
    private Pose? action;
    private float actionTime;
    private const string GrowthPivotName = "Character Growth";
    private Transform growthPivot;
    private float movementMultiplier = 1f;
    private float jumpMultiplier = 1f;
    private float speedBoostUntil;
    private float hazardGraceUntil;
    [SerializeField] private CourseRouteRewards routeRewards;
    private float verticalSpeed;
    private readonly List<SpringLaunchPad> springPads = new List<SpringLaunchPad>();
    private float battle;
    private float pitch = DefaultPitch;
    private float yaw;
    private float targetPitch = DefaultPitch;
    private float targetYaw;
    private float targetDistance = DefaultDistance;
    private float zoomDistance = DefaultDistance;
    private float cameraDistance = DefaultDistance;
    private int jumps;
    private int attackStep;
    private bool queuedAttack;
    private bool wasGrounded;
    private bool wasCharging;
    private bool resetting;
    private bool touchingHitObstacle;
    private bool touchedHitObstacleLastFrame;

    public float CameraSensitivity { get; set; } = 1f;

    public const int DeathLimit = 10;
    public int DeathCount { get; private set; }
    public bool IsRunOver => DeathCount >= DeathLimit;
    public float BodyWidthMultiplier { get; private set; } = 1f;
    public bool HasBonusHealth { get; private set; }
    public bool HasSpeedBoost => Time.time < speedBoostUntil;
    public float MovementMultiplier => movementMultiplier * (HasSpeedBoost ? 1.2f : 1f);
    internal CourseRouteRewards RouteRewards => routeRewards;

    public void GrantBonusHealth() => HasBonusHealth = true;
    public void GrantSpeedBoost() => speedBoostUntil = Time.time + 25f;
    public bool IsRespawning => resetting;
    public bool IsTraining => tutorial != null;
    internal bool IsSprinting => current == Pose.Sprint;
    internal bool IsGuarding => current is Pose.Guard or Pose.Left or Pose.Right or Pose.Back;
    internal bool IsAttacking => action is Pose.Attack1 or Pose.Attack2 or Pose.Attack3 or Pose.Attack4;
    internal bool IsCharging => action == Pose.ChargeSpin;
    public string CourseStatus => tutorial != null ? tutorial.Instruction : expansion != null ? expansion.Status : "";
    public string RewardPrompt => routeRewards?.Prompt ?? expansion?.RewardPrompt;
    public bool IsCourseComplete => tutorial != null ? tutorial.Complete : expansion != null && expansion.Complete;
    public bool HasCourseCheckpoint => tutorial != null ? tutorial.HasCheckpoint : expansion != null && expansion.HasCheckpoint;

    public void AttachExpansion(CourseExpansion course) => expansion = course;

    public void RegisterExpansionContacts(IEnumerable<Collider> lethal, IEnumerable<Collider> rideable)
    {
        lethalColliders.UnionWith(lethal);
        foreach (var surface in rideable)
        {
            if (rideableColliders.Add(surface) && surface != null && surface.TryGetComponent<SpringLaunchPad>(out var pad))
                springPads.Add(pad);
        }
    }

    public void SetCourseCheckpoint(Vector3 position, Quaternion facing, bool travel)
    {
        checkpoint = position;
        checkpointFacing = facing;
        if (travel) Respawn();
        else feedback?.Play(CourseFeedback.Cue.Return);
    }

    public void CelebrateCourseFinish()
    {
        StartAction(Pose.Victory);
        feedback?.Play(CourseFeedback.Cue.Return);
    }

    public void RestartRun()
    {
        DeathCount = 0;
        HasBonusHealth = false;
        hazardGraceUntil = speedBoostUntil = 0f;
        routeRewards?.ResetRun();
        ApplyDeathPenalty();
        expansion?.ResetRoute();
        tutorial?.ResetTraining();
        SetCourseCheckpoint(spawn, spawnFacing, true);
    }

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
        EnsureGrowthPivot();
        feedback = GetComponent<CourseFeedback>();
        CacheCourseColliders();
        spawn = transform.position;
        spawnFacing = transform.rotation;
        checkpoint = spawn;
        checkpointFacing = spawnFacing;
        ResetCamera();
    }

    private void OnEnable()
    {
        if (lethalColliders == null) CacheCourseColliders();
    }

    private void CacheCourseColliders()
    {
        lethalColliders = new HashSet<Collider>(hazards);
        rideableColliders = new HashSet<Collider>(rideablePlatforms ?? System.Array.Empty<Collider>());
        springPads.Clear();
        foreach (var rideable in rideableColliders)
            if (rideable != null && rideable.TryGetComponent<SpringLaunchPad>(out var pad)) springPads.Add(pad);
    }

    private void Update()
    {
        if (CourseHud.SuppressesGameplay || tutorial?.Complete == true) return;

        var keys = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;
        float dt = Time.deltaTime;

        if (!resetting && (keys?.rKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true))
        {
            Respawn();
            return;
        }

        UpdateCameraInput(keys, mouse, pad, dt);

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
        bool mouseAttack = mouse?.leftButton.wasPressedThisFrame == true &&
                           EventSystem.current?.IsPointerOverGameObject() != true;
        bool attack = keys?.jKey.wasPressedThisFrame == true || mouseAttack || pad?.buttonWest.wasPressedThisFrame == true;
        bool charge = keys?.qKey.isPressed == true || pad?.rightShoulder.isPressed == true;

        Physics.SyncTransforms();
        touchingHitObstacle = false;
        battle = Mathf.Max(0f, battle - dt);
        actionTime -= dt;

        if (resetting)
        {
            if (actionTime <= 0f)
            {
                if (action == Pose.Die) StartAction(Pose.Down, 0.18f);
                else if (!IsRunOver) Respawn();
            }
            return;
        }
        if (transform.position.y < -1.5f)
        {
            BeginDeath();
            return;
        }

        if (TouchingHazard() && TakeHazardHit()) return;

        if (platform != null)
        {
            Vector3 anchorPosition = platform.TransformPoint(platformAnchor);
            motor.Move(anchorPosition - previousAnchorPosition);
            if (resetting) return;
        }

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

        if (attack && tutorial?.TryHitTutorialSafe() == true)
        {
            if (!IsAttacking) Attack();
            attack = false;
        }

        if (attack && !guard && routeRewards != null && routeRewards.TryStrikeNearbySafe(out bool struckSafe))
        {
            if (struckSafe)
            {
                queuedAttack = false;
                Attack();
            }
            attack = false;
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

        if (jump && (grounded || jumps < 2) && action != Pose.GetUp)
        {
            queuedAttack = false;
            verticalSpeed = (grounded ? 9.5f : 8.7f) * jumpMultiplier;
            jumps = grounded ? 1 : 2;
            grounded = false;
            StartAction(jumps == 1 ? Pose.JumpStart : (sprint ? Pose.SpinJump : Pose.DoubleJump), 0.28f);
            feedback?.Play(CourseFeedback.Cue.Jump);
        }

        Quaternion viewHeading = Quaternion.Euler(0f, yaw, 0f);
        Vector3 heading = viewHeading * new Vector3(input.x, 0f, input.y);
        Vector3 facing = guard ? viewHeading * Vector3.forward : heading;
        if (facing.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), 950f * dt);

        float moveSpeed = guard || walk ? 3.1f : sprint ? 10.2f : 6.5f;
        if (action is Pose.ChargeStart or Pose.ChargeSpin or Pose.GetUp)
            moveSpeed *= 0.25f;
        verticalSpeed = Mathf.Max(verticalSpeed - 22f * dt, -20f);
        landingPlatform = null;
        var flags = motor.Move((heading * (moveSpeed * MovementMultiplier) + Vector3.up * verticalSpeed) * dt);
        if (resetting) return;
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

        bool landed = verticalSpeed <= 0f && (flags & CollisionFlags.Below) != 0;
        var springPad = landed ? SpringUnderFoot() : null;
        if (springPad != null)
        {
            verticalSpeed = springPad.Launch();
            jumps = 1;
            StartAction(Pose.SpinJump, 0.42f);
            feedback?.Play(CourseFeedback.Cue.Spring);
            landed = false;
        }
        else if (!grounded && landed)
        {
            StartAction(Pose.Land, 0.18f);
            feedback?.Play(CourseFeedback.Cue.Land);
        }
        wasGrounded = landed;
        platform = landed ? landingPlatform : null;
        if (platform != null)
        {
            previousAnchorPosition = transform.position;
            platformAnchor = platform.InverseTransformPoint(previousAnchorPosition);
        }
        if (TouchingHazard() && TakeHazardHit()) return;

        if (touchingHitObstacle && !touchedHitObstacleLastFrame)
        {
            queuedAttack = false;
            StartAction(Pose.Hit);
            feedback?.Play(CourseFeedback.Cue.Hit);
        }
        touchedHitObstacleLastFrame = touchingHitObstacle;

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

    private void UpdateCameraInput(Keyboard keys, Mouse mouse, Gamepad pad, float dt)
    {
        if (mouse != null)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 look = mouse.delta.ReadValue() * CameraSensitivity;
                targetYaw += look.x * 0.19f;
                targetPitch -= look.y * 0.16f;
            }

            float scroll = mouse.scroll.ReadValue().y;
            // The Input System can report normalized steps or traditional wheel units.
            float wheelSteps = Mathf.Abs(scroll) > 10f ? scroll / 120f : scroll;
            targetDistance -= wheelSteps * 0.65f;
        }

        if (pad != null)
        {
            Vector2 look = pad.rightStick.ReadValue() * CameraSensitivity;
            targetYaw += look.x * 135f * dt;
            targetPitch -= look.y * 105f * dt;
            if (pad.dpad.left.wasPressedThisFrame) targetDistance -= 0.65f;
            if (pad.dpad.right.wasPressedThisFrame) targetDistance += 0.65f;
        }

        if (keys != null)
        {
            targetYaw += Axis(keys.rightBracketKey.isPressed, keys.leftBracketKey.isPressed) * 105f * dt * CameraSensitivity;
            targetPitch += Axis(keys.pageUpKey.isPressed, keys.pageDownKey.isPressed) * 75f * dt * CameraSensitivity;
        }

        if (keys?.cKey.wasPressedThisFrame == true || pad?.rightStickButton.wasPressedThisFrame == true)
        {
            targetYaw = transform.eulerAngles.y;
            targetPitch = DefaultPitch;
        }

        targetYaw = Mathf.Repeat(targetYaw, 360f);
        targetPitch = Mathf.Clamp(targetPitch, 8f, 76f);
        targetDistance = Mathf.Clamp(targetDistance, 3.1f, 10.5f);
        yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, OrbitSmoothTime, Mathf.Infinity, dt);
        pitch = Mathf.SmoothDamp(pitch, targetPitch, ref pitchVelocity, OrbitSmoothTime, Mathf.Infinity, dt);
        zoomDistance = Mathf.SmoothDamp(zoomDistance, targetDistance, ref zoomVelocity, 0.18f, Mathf.Infinity, dt);
    }

    private void LateUpdate()
    {
        if (!CourseHud.SuppressesGameplay) PlaceCamera(false);
    }

    private void ResetCamera()
    {
        yaw = targetYaw = checkpointFacing.eulerAngles.y;
        pitch = targetPitch = DefaultPitch;
        yawVelocity = pitchVelocity = clearanceVelocity = 0f;
        focusVelocity = Vector3.zero;
        zoomVelocity = 0f;
        zoomDistance = targetDistance;
        PlaceCamera(true);
    }

    private void PlaceCamera(bool immediate)
    {
        Vector3 focus = transform.position + Vector3.up * 1.05f;
        cameraFocus = immediate ? focus : Vector3.SmoothDamp(cameraFocus, focus, ref focusVelocity, 0.13f);
        Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 direction = orbit * Vector3.back;
        int hitCount = Physics.SphereCastNonAlloc(cameraFocus, 0.22f, direction, cameraHits, zoomDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float clearDistance = zoomDistance;
        for (int i = 0; i < hitCount; i++)
        {
            var hit = cameraHits[i];
            // Moving props should not cause repeated camera pull-ins and releases.
            if (hit.collider == motor || lethalColliders.Contains(hit.collider) || rideableColliders.Contains(hit.collider))
                continue;
            if (hit.distance > 0.02f)
                clearDistance = Mathf.Min(clearDistance, Mathf.Max(0.55f, hit.distance - 0.18f));
        }

        if (immediate || clearDistance < cameraDistance)
        {
            cameraDistance = clearDistance;
            clearanceVelocity = 0f;
        }
        else
        {
            cameraDistance = Mathf.SmoothDamp(cameraDistance, clearDistance, ref clearanceVelocity, 0.22f);
        }
        view.transform.SetPositionAndRotation(cameraFocus + direction * cameraDistance, orbit);
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.collider == hitReactionObstacle) touchingHitObstacle = true;
        if (lethalColliders.Contains(hit.collider))
        {
            if (tutorial != null || !hit.collider.TryGetComponent(out SpikePlateContact spikePlate) ||
                spikePlate.IsExposedContact(hit.point))
                TakeHazardHit();
            return;
        }
        if (hit.normal.y > 0.48f && hit.moveDirection.y < 0f && rideableColliders.Contains(hit.collider))
        {
            landingPlatform = hit.transform;
            if (hit.collider.TryGetComponent(out CrumblePlatform crumble)) crumble.Arm();
        }
    }

    private SpringLaunchPad SpringUnderFoot()
    {
        foreach (var pad in springPads)
            if (pad != null && pad.isActiveAndEnabled && pad.IsUnderFoot(transform.position)) return pad;
        return null;
    }

    private bool TouchingHazard()
    {
        float radius = motor.radius;
        Vector3 foot = transform.position + Vector3.up * radius;
        Vector3 head = transform.position + Vector3.up * (motor.height - radius);
        int count = Physics.OverlapCapsuleNonAlloc(foot, head, radius + motor.skinWidth, nearby,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var collider = nearby[i];
            if (collider == hitReactionObstacle) touchingHitObstacle = true;
            if (!lethalColliders.Contains(collider)) continue;
            if (tutorial != null || !collider.TryGetComponent(out SpikePlateContact spikePlate) ||
                spikePlate.TouchesExposedSpikes(transform.position, motor.height, radius))
                return true;
        }
        return false;
    }

    private bool TakeHazardHit()
    {
        if (tutorial != null)
        {
            BeginDeath();
            return true;
        }

        if (Time.time < hazardGraceUntil) return false;
        if (HasBonusHealth)
        {
            HasBonusHealth = false;
            hazardGraceUntil = Time.time + 1.25f;
            feedback?.Play(CourseFeedback.Cue.Hit);
            return false;
        }
        BeginDeath();
        return true;
    }

    private void BeginDeath()
    {
        if (resetting) return;
        resetting = true;
        DeathCount++;
        ApplyDeathPenalty();
        feedback?.Play(CourseFeedback.Cue.Fall);
        platform = null;
        queuedAttack = false;
        StartAction(Pose.Die, 0.65f);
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

    private void ApplyDeathPenalty()
    {
        float progression = Mathf.Clamp01(DeathCount / (float)DeathLimit);
        movementMultiplier = Mathf.Lerp(1f, 0.75f, progression);
        // Jump height varies with the square of the launch speed.
        jumpMultiplier = Mathf.Sqrt(Mathf.Lerp(1f, 0.72f, progression));
        BodyWidthMultiplier = Mathf.Lerp(1f, 1.75f, progression);
        Transform pivot = EnsureGrowthPivot();
        if (pivot != null)
            pivot.localScale = new Vector3(BodyWidthMultiplier, 1f, BodyWidthMultiplier);
    }

    private Transform EnsureGrowthPivot()
    {
        if (growthPivot != null) return growthPivot;
        if (animator == null || animator.transform == transform) return null;

        Transform visual = animator.transform;
        Transform parent = visual.parent;
        if (parent != null && parent != transform && parent.name == GrowthPivotName)
        {
            growthPivot = parent;
            return growthPivot;
        }

        // The pivot lives outside the animated rig and can be recovered after a script reload.
        growthPivot = new GameObject(GrowthPivotName).transform;
        growthPivot.SetParent(parent, false);
        growthPivot.localPosition = visual.localPosition;
        visual.SetParent(growthPivot, false);
        visual.localPosition = Vector3.zero;
        return growthPivot;
    }

    private void Respawn()
    {
        if (IsRunOver) return;
        motor.enabled = false;
        transform.SetPositionAndRotation(checkpoint, checkpointFacing);
        motor.enabled = true;
        platform = null;
        landingPlatform = null;
        jumps = 0;
        verticalSpeed = -2f;
        battle = 0f;
        wasGrounded = false;
        resetting = false;
        touchingHitObstacle = false;
        touchedHitObstacleLastFrame = false;
        queuedAttack = false;
        StartAction(Pose.GetUp, 0.55f);
        feedback?.Play(CourseFeedback.Cue.Return);
        ResetCamera();
    }

    private static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
}
