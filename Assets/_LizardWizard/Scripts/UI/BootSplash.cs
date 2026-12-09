using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//-- show the lizard logo, then the Sidequest Works card before opening the menu
//-- https://docs.unity3d.com/ScriptReference/RuntimeInitializeOnLoadMethodAttribute.html
public class BootSplash : MonoBehaviour
{
    private const float FadeInTime = 0.8f;
    private const float FadeOutTime = 1.1f;
    private const float RevealTime = 0.35f;
    private const float LogoTime = 3.1f;
    private const float StudioTime = 3.6f;
    private const float SkipFadeTime = 0.22f;
    private const float SwapTime = 0.28f;
    private const float StudioFadeOutTime = 0.45f;
    private const string StudioName = "Sidequest Works";

    private CanvasGroup group;
    private CanvasGroup glowGroup;
    private CanvasGroup logoGroup;
    private CanvasGroup studioGroup;
    private RectTransform studioRect;
    private Texture2D backlightTexture;
    private AudioSource music;
    private float splashTime = LogoTime;
    private float elapsed;
    private int warmupFrames;
    private IDisposable skipInput;
    private bool skipRequested;

    public static bool HasBootMusic { get; private set; }
    public static bool Showing { get; private set; } //-- the main menu waits for this before highlighting a button

    //-- runs before the first scene loads, so nothing needs to be placed in a scene for it
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Spawn()
    {
        HasBootMusic = false;
        Showing = false;
        //-- only when the game starts from the main menu, not when testing a scene straight from the editor
        //-- https://discussions.unity.com/t/awake-called-before-runtimeinitializeonloadmethod-loadscene-in-editor/771051
        if (SceneManager.GetActiveScene().buildIndex != 0) return;
        var go = new GameObject("BootSplash");
        DontDestroyOnLoad(go);
        go.AddComponent<BootSplash>();
        Showing = true;
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;
        gameObject.AddComponent<GraphicRaycaster>();

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;

        //-- full-screen dark backdrop
        var bg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(transform, false);
        var bgRect = (RectTransform)bg.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = new Color32(10, 11, 14, 255);

        //-- glow, logo and studio card each get their own layer so they can fade separately
        glowGroup = AddLayer("Glow", out RectTransform glowRect);
        logoGroup = AddLayer("Lizard Mark", out RectTransform contentRect);
        studioGroup = AddLayer("Studio Card", out RectTransform studioLayer);

        //-- optional intro sting, HasBootMusic tells the AudioManager to wait for it
        AudioClip bootClip = Resources.Load<AudioClip>("BootMusic");
        if (bootClip != null)
        {
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.clip = bootClip;
            HasBootMusic = true;
        }

        backlightTexture = CreateBacklight();
        RawImage backlight = AddCenteredImage(glowRect, "Backlight", backlightTexture, 760f);
        backlight.color = new Color32(255, 255, 255, 32);

        Texture2D logoTex = Resources.Load<Texture2D>("LizardWizard_Logo");
        if (logoTex != null)
            AddCenteredImage(contentRect, "Logo", logoTex, 360f);

        var studioFont = Resources.Load<TMP_FontAsset>("Fonts/BOOTERFF SDF");
        var creditFont = TMP_Settings.defaultFontAsset;
        //-- studio card only shows if one of the fonts loaded, otherwise its just the logo
        if (studioFont != null || creditFont != null)
        {
            studioRect = studioLayer;
            AddStudioLine(studioRect, creditFont != null ? creditFont : studioFont, "Studio Credit", "Developed by", 46f, 65f, 55f);
            AddStudioLine(studioRect, studioFont != null ? studioFont : creditFont, "Studio Name", StudioName, 82f, 104f, -38f);
            splashTime = LogoTime + StudioTime;
        }

        if (bootClip != null) splashTime = Mathf.Max(splashTime, bootClip.length);
        //-- any key, click or controller button skips the intro
        skipInput = InputSystem.onAnyButtonPress.CallOnce(_ => skipRequested = true);
    }

    private static void AddStudioLine(RectTransform parent, TMP_FontAsset font, string objectName,
        string text, float fontSize, float height, float y)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        var label = textObject.GetComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.enableAutoSizing = true;
        label.fontSizeMin = 24f;
        label.fontSizeMax = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.margin = new Vector4(12f, 0f, 12f, 0f);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = Color.white;
        label.raycastTarget = false;

        RectTransform rect = label.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.12f, 0.5f);
        rect.anchorMax = new Vector2(0.88f, 0.5f);
        rect.sizeDelta = new Vector2(0f, height);
        rect.anchoredPosition = new Vector2(0f, y);
    }

    private CanvasGroup AddLayer(string layerName, out RectTransform rect)
    {
        var layer = new GameObject(layerName, typeof(RectTransform), typeof(CanvasGroup));
        rect = (RectTransform)layer.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var layerGroup = layer.GetComponent<CanvasGroup>();
        layerGroup.alpha = 0f;
        layerGroup.blocksRaycasts = false;
        return layerGroup;
    }

    internal static RawImage AddCenteredImage(RectTransform parent, string imageName, Texture texture, float size)
    {
        var imageObject = new GameObject(imageName, typeof(RectTransform), typeof(RawImage));
        var image = imageObject.GetComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);
        return image;
    }

    //-- soft round glow made in code, also used behind the loading spinner
    internal static Texture2D CreateBacklight()
    {
        const int size = 128;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var offset = new Vector2(x, y) * (2f / (size - 1)) - Vector2.one;
                float opacity = Mathf.SmoothStep(1f, 0f, offset.magnitude);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * opacity));
            }
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void Update()
    {
        if (skipRequested)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime / SkipFadeTime);
            if (music != null) music.volume = group.alpha;
            if (group.alpha <= 0f) Destroy(gameObject);
            return;
        }

        //-- skip the first couple heavy startup frames so terrain gen doesnt eat the hold time
        if (warmupFrames < 3) { warmupFrames++; return; }

        if (elapsed == 0f && music != null) music.Play();
        elapsed += Time.unscaledDeltaTime;

        //-- logo fades in and out, then the studio card, then the whole splash fades to show the menu
        bool hasStudio = studioRect != null;
        float logoEnd = hasStudio ? LogoTime : splashTime;
        logoGroup.alpha = Fade(elapsed, 0f, logoEnd, FadeInTime, hasStudio ? SwapTime : FadeOutTime);
        glowGroup.alpha = logoGroup.alpha;
        if (hasStudio)
            studioGroup.alpha = Fade(elapsed, LogoTime, splashTime, SwapTime, StudioFadeOutTime);

        if (elapsed < splashTime) return;
        float t = (elapsed - splashTime) / RevealTime;
        group.alpha = 1f - Mathf.Clamp01(t);
        group.blocksRaycasts = t < 0.25f;
        if (t >= 1f) Destroy(gameObject);
    }

    //-- 0 to 1 opacity: fades in after start and back out before end
    private static float Fade(float time, float start, float end, float fadeIn, float fadeOut)
    {
        if (time < start) return 0f;
        return Mathf.SmoothStep(0f, 1f, (time - start) / fadeIn) * Mathf.SmoothStep(0f, 1f, (end - time) / fadeOut);
    }

    private void OnDestroy()
    {
        skipInput?.Dispose();
        HasBootMusic = false;
        Showing = false;
        if (backlightTexture != null) Destroy(backlightTexture);
    }
}
