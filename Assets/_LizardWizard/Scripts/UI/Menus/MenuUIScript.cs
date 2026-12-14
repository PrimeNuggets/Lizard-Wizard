using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class MenuUIScript : MonoBehaviour
{
    [SerializeField] private GameObject PauseMenu;
    [SerializeField] private Image PauseOverlay;
    [SerializeField] private TMP_Text assistedCritters;
    [SerializeField] private TMP_FontAsset dyslexiaFont;
    [SerializeField, Tooltip("Gold goblet shown on the achievements list in Settings")] private Sprite achievementIcon;
    [SerializeField] private InventoryDisplay inventoryDisplay;
    private bool gameIsPaused;
    private InputAction pauseAction; //-- Esc or Start, from the player's input actions
    private InputAction inventoryAction;
    //-- settings submenu, built from the pause menu buttons at start
    private SettingsMenuControls settingsControls;
    private Button[] pauseButtons;
    private Button settingsBack;
    private Button openSettingsButton;
    private TMP_Text pauseHeading;
    private string pauseHeadingText;
    private Color pauseHeadingColor;
    private TextAlignmentOptions pauseHeadingAlignment;
    private Vector2 pauseHeadingPosition;
    private bool settingsOpen;
    private TextMeshProUGUI trickBoostLabel;
    private float trickBoostLabelTime;

    void Start()
    {
        //=========================================================
            //Cursor Locking
        //=========================================================
        SetCursorLocked(false); //Start unlocked so that it's easier to test in the editor

        var input = FindAnyObjectByType<PlayerInput>();
        if (input != null)
        {
            pauseAction = input.actions.FindAction("Player/Pause");
            inventoryAction = input.actions.FindAction("Player/Inventory");
        }

        CreateSettingsMenu();
        AccessibilitySettings.InitializeFont(dyslexiaFont);

        if (assistedCritters != null)
        {
            TutorialHintHUD.AttachTo(assistedCritters.GetComponentInParent<Canvas>(), AccessibilitySettings.GetOriginalFont(assistedCritters));
        }
    }
    void Update()
    {
        #region Pause
            if (PausePressed())
            {
                if (settingsOpen)
                {
                    BackFromSettings();
                }
                else if (gameIsPaused)
                {
                    ResumeGameplay();
                }
                else
                {
                    PauseGame();
                }
            }
        #endregion
        //-- I or Select opens the trinket bag, but not while paused or talking
        //-- https://discussions.unity.com/t/hide-show-my-gui-inventory-with-input/945894
        if (inventoryDisplay != null && inventoryAction?.WasPressedThisFrame() == true)
        {
            if (inventoryDisplay.IsVisible || (!gameIsPaused && Time.timeScale > 0f && !Dialogue.inDialogue))
                inventoryDisplay.Toggle();
        }
        //-- close the bag when a talk or inscription starts, it sits on top of the dialogue box
        if (inventoryDisplay != null && Dialogue.inDialogue && inventoryDisplay.IsVisible) inventoryDisplay.SetVisible(false);

        if (!gameIsPaused)
        {
            assistedCritters.text = "Critters Assisted: " + Scoring.FindValue("npc.saved").ToString();
            //-- fade out the trick boost text
            if (trickBoostLabelTime > 0f)
            {
                trickBoostLabelTime = Mathf.Max(0f, trickBoostLabelTime - Time.deltaTime);
                trickBoostLabel.alpha = Mathf.Clamp01(trickBoostLabelTime / 0.25f);
                if (trickBoostLabelTime == 0f) trickBoostLabel.gameObject.SetActive(false);
            }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if ((Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) || GamepadUsed())
                {
                    SetCursorLocked(true);
                }
            }
        }
    }

    private void LateUpdate() => AccessibilitySettings.ApplyPendingFontChanges();

    //-- "TRICK BOOST" text at the top of the screen, made the first time you land a flip
    public void ShowTrickBoost()
    {
        if (trickBoostLabel == null)
        {
            var canvas = assistedCritters.GetComponentInParent<Canvas>();
            if (canvas == null) return;

            var labelObject = new GameObject("Trick Boost", typeof(RectTransform));
            labelObject.transform.SetParent(canvas.transform, false);
            trickBoostLabel = labelObject.AddComponent<TextMeshProUGUI>();
            trickBoostLabel.text = "TRICK BOOST";
            trickBoostLabel.font = AccessibilitySettings.GetOriginalFont(assistedCritters);
            trickBoostLabel.fontSize = 32f;
            trickBoostLabel.fontStyle = FontStyles.Bold;
            trickBoostLabel.alignment = TextAlignmentOptions.Center;
            trickBoostLabel.raycastTarget = false;

            RectTransform rect = trickBoostLabel.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -70f);
            rect.sizeDelta = new Vector2(360f, 52f);
        }

        trickBoostLabelTime = 0.9f;
        trickBoostLabel.alpha = 1f;
        trickBoostLabel.gameObject.SetActive(true);
    }

    public void PauseGame()
    {
        gameIsPaused = true;
        if (inventoryDisplay != null) inventoryDisplay.SetVisible(false); //-- close the bag so it doesn't sit on the pause menu
        PauseMenu.SetActive(true);
        Time.timeScale = 0f;
        //===========================================================
            //Cursor Locking
        //===========================================================
        if (Cursor.lockState != CursorLockMode.None)
        {
            SetCursorLocked(false);
        }

        //-- no mouse on a controller so highlight the first button to navigate from
        if (EventSystem.current != null)
        {
            // Clear any selection left over from the previous menu interaction.
            EventSystem.current.SetSelectedGameObject(null);

            // Select the first button only when using the controller.
            if (GamepadUsed())
            {
                Selectable firstButton = pauseButtons != null && pauseButtons.Length > 0
                    ? pauseButtons[0]
                    : PauseMenu.GetComponentInChildren<Selectable>();

                if (firstButton != null)
                {
                    EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
                }
            }
        }
    }
    
    public void ResumeGameplay()
    {
        if (settingsOpen) ShowSettings(false);
        gameIsPaused = false;
        PauseMenu.SetActive(false);
        Time.timeScale = 1.0f;
        //===========================================================
            //Cursor Locking
        //===========================================================
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            SetCursorLocked(true);
        }
    }

    public void lizardFunny()
    {
        Debug.Log("Lizard...");
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX("Lizard");
    }

    public void saveGame()
    {
        Debug.Log("Your game will save... eventually.");
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        Dialogue.inDialogue = false;
        Scoring.scoreList.Clear();
        TutorialHints.Reset();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void quitGame()
    {
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    //-- copies the existing pause buttons so the settings ones match the style
    //-- settings button goes right above the last one (quit)
    private void CreateSettingsMenu()
    {
        if (PauseMenu == null) return;
        var originalButtons = new List<Button>(PauseMenu.GetComponentsInChildren<Button>(true));
        if (originalButtons.Count == 0) return;
        //-- top to bottom
        originalButtons.Sort((a, b) =>
            ((RectTransform)b.transform).anchoredPosition.y.CompareTo(((RectTransform)a.transform).anchoredPosition.y));
        var template = originalButtons[0];

        //-- the heading is the text sitting right under the menu (not inside a button)
        foreach (var text in PauseMenu.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.transform.parent == PauseMenu.transform)
            {
                pauseHeading = text;
                pauseHeadingText = text.text;
                pauseHeadingColor = text.color;
                pauseHeadingAlignment = text.alignment;
                pauseHeadingPosition = text.rectTransform.anchoredPosition;
                break;
            }
        }

        Transform parent = PauseMenu.transform;
        //-- the prefab has its own Restart button now, only add one if it is missing
        bool hasRestart = originalButtons.Exists(b => b.GetComponentInChildren<TMP_Text>(true)?.text == "Restart");
        if (!hasRestart) originalButtons.Insert(1, SettingsMenuControls.CreateButton(template, parent, "Restart", RestartGame));
        openSettingsButton = SettingsMenuControls.CreateButton(template, parent, "Settings", () => ShowSettings(true));
        originalButtons.Insert(originalButtons.Count - 1, openSettingsButton);
        pauseButtons = originalButtons.ToArray();
        float top = pauseHeading != null ? pauseHeadingPosition.y - 70f : 135f; //-- start under the heading so they never overlap
        for (int i = 0; i < pauseButtons.Length; i++)
        {
            PositionButton(pauseButtons[i], top - 52 * i);
        }

        TMP_Text headingTemplate = pauseHeading != null ? pauseHeading : template.GetComponentInChildren<TMP_Text>(true);
        settingsBack = SettingsMenuControls.CreateButton(template, parent, "Back", BackFromSettings);
        settingsControls = new SettingsMenuControls(parent, template, headingTemplate, 420f, settingsBack, achievementIcon);
        float[] buttonPositions = { 130f, 80f, -8f, -58f, -108f };
        for (int i = 0; i < settingsControls.Buttons.Length; i++)
        {
            PositionButton(settingsControls.Buttons[i], buttonPositions[i]);
            ((RectTransform)settingsControls.Buttons[i].transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 42f);
            settingsControls.Buttons[i].GetComponentInChildren<TMP_Text>(true).color = Color.white;
        }
        PositionButton(settingsBack, -162f);
        ((RectTransform)settingsBack.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 42f);
        settingsBack.GetComponentInChildren<TMP_Text>(true).color = Color.white;
        settingsBack.gameObject.SetActive(false);
        settingsControls.AccessibilityHeading.rectTransform.anchoredPosition = new Vector2(0f, 36f);
        settingsControls.AchievementList.rectTransform.anchoredPosition = new Vector2(0f, 20f);
        settingsControls.SetVisible(false);
    }

    private static void PositionButton(Button button, float y)
    {
        var rect = (RectTransform)button.transform;
        rect.anchoredPosition = new Vector2(0, y);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 340f);
    }

    private void ShowSettings(bool show)
    {
        if (settingsControls == null) return;
        settingsOpen = show;
        if (pauseHeading != null)
        {
            pauseHeading.text = show ? "Settings" : pauseHeadingText;
            pauseHeading.color = show ? Color.white : pauseHeadingColor;
            pauseHeading.alignment = show ? TextAlignmentOptions.Center : pauseHeadingAlignment;
            pauseHeading.rectTransform.anchoredPosition = show ? new Vector2(0f, 180f) : pauseHeadingPosition; //-- move up to make room for Achievements
        }
        foreach (Button button in pauseButtons) button.gameObject.SetActive(!show);
        settingsControls.SetVisible(show);
        settingsBack.gameObject.SetActive(show);
        if (show) settingsControls.UpdateLabels();
        if (EventSystem.current != null)
        {
            Button selectedButton = show ? settingsControls.FrameRate : openSettingsButton;
            EventSystem.current.SetSelectedGameObject(selectedButton.gameObject);
        }
    }

    //-- Back closes the achievements list first, then settings
    private void BackFromSettings()
    {
        if (settingsControls.AchievementsOpen) settingsControls.BackFromAchievements();
        else ShowSettings(false);
    }

    private bool PausePressed()
    {
        if (pauseAction != null) return pauseAction.WasPressedThisFrame();
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    //-- lets you grab the camera with a controller, otherwise you'd need a mouse click first
    private static bool GamepadUsed()
    {
        var pad = Gamepad.current;
        if (pad == null) return false;
        if (pad.leftStick.ReadValue().sqrMagnitude > 0.04f || pad.rightStick.ReadValue().sqrMagnitude > 0.04f) return true;
        foreach (var control in pad.allControls)
            if (control is ButtonControl button && button.wasPressedThisFrame) return true;
        return false;
    }

    public static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
