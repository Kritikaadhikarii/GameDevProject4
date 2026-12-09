using UnityEngine;

[DisallowMultipleComponent]
public sealed class CourseRouteRewards : MonoBehaviour
{
    [SerializeField] private CoursePlayerController player;
    [SerializeField] private Transform[] safes;
    [SerializeField] private Transform[] doors;
    [SerializeField] private Transform[] speedSafes;
    [SerializeField] private Transform[] coins;
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private AudioClip safeSound;

    private const int HitsToOpen = 3;
    private const float StrikeInterval = 0.28f;
    private const float WobbleDuration = 0.34f;
    private const float SafeReach = 2.8f;
    private const float OpenDuration = 0.65f;
    private const float NoticeDuration = 2.2f;
    private const float CoinPickupDuration = 0.42f;
    private const float CoinPickupRadius = 0.85f;
    private Quaternion[] closedDoors;
    private Quaternion[] safeRotations;
    private int[] hits;
    private float[] struckAt;
    private float[] openedAt;
    private Vector3[] coinPositions;
    private Vector3[] coinScales;
    private Quaternion[] coinRotations;
    private float[] coinCollectedAt;
    private Vector3[] coinPickupPositions;
    private float noticeUntil;
    private string notice;
    public string Prompt { get; private set; }
    public int CoinCount { get; private set; }
    public int HealthSafesOpened { get; private set; }
    public int SpeedSafesOpened { get; private set; }
    public int HealthSafeTotal => safes.Length - speedSafes.Length;
    public int SpeedSafeTotal => speedSafes.Length;
    public int CoinTotal => coins.Length;

    private void Awake()
    {
        closedDoors = new Quaternion[doors.Length];
        safeRotations = new Quaternion[safes.Length];
        hits = new int[safes.Length];
        struckAt = new float[safes.Length];
        for (int i = 0; i < safes.Length; i++) safeRotations[i] = safes[i].localRotation;
        openedAt = new float[doors.Length];
        for (int i = 0; i < doors.Length; i++) closedDoors[i] = doors[i].localRotation;
        coinPositions = new Vector3[coins.Length];
        coinScales = new Vector3[coins.Length];
        coinRotations = new Quaternion[coins.Length];
        coinCollectedAt = new float[coins.Length];
        coinPickupPositions = new Vector3[coins.Length];
        for (int i = 0; i < coins.Length; i++)
        {
            coinPositions[i] = coins[i].localPosition;
            coinScales[i] = coins[i].localScale;
            coinRotations[i] = coins[i].localRotation;
        }
        ResetRun();
    }

    private void Update()
    {
        Prompt = null;
        if (CourseHud.SuppressesGameplay || player.IsRespawning || player.IsRunOver) return;

        Vector3 feet = player.transform.position;
        AnimateCoins(feet + Vector3.up * 0.65f);
        AnimateSafes();
        if (Time.time < noticeUntil)
        {
            Prompt = notice;
            return;
        }

        int nearest = FindNearbySafe(feet);
        if (nearest >= 0)
        {
            string kind = IsSpeedSafe(nearest) ? "Blue speed safe" : "Red health safe";
            Prompt = $"{kind} | Attack ({hits[nearest]}/{HitsToOpen})";
        }
    }

    private void AnimateCoins(Vector3 reach)
    {
        for (int i = 0; i < coins.Length; i++)
        {
            Transform coin = coins[i];
            if (!coin.gameObject.activeSelf) continue;

            if (coinCollectedAt[i] >= 0f)
            {
                float t = Mathf.Clamp01((Time.time - coinCollectedAt[i]) / CoinPickupDuration);
                float lift = 1f - (1f - t) * (1f - t);
                float scale = t < 0.25f
                    ? Mathf.SmoothStep(1f, 1.24f, t / 0.25f)
                    : Mathf.SmoothStep(1.24f, 0f, (t - 0.25f) / 0.75f);
                coin.localPosition = coinPickupPositions[i] + Vector3.up * (0.9f * lift);
                coin.localScale = coinScales[i] * scale;
                coin.Rotate(Vector3.up, 620f * Time.deltaTime, Space.World);
                if (t >= 1f) coin.gameObject.SetActive(false);
                continue;
            }

            float phase = Time.time * 4f + i * 0.65f;
            coin.localPosition = coinPositions[i] + Vector3.up * (0.17f * Mathf.Sin(phase));
            coin.localScale = coinScales[i] * (1f + 0.055f * Mathf.Sin(phase));
            coin.localRotation = Quaternion.Euler(0f, Time.time * 155f + i * 25f, 9f * Mathf.Sin(phase)) * coinRotations[i];
            if ((coin.position - reach).sqrMagnitude > CoinPickupRadius * CoinPickupRadius) continue;

            coinCollectedAt[i] = Time.time;
            coinPickupPositions[i] = coin.localPosition;
            CoinCount++;
            speaker.PlayOneShot(pickupSound, 0.32f);
        }
    }

    public bool TryStrikeNearbySafe(out bool struck)
    {
        struck = false;
        int index = FindNearbySafe(player.transform.position);
        if (index < 0) return false;
        if (Time.time - struckAt[index] < StrikeInterval) return true;

        struck = true;
        struckAt[index] = Time.time;
        hits[index]++;
        speaker.PlayOneShot(pickupSound, 0.42f + hits[index] * 0.09f);
        if (hits[index] < HitsToOpen) return true;

        openedAt[index] = Time.time;
        if (IsSpeedSafe(index))
        {
            player.GrantSpeedBoost();
            SpeedSafesOpened++;
            notice = "Speed +20% for 25 seconds";
        }
        else
        {
            bool alreadyFull = player.HasBonusHealth;
            player.GrantBonusHealth();
            HealthSafesOpened++;
            notice = alreadyFull ? "Red safe opened | Health already full" : "Health +1 | Blocks the next hazard hit";
        }
        speaker.PlayOneShot(safeSound, 0.65f);
        noticeUntil = Time.time + NoticeDuration;
        Prompt = notice;
        return true;
    }

    private bool IsSpeedSafe(int index) => System.Array.IndexOf(speedSafes, safes[index]) >= 0;

    private int FindNearbySafe(Vector3 feet)
    {
        int nearest = -1;
        float best = SafeReach * SafeReach;
        for (int i = 0; i < safes.Length; i++)
        {
            if (openedAt[i] >= 0f) continue;
            Vector3 offset = safes[i].position - feet;
            if (Mathf.Abs(offset.y) > 1.6f) continue;
            float distance = offset.x * offset.x + offset.z * offset.z;
            if (distance >= best) continue;
            nearest = i;
            best = distance;
        }
        return nearest;
    }

    private void AnimateSafes()
    {
        for (int i = 0; i < safes.Length; i++)
        {
            float sinceStrike = Time.time - struckAt[i];
            float wobble = Mathf.Clamp01(sinceStrike / WobbleDuration);
            float tilt = 9f * (1f - wobble) * Mathf.Sin(wobble * Mathf.PI * 4f);
            safes[i].localRotation = safeRotations[i] * Quaternion.Euler(0f, tilt * 0.45f, tilt);

            if (openedAt[i] < 0f) continue;
            float progress = Mathf.SmoothStep(0f, 1f, (Time.time - openedAt[i] - 0.12f) / OpenDuration);
            doors[i].localRotation = closedDoors[i] * Quaternion.Euler(0f, 104f * progress, 0f);
        }
    }

    public void ResetRun()
    {
        CoinCount = 0;
        HealthSafesOpened = 0;
        SpeedSafesOpened = 0;
        noticeUntil = 0f;
        Prompt = null;
        for (int i = 0; i < doors.Length; i++)
        {
            hits[i] = 0;
            struckAt[i] = float.NegativeInfinity;
            safes[i].localRotation = safeRotations[i];
            openedAt[i] = -1f;
            doors[i].localRotation = closedDoors[i];
        }
        for (int i = 0; i < coins.Length; i++)
        {
            coinCollectedAt[i] = -1f;
            coins[i].localPosition = coinPositions[i];
            coins[i].localScale = coinScales[i];
            coins[i].localRotation = coinRotations[i];
            coins[i].gameObject.SetActive(true);
        }
    }
}
