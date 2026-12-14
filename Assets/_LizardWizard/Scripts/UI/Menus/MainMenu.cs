using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

//-- main menu buttons: start, options and quit
public class MainMenu : MonoBehaviour
{
    [SerializeField] private string gameScene = "Main";
    [SerializeField] private RectTransform optionsPanel;
    [SerializeField] private TMP_Text optionsHeading;
    [SerializeField] private RectTransform optionsBack;
    [SerializeField] private Button settingsButtonPrefab;
    [SerializeField] private TMP_FontAsset dyslexiaFont;
    [SerializeField, Tooltip("Gold goblet shown on the achievements list in Options")] private Sprite achievementIcon;
    private GameplayLoadingScreen loadingScreen;
    private Button[] buttons;

    private void Start()
    {
        //-- same settings buttons as the pause menu, just made wider to fit the options panel
        Button back = optionsBack.GetComponent<Button>();
        var settings = new SettingsMenuControls(optionsPanel, settingsButtonPrefab, optionsHeading, 480f, back, achievementIcon);
        //-- Back closes the achievements list first, otherwise it closes options like before
        //-- https://discussions.unity.com/t/move-button-onclick-listeners-to-another-button/148400
        Button.ButtonClickedEvent closeOptions = back.onClick;
        back.onClick = new Button.ButtonClickedEvent();
        back.onClick.AddListener(() =>
        {
            if (settings.AchievementsOpen) settings.BackFromAchievements();
            else closeOptions.Invoke();
        });

        foreach (Button button in settings.Buttons)
            ((RectTransform)button.transform).sizeDelta = new Vector2(480f, 66f);
        optionsBack.SetAsLastSibling(); //-- keep Back at the bottom under the new buttons

        AccessibilitySettings.InitializeFont(dyslexiaFont);
        buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None); //-- after the settings buttons exist
    }

    //-- a controller needs a highlighted button to move from. at the start, or when switching panels
    //-- hides the highlighted one, highlight the top button on screen (handhelds like the legion go)
    //-- https://discussions.unity.com/t/navigation-between-menus-with-a-controller/824434
    private void Update()
    {
        //-- not during the boot splash, or the press that skips it would also hit Start
        if (BootSplash.Showing || Gamepad.current == null || EventSystem.current == null || loadingScreen != null) return;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.activeInHierarchy) return;

        Button top = null;
        foreach (Button button in buttons)
        {
            if (button == null || !button.isActiveAndEnabled || !button.interactable) continue;
            if (top == null || button.transform.position.y > top.transform.position.y) top = button;
        }
        if (top != null) EventSystem.current.SetSelectedGameObject(top.gameObject);
    }

    //-- text made this frame gets the dyslexia font once the canvas is done with it
    private void LateUpdate() => AccessibilitySettings.ApplyPendingFontChanges();

    public void StartGame()
    {
        if (loadingScreen != null) return; //-- already loading, ignore extra clicks

        if (!Application.CanStreamedLevelBeLoaded(gameScene))
        {
            Debug.LogError($"Gameplay scene '{gameScene}' is unavailable.", this);
            return;
        }

        loadingScreen = new GameObject("Gameplay Loading Screen").AddComponent<GameplayLoadingScreen>();
        loadingScreen.Load(gameScene);
    }

    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
