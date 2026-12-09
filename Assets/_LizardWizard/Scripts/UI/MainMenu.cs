using UnityEngine;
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
    private GameplayLoadingScreen loadingScreen;

    private void Start()
    {
        //-- same settings buttons as the pause menu, just made wider to fit the options panel
        var settings = new SettingsMenuControls(optionsPanel, settingsButtonPrefab, optionsHeading, 480f);

        foreach (Button button in new[] { settings.FrameRate, settings.Resolution, settings.Arachnophobia, settings.DyslexiaFont })
            ((RectTransform)button.transform).sizeDelta = new Vector2(480f, 66f);
        optionsBack.SetAsLastSibling(); //-- keep Back at the bottom under the new buttons

        AccessibilitySettings.InitializeFont(dyslexiaFont);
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
