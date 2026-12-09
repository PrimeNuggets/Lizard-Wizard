using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

//-- makes the display and accessibility buttons from a template button
//-- shared by the main menu options and the pause menu so both always match
public sealed class SettingsMenuControls
{
    private readonly DisplaySettings displaySettings = new DisplaySettings();

    public Button FrameRate { get; }
    public Button Resolution { get; }
    public TMP_Text AccessibilityHeading { get; }
    public Button Arachnophobia { get; }
    public Button DyslexiaFont { get; }
    public Button Achievements { get; }
    public TMP_Text AchievementList { get; }
    public Button[] Buttons { get; }
    public bool AchievementsOpen => AchievementList.gameObject.activeSelf;

    public SettingsMenuControls(Transform parent, Button template, TMP_Text headingTemplate, float buttonWidth, Button back, Sprite achievementIcon)
    {
        displaySettings.Load();
        FrameRate = CreateButton(template, parent, "Frame Rate", () =>
        {
            displaySettings.ToggleBatterySaving();
            UpdateLabels();
        });
        Resolution = CreateButton(template, parent, "Resolution", () =>
        {
            displaySettings.CycleResolution();
            UpdateLabels();
        });
        //-- "Accessibility" title between the display buttons and the accessibility ones
        AccessibilityHeading = Object.Instantiate(headingTemplate, parent);
        AccessibilityHeading.name = "Accessibility Heading";
        AccessibilityHeading.text = "Accessibility";
        AccessibilityHeading.color = Color.white;
        AccessibilityHeading.fontSize = 30f;
        AccessibilityHeading.enableAutoSizing = false;
        AccessibilityHeading.alignment = TextAlignmentOptions.Center;
        AccessibilityHeading.raycastTarget = false;
        AccessibilityHeading.rectTransform.anchorMin = AccessibilityHeading.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        AccessibilityHeading.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        AccessibilityHeading.rectTransform.sizeDelta = new Vector2(buttonWidth, 40f);

        Arachnophobia = CreateButton(template, parent, "Arachnophobia Mode", () =>
        {
            AccessibilitySettings.ToggleArachnophobia();
            UpdateLabels();
        });
        DyslexiaFont = CreateButton(template, parent, "Dyslexia Font", () =>
        {
            AccessibilitySettings.ToggleDyslexiaFont();
            UpdateLabels();
        });
        //-- swaps the buttons for a list of earned achievements
        Achievements = CreateButton(template, parent, "Achievements", () =>
        {
            SetAchievementsOpen(true);
            EventSystem.current?.SetSelectedGameObject(back.gameObject);
        });
        Buttons = new[] { FrameRate, Resolution, Arachnophobia, DyslexiaFont, Achievements };
        AchievementList = Object.Instantiate(AccessibilityHeading, parent); //-- reuse the heading look for the list
        AchievementList.name = "Achievements List";
        AchievementList.text = "";
        AchievementList.fontSize = 25f;
        AchievementList.enableAutoSizing = true;
        AchievementList.fontSizeMin = 18f;
        AchievementList.fontSizeMax = 25f;
        AchievementList.rectTransform.sizeDelta = new Vector2(buttonWidth, 230f);
        AddGoblet(achievementIcon);
        AchievementList.gameObject.SetActive(false);
        UpdateLabels();
    }

    //-- puts the controller highlight back on the Achievements button
    //-- https://discussions.unity.com/t/navigation-between-menus-with-a-controller/824434
    //-- gold goblet at the top of the achievements list, the text starts under it
    private void AddGoblet(Sprite icon)
    {
        if (icon == null) return;
        var goblet = new GameObject("Achievement Goblet", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        goblet.transform.SetParent(AchievementList.transform, false);
        goblet.sprite = icon;
        goblet.preserveAspect = true;
        goblet.raycastTarget = false;
        RectTransform rect = goblet.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(56f, 56f);
        AchievementList.margin = new Vector4(0f, 60f, 0f, 0f);
        AchievementList.verticalAlignment = VerticalAlignmentOptions.Top;
    }

    public void BackFromAchievements()
    {
        SetAchievementsOpen(false);
        EventSystem.current?.SetSelectedGameObject(Achievements.gameObject);
    }

    public void SetVisible(bool visible)
    {
        SetAchievementsOpen(false);
        foreach (var button in Buttons) button.gameObject.SetActive(visible);
        AccessibilityHeading.gameObject.SetActive(visible);
    }

    private void SetAchievementsOpen(bool open)
    {
        foreach (var button in Buttons) button.gameObject.SetActive(!open);
        AccessibilityHeading.gameObject.SetActive(!open);
        AchievementList.gameObject.SetActive(open);
        if (!open) return;

        string earned = QuestRunner.EarnedAchievementNames;
        AchievementList.text = string.IsNullOrEmpty(earned) ? "Achievements\n\nNone earned yet" : $"Achievements\n\n{earned}";
    }

    //-- copies the template, swaps its click action and lets the label shrink so long text fits
    public static Button CreateButton(Button template, Transform parent, string label, UnityAction action)
    {
        Button button = Object.Instantiate(template, parent);
        button.name = label;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        text.text = label;
        text.enableAutoSizing = true;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.fontSizeMin = 16f;
        text.fontSizeMax = 28f;
        return button;
    }

    //-- buttons show their current setting, so refresh them after every toggle
    public void UpdateLabels()
    {
        SetLabel(FrameRate, displaySettings.BatterySaving ? "Frame Rate: Battery Saving (60 FPS)" : "Frame Rate: Uncapped");
        Vector2Int size = displaySettings.Resolution;
        SetLabel(Resolution, $"Resolution: {size.x}x{size.y}");
        SetLabel(Arachnophobia, AccessibilitySettings.Arachnophobia ? "Arachnophobia Mode: On" : "Arachnophobia Mode: Off");
        SetLabel(DyslexiaFont, AccessibilitySettings.DyslexiaFont ? "Dyslexia Font: On" : "Dyslexia Font: Off");
    }

    private static void SetLabel(Button button, string label) =>
        button.GetComponentInChildren<TMP_Text>(true).text = label;
}
