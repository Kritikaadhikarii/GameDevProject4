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
        MakeMenuButton(menuHome, "Rules", 158, -279, 146, () => SelectPage("Rules"));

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
                string safeRule = player.IsTraining
                    ? "Hit the safe three times   J / Left click / Left face button"
                    : "Hit safes three times   J / Left click / Left face button\nRed gives health. Blue gives speed. Walk over coins.";
                pageBody.text = $"Move   WASD / Left stick\nJump twice   Space / A\nLook around   Right mouse drag / Right stick\n{safeRule}\n\nEach death makes you bigger, slows you down, and lowers your jumps. Death {CoursePlayerController.DeathLimit} ends the run.";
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
        if (paused) EventSystem.current?.SetSelectedGameObject((activeTab ?? resumeButton).gameObject);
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
