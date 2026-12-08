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

    public void ShowTutorialWin()
    {
        if (tutorialWinVisible) return;
        tutorialWinVisible = true;
        SetPaused(true);
        pausePanel.SetActive(false);

        var overlay = MenuRect(transform, "Training win screen", 0, 0, 0, 0);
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

        var title = MakeMenuText(winCard, "Victory title", 0, 111, 452, 64, 36, TextAnchor.MiddleCenter);
        title.text = "Level 0 complete!";
        var message = MakeMenuText(winCard, "Next level message", 0, 57, 442, 46, 19, TextAnchor.MiddleCenter);
        message.text = "Training Docks cleared.\nContinue to the main course?";
        var stats = MakeMenuText(winCard, "Run summary", 0, 2, 432, 48, 17, TextAnchor.MiddleCenter);
        int seconds = Mathf.FloorToInt(elapsed);
        stats.text = $"LEVEL 0   /   {seconds / 60:D2}:{seconds % 60:D2}   /   {player.DeathCount} {(player.DeathCount == 1 ? "fall" : "falls")}";
        var next = MakeMenuButton(winCard, "Continue to Level 1", 0, -57, 292, LoadNextLevel);
        var exit = MakeMenuButton(winCard, "Exit", 0, -124, 170, ExitGame);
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
