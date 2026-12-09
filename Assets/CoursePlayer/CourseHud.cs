using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed partial class CourseHud : MonoBehaviour
{
    [SerializeField] private CoursePlayerController player;
    [SerializeField] private Text timerLabel;
    [SerializeField] private Text fallsLabel;
    [SerializeField] private Text stageLabel;
    [SerializeField] private GameObject deathNotice;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button closeButton;

    private float elapsed;
    private float scaleBeforePause;
    private bool audioWasPaused;
    private int displayedSeconds = -1;
    private string displayedRunStats;
    private Text rewardCountLabel;
    private Image coinProgress;
    private bool paused;
    private static int transitionFrame = -1;

    public static bool SuppressesGameplay => Time.timeScale == 0f || transitionFrame == Time.frameCount;

    private void Awake()
    {
        fallsLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        fallsLabel.resizeTextForBestFit = true;
        fallsLabel.resizeTextMinSize = 10;
        fallsLabel.resizeTextMaxSize = fallsLabel.fontSize;
        BuildMenuPages();
        if (player.RouteRewards != null && stageLabel != null)
            BuildRewardCountLabel();
    }

    private void BuildRewardCountLabel()
    {
        RectTransform status = stageLabel.rectTransform;
        var panel = (RectTransform)status.parent;
        panel.sizeDelta += new Vector2(0f, 32f);
        status.offsetMin += new Vector2(0f, 32f);
        stageLabel.resizeTextForBestFit = true;
        stageLabel.resizeTextMinSize = 12;
        stageLabel.resizeTextMaxSize = stageLabel.fontSize;

        rewardCountLabel = MakeMenuText(panel, "Reward Counts", 0f, 0f, 0f, 22f, 15, TextAnchor.MiddleLeft);
        rewardCountLabel.color = Color.white;
        rewardCountLabel.supportRichText = true;
        stageLabel.fontStyle = FontStyle.Bold;
        var track = MenuRect(panel, "Coin progress", 0, 0, 0, 3);
        track.anchorMin = Vector2.zero;
        track.anchorMax = Vector2.right;
        track.offsetMin = new Vector2(status.offsetMin.x, 5);
        track.offsetMax = new Vector2(status.offsetMax.x, 8);
        var backing = track.gameObject.AddComponent<Image>();
        backing.color = new Color(0.35f, 0.32f, 0.25f);
        backing.raycastTarget = false;
        var fill = MenuRect(track, "Coins collected", 0, 0, 0, 0);
        coinProgress = fill.gameObject.AddComponent<Image>();
        coinProgress.color = new Color(1f, 0.77f, 0.32f);
        coinProgress.raycastTarget = false;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.up;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        var row = rewardCountLabel.rectTransform;
        row.anchorMin = new Vector2(0f, 0f);
        row.anchorMax = new Vector2(1f, 0f);
        row.offsetMin = new Vector2(status.offsetMin.x, 9f);
        row.offsetMax = new Vector2(status.offsetMax.x, 31f);
    }

    private void OnEnable()
    {
        pauseButton.onClick.AddListener(TogglePause);
        resumeButton.onClick.AddListener(Resume);
        restartButton.onClick.AddListener(Restart);
        closeButton.onClick.AddListener(Resume);
    }

    private void OnDisable()
    {
        pauseButton.onClick.RemoveListener(TogglePause);
        resumeButton.onClick.RemoveListener(Resume);
        restartButton.onClick.RemoveListener(Restart);
        closeButton.onClick.RemoveListener(Resume);
        if (paused) SetPaused(false);
    }

    private void Update()
    {
        if (tutorialWinVisible)
        {
            AnimateTutorialWin();
            return;
        }
        var keys = Keyboard.current;
        bool pauseKey = keys != null && (keys.escapeKey.wasPressedThisFrame ||
            keys.pKey.wasPressedThisFrame && !keys.ctrlKey.isPressed);
        if (pauseKey || Gamepad.current?.startButton.wasPressedThisFrame == true)
        {
            if (paused && menuPage.activeSelf) ShowPauseHome();
            else TogglePause();
        }

        if (!paused && !player.IsCourseComplete && !player.IsRunOver && transitionFrame != Time.frameCount) elapsed += Time.deltaTime;
        RefreshHud();
    }

    private void RefreshHud()
    {
        int seconds = Mathf.FloorToInt(elapsed);
        if (displayedSeconds != seconds)
        {
            displayedSeconds = seconds;
            timerLabel.text = $"{seconds / 60:D2}:{seconds % 60:D2}";
        }

        string runStats = $"Deaths {player.DeathCount}/{CoursePlayerController.DeathLimit}\n{player.BodyWidthMultiplier:0.#%} size / {player.MovementMultiplier:0.#%} speed";
        if (displayedRunStats != runStats)
        {
            displayedRunStats = runStats;
            fallsLabel.text = runStats;
        }

        string stageMessage = !SuppressesGameplay && !player.IsRespawning
            ? player.RewardPrompt ?? player.CourseStatus
            : player.CourseStatus;
        if (rewardCountLabel != null)
        {
            var rewards = player.RouteRewards;
            int health = player.IsRunOver ? 0 : player.HasBonusHealth ? 2 : 1;
            stageMessage = $"{stageMessage}  |  HP {health}/2";
            string counts = $"<color=#FFAAA3>Health {rewards.HealthSafesOpened}/{rewards.HealthSafeTotal}</color>    " +
                            $"<color=#9CD9FF>Speed {rewards.SpeedSafesOpened}/{rewards.SpeedSafeTotal}</color>    " +
                            $"<color=#FFD787>Coins {rewards.CoinCount}/{rewards.CoinTotal}</color>";
            if (rewardCountLabel.text != counts)
            {
                rewardCountLabel.text = counts;
                coinProgress.rectTransform.anchorMax = new Vector2((float)rewards.CoinCount / Mathf.Max(1, rewards.CoinTotal), 1f);
            }
        }
        if (stageLabel != null && stageLabel.text != stageMessage) stageLabel.text = stageMessage;
        bool showDeath = player.IsRespawning && !paused;
        if (deathNotice.activeSelf != showDeath) deathNotice.SetActive(showDeath);
        if (showDeath)
        {
            var label = deathNotice.GetComponentInChildren<Text>();
            string message = player.IsRunOver
                ? $"Game over ({player.DeathCount}/{CoursePlayerController.DeathLimit}). Open Pause to restart."
                : player.HasCourseCheckpoint
                    ? "Bigger, slower, lower jumps. Returning to checkpoint."
                    : "Bigger, slower, lower jumps. Returning to start.";
            if (label.text != message)
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = label.fontSize;
                label.text = message;
            }
        }
    }

    public void TogglePause() { if (!tutorialWinVisible && welcomeScreen == null) SetPaused(!paused); }

    private void Resume()
    {
        if (welcomeScreen != null)
        {
            ShowPauseHome();
            return;
        }
        SetPaused(false);
    }

    private void Restart()
    {
        Resume();
        elapsed = 0f;
        player.RestartRun();
        RefreshHud();
    }

    private void SetPaused(bool value)
    {
        if (paused == value) return;
        paused = value;
        transitionFrame = Time.frameCount;
        if (paused)
        {
            scaleBeforePause = Time.timeScale;
            audioWasPaused = AudioListener.pause;
        }
        AudioListener.pause = paused || audioWasPaused;
        Time.timeScale = paused ? 0f : scaleBeforePause;
        pausePanel.SetActive(paused);
        if (!paused) ShowPauseHome();
        pauseButton.interactable = !paused;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(paused ? resumeButton.gameObject : null);
    }
}

