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
    private int displayedFalls = -1;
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

        if (displayedFalls != player.DeathCount)
        {
            displayedFalls = player.DeathCount;
            fallsLabel.text = $"Deaths {displayedFalls}/{CoursePlayerController.DeathLimit}\n{player.BodyWidthMultiplier:0.#%} size / {player.MovementMultiplier:0.#%} speed";
        }

        string stageMessage = !SuppressesGameplay && !player.IsRespawning
            ? player.RewardPrompt ?? player.CourseStatus
            : player.CourseStatus;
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

    public void TogglePause() { if (!tutorialWinVisible) SetPaused(!paused); }

    private void Resume() => SetPaused(false);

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

