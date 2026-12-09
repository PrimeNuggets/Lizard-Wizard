using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//-- fades to black, loads the gameplay scene behind it with a spinning logo in the corner, then fades back in
//-- builds its own canvas in code so the menu doesnt need to set anything up
public sealed class GameplayLoadingScreen : MonoBehaviour
{
    private const float FadeToBlack = 0.38f;
    private const float FadeFromBlack = 0.45f;
    private const float BacklightSize = 176f;
    private const float CornerInset = 24f;
    private CanvasGroup overlay;
    private CanvasGroup indicator;
    private RectTransform logo;
    private Texture2D backlight;

    public void Load(string sceneName)
    {
        //-- has to survive the scene change or the fade back in never happens
        DontDestroyOnLoad(gameObject);
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10000; //-- above the boot splash (9999) and every menu
        gameObject.AddComponent<GraphicRaycaster>();

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        overlay = gameObject.AddComponent<CanvasGroup>();
        overlay.alpha = 0f;

        var background = new GameObject("Black", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)background.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = Color.black;

        //-- spinner sits in the bottom right corner with a soft glow behind it
        var spinner = new GameObject("Loading Indicator", typeof(RectTransform), typeof(CanvasGroup));
        var spinnerRect = (RectTransform)spinner.transform;
        spinnerRect.SetParent(transform, false);
        spinnerRect.anchorMin = spinnerRect.anchorMax = new Vector2(1f, 0f);
        spinnerRect.pivot = new Vector2(1f, 0f);
        spinnerRect.sizeDelta = Vector2.one * BacklightSize;
        spinnerRect.anchoredPosition = new Vector2(-CornerInset, CornerInset);
        indicator = spinner.GetComponent<CanvasGroup>();
        indicator.alpha = 0f;

        backlight = BootSplash.CreateBacklight();
        var light = BootSplash.AddCenteredImage(spinnerRect, "Backlight", backlight, BacklightSize);
        light.color = new Color32(255, 255, 255, 42);
        var texture = Resources.Load<Texture2D>("LizardWizard_Logo");
        if (texture != null)
            logo = BootSplash.AddCenteredImage(spinnerRect, "Logo", texture, 110f).rectTransform;

        StartCoroutine(LoadScene(sceneName));
    }

    private IEnumerator LoadScene(string sceneName)
    {
        yield return Fade(overlay, 1f, FadeToBlack);
        indicator.alpha = 1f;
        yield return null; //-- one frame so the spinner shows before loading starts hitching

        var operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation != null)
        {
            yield return operation;
        }
        else
        {
            Debug.LogError($"Could not load gameplay scene '{sceneName}'.", this);
        }

        yield return Fade(indicator, 0f, 0.15f);
        yield return Fade(overlay, 0f, FadeFromBlack);
        Destroy(gameObject);
    }

    //-- unscaled time so it still spins if the game is paused while loading
    private void Update()
    {
        if (logo != null && indicator.alpha > 0f)
            logo.Rotate(0f, 0f, -155f * Time.unscaledDeltaTime);
    }

    private static IEnumerator Fade(CanvasGroup group, float target, float duration)
    {
        float start = group.alpha;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.SmoothStep(start, target, elapsed / duration);
            yield return null;
        }
        group.alpha = target;
    }

    //-- the glow texture is made at runtime so unity wont clean it up on its own
    private void OnDestroy()
    {
        if (backlight != null) Destroy(backlight);
    }
}
