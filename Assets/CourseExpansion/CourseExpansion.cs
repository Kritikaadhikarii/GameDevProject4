using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class CourseExpansion : MonoBehaviour
{
    [SerializeField] private CoursePlayerController player;
    [SerializeField] private Transform crownArch;
    [SerializeField] private MeshFilter[] groundTiles;
    [SerializeField] private MeshFilter bridge;
    [SerializeField] private MeshFilter step;
    [SerializeField] private MeshFilter sweep;
    [SerializeField] private MeshFilter crusher;
    [SerializeField] private MeshFilter spike;
    [SerializeField] private MeshFilter fence;
    [SerializeField] private MeshFilter ocean;
    [SerializeField] private GameObject ornamentalTree;
    [SerializeField] private GameObject ornamentalStone;
    [SerializeField] private GameObject[] environmentTrees;
    [SerializeField] private GameObject[] environmentStones;

    private enum Encounter { Sweeper, Crusher, SteppingPads, Lift, Slalom }

    private static readonly string[] Names =
    {
        "Breakwater", "Windmill Walk", "Tidal Locks", "High Tide", "Crown Run", "Canopy Causeway", "Sunspire Summit"
    };
    private static readonly float[] EastOffsets = { 0f, 97f, 241f, 338f, 435f, 532f, 676f };
    private static readonly Encounter[][] Patterns =
    {
        new[] { Encounter.Slalom, Encounter.SteppingPads, Encounter.Slalom, Encounter.Lift, Encounter.SteppingPads },
        new[] { Encounter.Sweeper, Encounter.Slalom, Encounter.Sweeper, Encounter.SteppingPads, Encounter.Sweeper },
        new[] { Encounter.Crusher, Encounter.Sweeper, Encounter.Crusher, Encounter.Lift, Encounter.Slalom },
        new[] { Encounter.Lift, Encounter.SteppingPads, Encounter.Sweeper, Encounter.Lift, Encounter.SteppingPads },
        new[] { Encounter.Sweeper, Encounter.Crusher, Encounter.SteppingPads, Encounter.Lift, Encounter.Crusher },
        new[] { Encounter.SteppingPads, Encounter.Sweeper, Encounter.Slalom, Encounter.Crusher, Encounter.Lift },
        new[] { Encounter.Crusher, Encounter.Slalom, Encounter.Lift, Encounter.Sweeper, Encounter.SteppingPads }
    };

    private const float LaneLength = 78f;
    private const float LaneSpacing = -21f;
    private const float Deck = 5.2f;
    private const float TrackWidth = 7.0f;
    private const string EntryStatus = "Cross the bridge by the crown";

    [SerializeField, HideInInspector] private List<Collider> hazards = new List<Collider>();
    [SerializeField, HideInInspector] private List<Collider> platforms = new List<Collider>();
    [SerializeField, HideInInspector] private List<CrumblePlatform> fallingPath = new List<CrumblePlatform>();
    [SerializeField, HideInInspector] private bool hasSavedLayout;
    private CourseRewardSafe[] rewards;
    private int stage = -1;
    private int nextGate;
    private bool crossingToNext;
    private bool complete;

    public string RewardPrompt { get; private set; }
    public bool Complete => complete;
    public bool HasCheckpoint => stage >= 0;
    public string Status { get; private set; } = EntryStatus;

    private void Start()
    {
        player.AttachExpansion(this);
        rewards = GetComponentsInChildren<CourseRewardSafe>();
        if (!hasSavedLayout) BuildCoast();
        else CompleteSavedLayout();
        player.RegisterExpansionContacts(hazards, platforms);
    }

#if UNITY_EDITOR
    public void SaveLayoutInScene()
    {
        if (Application.isPlaying || hasSavedLayout) return;
        BuildCoast();
        hasSavedLayout = true;
    }

    public bool ExtendSavedCourse(GameObject[] trees, GameObject[] stones)
    {
        if (Application.isPlaying || transform.Find(Names[Names.Length - 1]) != null ||
            transform.Find(Names[0]) == null) return false;
        environmentTrees = trees;
        environmentStones = stones;
        return CompleteSavedLayout();
    }
#endif

    private bool CompleteSavedLayout()
    {
        if (transform.Find(Names[Names.Length - 1]) != null) return false;
        var firstStage = transform.Find(Names[0]);
        if (firstStage == null) return false;

        // Preserve the authored Breakwater pieces. Complete its return lanes and connect the new course.
        LaneDeck(firstStage, 0, 0, 41.6f, LaneLength);
        BuildLane(firstStage, 0, 1);
        Turn(firstStage, 0, 0);
        BuildLane(firstStage, 0, 2);
        Turn(firstStage, 0, 1);
        for (int gate = 0; gate < 3; gate++)
            Landmark(firstStage, LocalGate(gate), gate == 2 ? "Finish" : "Checkpoint", gate);
        DressBiome(firstStage, 0);

        for (int stageIndex = 1; stageIndex < Names.Length; stageIndex++)
        {
            var root = new GameObject(Names[stageIndex]).transform;
            root.SetParent(transform, false);
            root.position = StageOrigin(stageIndex);
            BuildStage(root, stageIndex);

            Vector3 exit = StageOrigin(stageIndex - 1) + new Vector3(LaneLength - 0.13f, Deck, 2f * LaneSpacing);
            Vector3 entry = StageOrigin(stageIndex) + new Vector3(0.13f, Deck, 0f);
            if (stageIndex == 2) CrumblingCrossing(exit, entry);
            else BridgeRun(transform, exit, entry, 5.4f, "Across the coast");
        }

        ExpandOcean();
        hasSavedLayout = true;
        return true;
    }

    private void Update()
    {
        RewardPrompt = null;
        if (CourseHud.SuppressesGameplay || player.IsRespawning) return;
        HandleRewardInteraction();
        if (complete) return;
        Vector3 position = player.transform.position;
        if (stage < 0)
        {
            if (AtGate(position, Entrance(0), 4f, 3.3f)) OpenStage(0);
            return;
        }
        if (crossingToNext)
        {
            if (AtGate(position, Entrance(stage + 1), 4f, 3.3f)) OpenStage(stage + 1);
            return;
        }

        Vector3 gate = StageOrigin(stage) + LocalGate(nextGate);
        if (!AtGate(position, gate, 1.9f, 3.75f)) return;
        if (nextGate < 2)
        {
            int lane = ++nextGate;
            UpdateStageStatus();
            player.SetCourseCheckpoint(StageOrigin(stage) + LaneSpawn(lane), Facing(lane), false);
        }
        else if (stage < Names.Length - 1)
        {
            crossingToNext = true;
            Status = stage == 1 ? "Crumbling crossing  |  Keep jumping" : $"Cross to {Names[stage + 1]}";
            player.SetCourseCheckpoint(StageOrigin(stage) + LocalGate(2) + Vector3.up * 0.11f, Facing(2), false);
        }
        else
        {
            complete = true;
            Status = "Course complete!";
            player.CelebrateCourseFinish();
        }
    }

    public void ResetRoute()
    {
        stage = -1;
        nextGate = 0;
        crossingToNext = false;
        complete = false;
        Status = EntryStatus;
        RewardPrompt = null;
        foreach (var block in fallingPath)
            if (block != null) block.Restore();
        rewards ??= GetComponentsInChildren<CourseRewardSafe>();
        foreach (var reward in rewards)
            if (reward != null) reward.ResetReward();
    }

    private void OpenStage(int index)
    {
        stage = index;
        nextGate = 0;
        crossingToNext = false;
        UpdateStageStatus();
        player.SetCourseCheckpoint(StageOrigin(index) + LaneSpawn(0), Facing(0), false);
    }

    private void HandleRewardInteraction()
    {
        CourseRewardSafe closest = null;
        float bestDistance = 2.4f * 2.4f;
        foreach (var reward in rewards)
        {
            if (reward.IsOpen || reward.Milestone == CourseRewardSafe.FinishMilestone && !complete) continue;
            Vector3 offset = reward.transform.position - player.transform.position;
            float distance = offset.sqrMagnitude;
            if (Mathf.Abs(offset.y) > 1.3f || distance >= bestDistance) continue;
            bestDistance = distance;
            closest = reward;
        }

        if (closest == null) return;
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        if (keyboard?.eKey.wasPressedThisFrame == true || gamepad?.buttonNorth.wasPressedThisFrame == true)
        {
            closest.Open();
            return;
        }

        RewardPrompt = gamepad != null ? "E / top face button  |  Open safe" : "E  |  Open safe";
    }

    private void UpdateStageStatus() => Status = $"{stage + 1}/{Names.Length}  {Names[stage]}  |  Leg {nextGate + 1}/3";

    private void BuildCoast()
    {
        Piece(transform, "Extended ocean", ocean, new Vector3(160f, -5.4f, -130f), new Vector3(1200f, 1.0f, 740f), false);
        Vector3 landing = StageOrigin(0) + new Vector3(2.85f, Deck, 0.9f);
        BridgeRun(transform, crownArch.position + new Vector3(0f, -0.045f, -0.75f), landing, 4.85f, "Crown approach");

        for (int stageIndex = 0; stageIndex < Names.Length; stageIndex++)
        {
            var root = new GameObject(Names[stageIndex]).transform;
            root.SetParent(transform, false);
            root.position = StageOrigin(stageIndex);
            BuildStage(root, stageIndex);

            if (stageIndex == Names.Length - 1) continue;
            Vector3 exit = root.position + new Vector3(LaneLength - 0.13f, Deck, 2f * LaneSpacing);
            Vector3 entry = StageOrigin(stageIndex + 1) + new Vector3(0.13f, Deck, 0f);
            if (stageIndex == 1) CrumblingCrossing(exit, entry);
            else BridgeRun(transform, exit, entry, 5.4f, "Across the coast");
        }
    }

    private void BuildStage(Transform root, int stageIndex)
    {
        for (int lane = 0; lane < 3; lane++)
        {
            BuildLane(root, stageIndex, lane);
            if (lane < 2) Turn(root, stageIndex, lane);
        }

        for (int gate = 0; gate < 3; gate++)
            Landmark(root, LocalGate(gate), gate == 2 && stageIndex == Names.Length - 1 ? "Finish" : "Checkpoint", gate);
        DressBiome(root, stageIndex);
    }

    private void DressBiome(Transform root, int stageIndex)
    {
        if ((environmentTrees == null || environmentTrees.Length == 0) && ornamentalTree == null) return;
        var dressing = new GameObject("POLY STYLE scenery").transform;
        dressing.SetParent(root, false);

        for (int i = 0; i < 7; i++)
        {
            float x = 7f + i * 10.7f;
            var northTree = Pick(environmentTrees, ornamentalTree, stageIndex + i);
            var southTree = Pick(environmentTrees, ornamentalTree, stageIndex + i + 1);
            PlaceScenery(dressing, northTree, new Vector3(x, Deck, 8.25f), 0.68f + 0.04f * ((i + stageIndex) % 4), (i * 31 + stageIndex * 17) % 360);
            PlaceScenery(dressing, southTree, new Vector3(x + 4.8f, Deck, -50.25f), 0.72f + 0.035f * ((i + stageIndex + 1) % 4), (i * 43 + 180) % 360);

            if (i % 2 == 0)
            {
                var stone = Pick(environmentStones, ornamentalStone, stageIndex * 2 + i);
                PlaceScenery(dressing, stone, new Vector3(x + 2.4f, Deck, -10.5f), 0.58f + 0.05f * ((i + stageIndex) % 3), (i * 53) % 360);
                PlaceScenery(dressing, Pick(environmentStones, ornamentalStone, stageIndex * 2 + i + 1),
                    new Vector3(x + 6.0f, Deck, -31.5f), 0.62f + 0.04f * ((i + 1) % 3), (i * 67 + 90) % 360);
            }
        }
    }

    private static GameObject Pick(GameObject[] variants, GameObject fallback, int index)
    {
        return variants != null && variants.Length > 0 ? variants[Mathf.Abs(index) % variants.Length] : fallback;
    }

    private static void PlaceScenery(Transform root, GameObject prefab, Vector3 position, float scale, float yaw)
    {
        if (prefab == null) return;
        var instance = Instantiate(prefab, root, false);
        instance.transform.localPosition = position;
        instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        instance.transform.localScale *= scale;
    }

    private void ExpandOcean()
    {
        var oceanRoot = transform.Find("Extended ocean");
        if (oceanRoot == null) return;
        var filter = oceanRoot.GetComponentInChildren<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return;
        Vector3 size = new Vector3(1200f, 1f, 740f);
        Vector3 meshSize = filter.sharedMesh.bounds.size;
        Vector3 scale = new Vector3(size.x / Mathf.Max(0.01f, meshSize.x), size.y / Mathf.Max(0.01f, meshSize.y), size.z / Mathf.Max(0.01f, meshSize.z));
        filter.transform.localScale = scale;
        filter.transform.localPosition = -Vector3.Scale(scale, filter.sharedMesh.bounds.center);
    }

    private void BuildLane(Transform root, int stageIndex, int lane)
    {
        float cursor = 0f;
        for (int i = 0; i < 6; i++)
        {
            float distance = 12f + i * 11f;
            float x = Along(lane, distance);
            float z = lane * LaneSpacing;
            var encounter = Patterns[stageIndex][(i + lane) % Patterns[stageIndex].Length];
            float halfGap = encounter == Encounter.Lift ? 4.3f : encounter == Encounter.SteppingPads ? 3.8f : 0f;
            if (halfGap > 0f)
            {
                LaneDeck(root, stageIndex, lane, cursor, distance - halfGap);
                cursor = distance + halfGap;
            }

            switch (encounter)
            {
                case Encounter.Sweeper: Sweeper(root, x, z, stageIndex, i); break;
                case Encounter.Crusher: Crusher(root, x, z, i); break;
                case Encounter.SteppingPads: Pads(root, x, z, false, i); break;
                case Encounter.Lift: Pads(root, x, z, true, i); break;
                case Encounter.Slalom: Slalom(root, x, z, i); break;
            }
        }
        LaneDeck(root, stageIndex, lane, cursor, LaneLength);
    }

    private void LaneDeck(Transform root, int stageIndex, int lane, float from, float to)
    {
        if (to - from < 0.1f) return;
        int count = Mathf.CeilToInt((to - from) / 6.8f);
        float length = (to - from) / count;
        for (int i = 0; i < count; i++)
        {
            float x = Along(lane, from + length * (i + 0.5f));
            Island(root, new Vector3(x, Deck, lane * LaneSpacing), new Vector2(length, TrackWidth), stageIndex + lane + i);
        }
    }

    private void Island(Transform root, Vector3 top, Vector2 size, int variation)
    {
        const float depth = 3.85f;
        var model = groundTiles[variation % groundTiles.Length];
        Piece(root, "Coastal land", model, top + Vector3.down * (depth * 0.5f - 0.09f),
            new Vector3(size.x, depth, size.y), false);
        Floor(root, "Walkable surface", top + Vector3.down * 0.2f, new Vector3(size.x, 0.4f, size.y));
    }

    private void Turn(Transform root, int stageIndex, int lane)
    {
        float side = lane % 2 == 0 ? 1f : -1f;
        float x = (lane % 2 == 0 ? LaneLength : 0f) + side * 3.3f;
        float length = Mathf.Abs(LaneSpacing);
        float middle = lane * LaneSpacing + LaneSpacing * 0.5f;
        for (int i = -2; i <= 2; i++)
            Island(root, new Vector3(x, Deck, middle + i * (length + TrackWidth) / 5f),
                new Vector2(6.6f, (length + TrackWidth) / 5f), stageIndex + lane + i + 2);

        var rest = new Vector3(x + side * 4.7f, Deck, middle);
        Island(root, rest, new Vector2(3.4f, 5.6f), stageIndex + lane);
        Decorate(root, Pick(environmentTrees, ornamentalTree, stageIndex + lane), rest + Vector3.forward * 0.8f, 0.64f);
        Decorate(root, Pick(environmentStones, ornamentalStone, stageIndex + lane + 1), rest + Vector3.back * 1.05f, 0.65f);
    }

    private static void Decorate(Transform root, GameObject prefab, Vector3 position, float scale)
    {
        if (prefab == null) return;
        var decor = Instantiate(prefab, root, false);
        decor.transform.localPosition = position;
        decor.transform.localScale *= scale;
    }

    private void BridgeRun(Transform root, Vector3 from, Vector3 to, float width, string name)
    {
        Vector3 path = to - from;
        float horizontal = new Vector2(path.x, path.z).magnitude;
        int count = Mathf.CeilToInt(horizontal / 4.7f);
        Quaternion rotation = Quaternion.FromToRotation(Vector3.right, path.normalized);
        for (int i = 0; i < count; i++)
        {
            Vector3 center = Vector3.Lerp(from, to, (i + 0.5f) / count);
            PlaceWorldDeck(root, name, bridge, center, rotation, path.magnitude / count + 0.025f, width);
        }
    }

    private void PlaceWorldDeck(Transform root, string name, MeshFilter model, Vector3 top, Quaternion rotation, float length, float width)
    {
        var parent = new GameObject(name).transform;
        parent.SetParent(root, false);
        parent.SetPositionAndRotation(top, rotation);
        Piece(parent, "Bridge planks", model, Vector3.down * 0.13f, new Vector3(length, 0.34f, width), false);
        Floor(parent, "Bridge surface", Vector3.down * 0.155f, new Vector3(length, 0.31f, width));
    }

    private void CrumblingCrossing(Vector3 start, Vector3 end)
    {
        var root = new GameObject("Crumbling block crossing").transform;
        root.SetParent(transform, false);
        root.position = start;
        float span = end.x - start.x;
        Island(root, new Vector3(1.75f, 0f, 0f), new Vector2(3.7f, 7.3f), 1);
        Island(root, new Vector3(span - 1.75f, 0f, 0f), new Vector2(3.7f, 7.3f), 2);
        const int rows = 12;
        for (int i = 0; i < rows; i++)
        {
            float x = Mathf.Lerp(6.1f, span - 6.1f, i / (float)(rows - 1));
            for (int side = -1; side <= 1; side += 2)
            {
                float shift = 0.34f * side * (i % 2 == 0 ? 1f : -1f);
                var block = Piece(root, "Falling bridge strip", step, new Vector3(x + shift, -0.23f, side * (1.55f + (i % 3) * 0.22f)),
                    new Vector3(3.28f, 0.46f, 2.55f), true);
                var collider = block.GetComponent<BoxCollider>();
                var crumble = block.AddComponent<CrumblePlatform>();
                crumble.Configure(collider, block.transform.GetChild(0), side < 0 ? 0.90f : 1.16f);
                fallingPath.Add(crumble);
                platforms.Add(collider);
            }
        }
    }

    private void Sweeper(Transform root, float x, float z, int stageIndex, int stepIndex)
    {
        var arm = Piece(root, "Rotating sweep arm", sweep, new Vector3(x, Deck + 0.60f, z),
            new Vector3(6.15f, 0.48f, 0.62f), true);
        hazards.Add(arm.GetComponent<Collider>());
        arm.AddComponent<RotateProp>().Configure((stepIndex % 2 == 0 ? 1f : -1f) * (47 + stageIndex * 5));
    }

    private void Crusher(Transform root, float x, float z, int stepIndex)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var block = Piece(root, "Closing crush block", crusher, new Vector3(x, Deck + 0.77f, z + side * 3.82f),
                new Vector3(0.95f, 1.53f, 1.66f), true);
            block.AddComponent<OscillateProp>().Configure(Vector3.back * side * 2.99f, 3.05f + stepIndex * 0.16f, true);
            hazards.Add(block.GetComponent<Collider>());
        }
    }

    private void Pads(Transform root, float x, float z, bool vertical, int stepIndex)
    {
        for (int i = -1; i <= 1; i++)
        {
            var pad = Piece(root, vertical ? "Rideable lift" : "Sliding stepping platform", step,
                new Vector3(x + i * 2.48f, vertical ? Deck - 0.36f : Deck - 0.22f, z + i * 0.86f),
                new Vector3(1.95f, 0.38f, 2.45f), true);
            var movement = vertical ? Vector3.up * (i == 0 ? 1.38f : 0.88f) : Vector3.forward * (i == 0 ? 1.24f : 0.80f);
            pad.AddComponent<OscillateProp>().Configure(movement, 2.6f + stepIndex * 0.14f + (i + 1) * 0.18f, vertical);
            platforms.Add(pad.GetComponent<Collider>());
        }
    }

    private void Slalom(Transform root, float x, float z, int stepIndex)
    {
        for (int i = -1; i <= 1; i++)
        {
            float side = (i + stepIndex) % 2 == 0 ? 1f : -1f;
            var obstacle = Piece(root, "Spiked slalom obstacle", spike, new Vector3(x + i * 1.51f, Deck + 0.48f, z + side * 1.86f),
                new Vector3(1.1f, 1.08f, 2.03f), true);
            hazards.Add(obstacle.GetComponent<Collider>());
        }
    }

    private void Landmark(Transform root, Vector3 point, string name, int lane)
    {
        Piece(root, name, fence, point + new Vector3(lane % 2 == 0 ? -0.12f : 0.12f, 1.27f, 0f),
            new Vector3(0.36f, 2.56f, 6.34f), false);
    }

    private static GameObject Piece(Transform root, string name, MeshFilter source, Vector3 center, Vector3 size, bool solid)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(root, false);
        obj.transform.localPosition = center;
        var artwork = new GameObject(source.sharedMesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        artwork.transform.SetParent(obj.transform, false);
        Bounds bounds = source.sharedMesh.bounds;
        Vector3 scale = new Vector3(size.x / Mathf.Max(0.01f, bounds.size.x), size.y / Mathf.Max(0.01f, bounds.size.y),
            size.z / Mathf.Max(0.01f, bounds.size.z));
        artwork.transform.localScale = scale;
        artwork.transform.localPosition = -Vector3.Scale(scale, bounds.center);
        artwork.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        artwork.GetComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        if (solid) obj.AddComponent<BoxCollider>().size = size;
        return obj;
    }

    private static void Floor(Transform root, string name, Vector3 center, Vector3 size)
    {
        var floor = new GameObject(name, typeof(BoxCollider));
        floor.transform.SetParent(root, false);
        floor.transform.localPosition = center;
        floor.GetComponent<BoxCollider>().size = size;
    }

    private static bool AtGate(Vector3 point, Vector3 marker, float halfX, float halfZ) =>
        Mathf.Abs(point.x - marker.x) <= halfX && Mathf.Abs(point.z - marker.z) <= halfZ &&
        point.y > marker.y - 0.65f && point.y < marker.y + 2.8f;

    private static float Along(int lane, float distance) => lane % 2 == 0 ? distance : LaneLength - distance;
    private static Quaternion Facing(int lane) => Quaternion.Euler(0f, lane % 2 == 0 ? 90f : -90f, 0f);
    private static Vector3 StageOrigin(int index) => new Vector3(-49f + EastOffsets[index], 0f, -44f + 2f * LaneSpacing * index);
    private static Vector3 Entrance(int index) => StageOrigin(index) + LaneSpawn(0);
    private static Vector3 LaneSpawn(int lane) => new Vector3(Along(lane, 1.5f), Deck + 0.11f, lane * LaneSpacing);
    private static Vector3 LocalGate(int lane) => new Vector3(Along(lane, LaneLength - 1.2f), Deck, lane * LaneSpacing);
}
