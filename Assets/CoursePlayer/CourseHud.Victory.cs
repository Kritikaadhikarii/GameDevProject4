using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed partial class CourseHud
{
    private const string LevelOneScene = "SampleScene";
    private bool tutorialWinVisible;
    private CanvasGroup winFade;
    private RectTransform winCard;
    private float winAge;
    private bool leavingTutorial;

    public void ShowTutorialWin() => ShowWin(false);
    public void ShowFinalWin() => ShowWin(true);

    private void ShowWin(bool finale)
    {
        if (tutorialWinVisible) return;
        tutorialWinVisible = true;
        winAge = 0f;
        SetPaused(true);
        pausePanel.SetActive(false);

        var overlay = MenuRect(transform, finale ? "Final victory screen" : "Training win screen", 0, 0, 0, 0);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        overlay.SetAsLastSibling();
        overlay.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.055f, 0.075f, 0.82f);
        winFade = overlay.gameObject.AddComponent<CanvasGroup>();
        winFade.alpha = 0f;
        winCard = MenuRect(overlay, "Victory card", 0, 0, 575, 445);
        var template = menuHome.GetComponent<Image>();
        var panel = winCard.gameObject.AddComponent<Image>();
        panel.sprite = template.sprite;
        panel.color = template.color;
        winCard.localScale = Vector3.one * 0.94f;

        panel.color = new Color(0.065f, 0.14f, 0.19f, 1f);
        var gold = new Color(1f, 0.81f, 0.43f);
        var accent = MenuRect(winCard, "Gold rule", 0, 133, 116, 3).gameObject.AddComponent<Image>();
        accent.color = gold;
        accent.raycastTarget = false;
        var eyebrow = MakeMenuText(winCard, "Course", 0, 159, 470, 29, 17, TextAnchor.MiddleCenter);
        eyebrow.color = gold;
        eyebrow.text = finale ? "LEVEL 1   /   FINAL VAULT" : "LEVEL 0   /   TRAINING DOCKS";
        var title = MakeMenuText(winCard, "Victory title", 0, 89, 520, 78, 48, TextAnchor.MiddleCenter);
        title.color = Color.white;
        title.fontStyle = FontStyle.Bold;
        title.text = finale ? "Vault cracked!" : "Training complete!";
        var message = MakeMenuText(winCard, "Result", 0, 42, 480, 32, 20, TextAnchor.MiddleCenter);
        message.color = new Color(0.84f, 0.92f, 0.96f);
        message.text = finale ? "You opened the final safe." : "The main course is open.";
        if (finale)
        {
            var vaultMessage = MakeMenuText(winCard, "Vault message", 0, -5, 510, 58, 21, TextAnchor.MiddleCenter);
            vaultMessage.color = Color.white;
            vaultMessage.text = "you weren't getting bigger,\nyour winning vault was getting bigger";
        }
        var stats = MakeMenuText(winCard, "Run summary", 0, finale ? -57 : -4, 510, 40, 18, TextAnchor.MiddleCenter);
        stats.color = gold;
        int seconds = Mathf.FloorToInt(elapsed);
        stats.text = $"{seconds / 60:D2}:{seconds % 60:D2}   /   Falls {player.DeathCount}";
        if (finale && player.RouteRewards != null)
            stats.text += $"   /   Coins {player.RouteRewards.CoinCount}/{player.RouteRewards.CoinTotal}";
        int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
        bool hasNext = nextIndex > 0 && nextIndex < SceneManager.sceneCountInBuildSettings;
        string nextText = finale ? (hasNext ? "Next level" : "Continue exploring") : "Continue to Level 1";
        var next = MakeMenuButton(winCard, nextText, 0, finale ? -112 : -68, 292, () =>
        {
            if (!finale) { LoadNextLevel(); return; }
            if (hasNext)
            {
                if (leavingTutorial) return;
                leavingTutorial = true;
                SetPaused(false);
                SceneManager.LoadScene(nextIndex);
                return;
            }
            tutorialWinVisible = false;
            Destroy(overlay.gameObject);
            SetPaused(false);
        });
        var exit = MakeMenuButton(winCard, "Exit", 0, finale ? -174 : -137, 170, ExitGame);
        var down = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = exit };
        var up = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = next };
        next.navigation = down;
        exit.navigation = up;
        EventSystem.current?.SetSelectedGameObject(next.gameObject);
    }

    private void AnimateTutorialWin()
    {
        winAge += Time.unscaledDeltaTime;
        float t = Mathf.SmoothStep(0f, 1f, winAge / 0.32f);
        winFade.alpha = t;
        winCard.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, t);
    }

    private void LoadNextLevel()
    {
        if (leavingTutorial) return;
        leavingTutorial = true;
        SetPaused(false);
#if UNITY_EDITOR
        if (!Application.CanStreamedLevelBeLoaded(LevelOneScene))
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/SampleScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(LevelOneScene);
    }

    private void ExitGame()
    {
        if (leavingTutorial) return;
        leavingTutorial = true;
        SetPaused(false);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
