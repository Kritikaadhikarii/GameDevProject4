using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class CourseHud
{
    private const string VolumeKey = "Project4.MasterVolume";
    private const string SensitivityKey = "Project4.CameraSensitivity";
    private readonly float[] sensitivityLevels = { 0.65f, 1f, 1.5f };
    private readonly string[] sensitivityNames = { "Low", "Normal", "High" };
    private RectTransform menuHome;
    private GameObject menuPage;
    private Text pageTitle;
    private Text pageBody;
    private Button lower;
    private Button raise;
    private Button extra;
    private Button back;
    private Button activeTab;
    private int volume;
    private int lastAudibleVolume = 100;
    private int sensitivity;

    private GameObject welcomeScreen;
    private Button welcomeRules;

    private void Start()
    {
        if (!player.IsTraining) return;

        SetPaused(true);
        pausePanel.SetActive(false);
        var overlay = MenuRect(transform, "Welcome screen", 0, 0, 0, 0);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        overlay.SetSiblingIndex(pausePanel.transform.parent == transform
            ? pausePanel.transform.GetSiblingIndex()
            : transform.childCount - 1);
        welcomeScreen = overlay.gameObject;
        overlay.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.055f, 0.075f, 0.88f);

        var card = MenuRect(overlay, "Welcome card", 0, 0, 650, 410);
        card.gameObject.AddComponent<Image>().color = new Color(0.065f, 0.14f, 0.19f);
        var greeting = MakeMenuText(card, "Greeting", 0, 131, 540, 30, 21, TextAnchor.MiddleCenter);
        greeting.color = new Color(1f, 0.81f, 0.43f);
        greeting.text = "Welcome to";
        var title = MakeMenuText(card, "Game title", 0, 81, 600, 64, 43, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        title.color = Color.white;
        title.text = "Am I Getting Bigger?";
        MakeMenuText(card, "Objective", 0, 14, 550, 50, 20, TextAnchor.MiddleCenter).text =
            "Cross the course and reach the final vault before your tenth death.";

        var start = MakeMenuButton(card, "Start Game", 0, -63, 260, () =>
        {
            welcomeScreen.SetActive(false);
            welcomeScreen = null;
            activeTab = null;
            SetPaused(false);
        });
        welcomeRules = MakeMenuButton(card, "View Rules", 0, -129, 260, () =>
        {
            welcomeScreen.SetActive(false);
            pausePanel.SetActive(true);
            SelectPage("Rules");
        });
        EventSystem.current?.SetSelectedGameObject(start.gameObject);
    }

    private void BuildMenuPages()
    {
        volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 100), 0, 100);
        sensitivity = Mathf.Clamp(PlayerPrefs.GetInt(SensitivityKey, 1), 0, 2);
        if (volume > 0) lastAudibleVolume = volume;
        AudioListener.volume = volume / 100f;
        player.CameraSensitivity = sensitivityLevels[sensitivity];

        menuHome = (RectTransform)resumeButton.transform.parent;
        foreach (var label in menuHome.GetComponentsInChildren<Text>(true))
        {
            if (label.text != "Paused") continue;
            label.text = Application.productName;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = label.fontSize;
            break;
        }
        MakeMenuButton(menuHome, "Audio", -158, -279, 146, () => SelectPage("Audio"));
        MakeMenuButton(menuHome, "Settings", 0, -279, 146, () => SelectPage("Settings"));
        MakeMenuButton(menuHome, "View Rules", 158, -279, 146, () => SelectPage("Rules"));

        var frame = MenuRect(pausePanel.transform, "Options page", 0, 0, 548, 493);
        var background = frame.gameObject.AddComponent<Image>();
        var template = menuHome.GetComponent<Image>();
        background.sprite = template.sprite;
        background.color = template.color;
        menuPage = frame.gameObject;
        pageTitle = MakeMenuText(frame, "Title", 0, 159, 396, 46, 35, TextAnchor.MiddleCenter);
        pageBody = MakeMenuText(frame, "Details", 0, 28, 390, 215, 19, TextAnchor.MiddleCenter);
        lower = MakeMenuButton(frame, "-", -114, -96, 90, null);
        raise = MakeMenuButton(frame, "+", 114, -96, 90, null);
        extra = MakeMenuButton(frame, "Mute", 0, -96, 125, null);
        back = MakeMenuButton(frame, "Back", 0, -170, 165, ShowPauseHome);
        menuPage.SetActive(false);
    }

    private void SelectPage(string page)
    {
        activeTab = EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>();
        pageTitle.text = page;
        bool viewingRules = page == "Rules";
        ((RectTransform)menuPage.transform).sizeDelta = viewingRules ? new Vector2(740, 585) : new Vector2(548, 493);
        pageTitle.rectTransform.anchoredPosition = new Vector2(0, viewingRules ? 243 : 159);
        pageBody.rectTransform.anchoredPosition = new Vector2(0, viewingRules ? 17 : 28);
        pageBody.rectTransform.sizeDelta = viewingRules ? new Vector2(654, 385) : new Vector2(390, 215);
        pageBody.fontSize = viewingRules ? 17 : 19;
        pageBody.alignment = viewingRules ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
        ((RectTransform)back.transform).anchoredPosition = new Vector2(0, viewingRules ? -236 : -170);
        lower.gameObject.SetActive(page != "Rules");
        raise.gameObject.SetActive(page != "Rules");
        extra.gameObject.SetActive(page == "Audio");
        lower.onClick.RemoveAllListeners();
        raise.onClick.RemoveAllListeners();
        extra.onClick.RemoveAllListeners();

        switch (page)
        {
            case "Audio":
                ChangeVolume(volume);
                lower.onClick.AddListener(() => ChangeVolume(volume - 10));
                raise.onClick.AddListener(() => ChangeVolume(volume + 10));
                extra.onClick.AddListener(() => ChangeVolume(volume == 0 ? lastAudibleVolume : 0));
                break;
            case "Settings":
                ChangeSensitivity(sensitivity);
                lower.onClick.AddListener(() => ChangeSensitivity(sensitivity - 1));
                raise.onClick.AddListener(() => ChangeSensitivity(sensitivity + 1));
                break;
            case "Rules":
                pageBody.text =
                    "<b>Controls</b>  Move with WASD, arrows, or left stick. Jump twice with Space or the bottom face button. " +
                    "Look with right mouse drag or right stick. Sprint with Left Shift or left stick click.\n\n" +
                    "<b>Course</b>  Use checkpoints, steer after spring launches, and leave falling platforms quickly. " +
                    "Avoid exposed spikes and moving hazards. Each death makes you bigger, slower, and lowers your jumps. " +
                    $"Death {CoursePlayerController.DeathLimit} ends the run.\n\n" +
                    "<b>Safes and rewards</b>  Strike three times with J, left click, or the left face button. " +
                    "The Training Docks exit safe unlocks Level 1. Red safes absorb one hazard hit. Blue safes give 20% more speed for 25 seconds. " +
                    "Coins count toward your total. Open FinalSafe to win.\n\n" +
                    "<b>Animations</b>  The runner jumps, attacks, and reacts to hits. Props move and safes shake before opening.\n\n" +
                    "<b>Sounds</b>  Listen for jumps, landings, springs, obstacle warnings, coin pickups, and safes opening.";
                break;
        }

        menuHome.gameObject.SetActive(false);
        menuPage.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(back.gameObject);
    }

    private void ShowPauseHome()
    {
        menuPage.SetActive(false);
        menuHome.gameObject.SetActive(true);
        if (welcomeScreen != null)
        {
            pausePanel.SetActive(false);
            welcomeScreen.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(welcomeRules.gameObject);
        }
        else if (paused)
            EventSystem.current?.SetSelectedGameObject((activeTab ?? resumeButton).gameObject);
    }

    private void ChangeVolume(int value)
    {
        volume = Mathf.Clamp(value, 0, 100);
        if (volume > 0) lastAudibleVolume = volume;
        AudioListener.volume = volume / 100f;
        pageBody.text = $"Master volume\n{volume}%";
        extra.GetComponentInChildren<Text>().text = volume == 0 ? "Unmute" : "Mute";
        PlayerPrefs.SetInt(VolumeKey, volume);
    }

    private void ChangeSensitivity(int value)
    {
        sensitivity = Mathf.Clamp(value, 0, sensitivityLevels.Length - 1);
        player.CameraSensitivity = sensitivityLevels[sensitivity];
        pageBody.text = $"Camera sensitivity\n{sensitivityNames[sensitivity]}";
        PlayerPrefs.SetInt(SensitivityKey, sensitivity);
    }

    private Button MakeMenuButton(Transform parent, string name, float x, float y, float width, UnityAction action)
    {
        var rect = MenuRect(parent, name, x, y, width, 52);
        var image = rect.gameObject.AddComponent<Image>();
        var template = (Image)resumeButton.targetGraphic;
        image.sprite = template.sprite;
        image.color = template.color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = resumeButton.colors;
        MakeMenuText(rect, name + " label", 0, 0, width - 10, 46, 22, TextAnchor.MiddleCenter).text = name;
        if (action != null) button.onClick.AddListener(action);
        return button;
    }

    private Text MakeMenuText(Transform parent, string name, float x, float y, float width, float height, int size, TextAnchor alignment)
    {
        var text = MenuRect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        var template = resumeButton.GetComponentInChildren<Text>(true);
        text.font = template.font;
        text.color = template.color;
        text.fontSize = size;
        text.fontStyle = template.fontStyle;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform MenuRect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
