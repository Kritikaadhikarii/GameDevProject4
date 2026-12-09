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

    [SerializeField] private CourseHud victoryHud;
    [SerializeField] private Transform finalSafe;
    [SerializeField] private Transform finalDoor;
    [SerializeField] private Transform finalValve;
    private int finalHits;
    private float finalStrikeAt;
    private Quaternion finalRest, doorRest, valveRest;
    private GameObject[] bursts;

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
        bursts = new GameObject[safes.Length + 1];
        if (finalSafe != null)
        {
            finalRest = finalSafe.localRotation;
            doorRest = finalDoor.localRotation;
            valveRest = finalValve.localRotation;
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
        if (NearFinalSafe())
        {
            Prompt = $"Final safe  |  Attack {finalHits}/{HitsToOpen}";
            return;
        }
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
        if (NearFinalSafe())
        {
            if (Time.time - finalStrikeAt < StrikeInterval) return true;
            finalStrikeAt = Time.time;
            struck = true;
            finalHits++;
            speaker.PlayOneShot(pickupSound, 0.55f + finalHits * 0.08f);
            if (finalHits == HitsToOpen)
                StartCoroutine(RevealBurst(finalSafe, safes.Length, true));
            return true;
        }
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
        StartCoroutine(RevealBurst(safes[index], index, false));
        speaker.PlayOneShot(safeSound, 0.65f);
        noticeUntil = Time.time + NoticeDuration;
        Prompt = notice;
        return true;
    }

    private bool NearFinalSafe()
    {
        if (finalSafe == null || finalHits >= HitsToOpen) return false;
        Vector3 offset = player.transform.position - finalSafe.position;
        return Mathf.Abs(offset.y) <= 2.4f && offset.x * offset.x + offset.z * offset.z <= 11f;
    }

    private System.Collections.IEnumerator RevealBurst(Transform safe, int slot, bool finale)
    {
        var burst = new GameObject("Safe reveal");
        bursts[slot] = burst;
        burst.transform.SetParent(transform, true);
        burst.transform.position = safe.position + Vector3.up * (finale ? 1.2f : 0.75f);
        var glow = burst.AddComponent<Light>();
        glow.color = finale ? new Color(1f, 0.73f, 0.26f) :
            IsSpeedSafe(slot) ? new Color(0.35f, 0.74f, 1f) : new Color(1f, 0.43f, 0.32f);
        glow.range = finale ? 6f : 3f;
        var pieces = new Transform[finale ? 14 : 6];
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i] = Instantiate(coins[0], burst.transform);
            pieces[i].localScale = Vector3.zero;
            pieces[i].gameObject.SetActive(true);
        }
        if (finale) speaker.PlayOneShot(safeSound, 0.85f);
        float duration = finale ? 1.85f : 1f;
        for (float age = 0f; age < duration; age += Time.deltaTime)
        {
            float t = age / duration;
            if (finale)
            {
                finalValve.localRotation = valveRest * Quaternion.AngleAxis(Mathf.SmoothStep(0f, 155f, age / 0.35f), Vector3.forward);
                finalDoor.localRotation = doorRest * Quaternion.Euler(0f, Mathf.SmoothStep(0f, 108f, (age - 0.22f) / 0.62f), 0f);
            }
            glow.intensity = Mathf.Sin(Mathf.PI * t) * (finale ? 5f : 2.5f);
            for (int i = 0; i < pieces.Length; i++)
            {
                float u = Mathf.Clamp01((t - 0.15f - (i % 3) * 0.035f) / 0.76f);
                float a = i * 2.39996f;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                pieces[i].localPosition = radial * u * (finale ? 2.3f : 1f) + Vector3.up * (4f * u * (1f - u) * (finale ? 2.2f : 1f));
                pieces[i].localScale = coinScales[0] * Mathf.Clamp01(Mathf.Min(u * 9f, (1f - u) * 5f)) * 0.7f;
                pieces[i].localRotation = Quaternion.Euler(12f, i * 61f + u * 520f, 10f);
            }
            yield return null;
        }
        Destroy(burst);
        bursts[slot] = null;
        if (finale) ShowFinalVictory();
    }

    private void ShowFinalVictory()
    {
        if (victoryHud == null)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                victoryHud = root.GetComponentInChildren<CourseHud>(true);
                if (victoryHud != null) break;
            }
        }

        if (victoryHud != null) victoryHud.ShowFinalWin();
        else Debug.LogError("The final safe could not find a CourseHud in its scene.", this);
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
        if (finalSafe != null && finalHits > 0)
        {
            float t = Mathf.Clamp01((Time.time - finalStrikeAt) / WobbleDuration);
            finalSafe.localRotation = finalRest * Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 4f) * (1f - t) * 6f);
        }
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
        StopAllCoroutines();
        foreach (var burst in bursts) if (burst != null) Destroy(burst);
        finalHits = 0;
        finalStrikeAt = float.NegativeInfinity;
        if (finalSafe != null)
        {
            finalSafe.localRotation = finalRest;
            finalValve.localRotation = valveRest;
            finalDoor.localRotation = doorRest;
        }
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
