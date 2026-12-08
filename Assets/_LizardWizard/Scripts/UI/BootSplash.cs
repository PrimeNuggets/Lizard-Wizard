using TMPro;
using UnityEngine;
using UnityEngine.UI;

//-- brief Lizard Wizard logo splash on game boot while terrain/props finish loading
//-- https://docs.unity3d.com/ScriptReference/RuntimeInitializeOnLoadMethodAttribute.html
public class BootSplash : MonoBehaviour
{
    private const float FadeInTime = 0.8f;
    private const float FadeOutTime = 1.1f;
    private const float RevealTime = 0.35f;
    private const float MinimumLogoTime = 3.1f;

    private CanvasGroup group;
    private CanvasGroup logoGroup;
    private RectTransform logoRect;
    private AudioSource music;
    private float logoTime = MinimumLogoTime;
    private float elapsed;
    private int warmupFrames;

    public static bool HasBootMusic { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Spawn()
    {
        var go = new GameObject("BootSplash");
        DontDestroyOnLoad(go);
        HasBootMusic = false;
        go.AddComponent<BootSplash>();
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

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
        bg.GetComponent<Image>().color = new Color(0.08f, 0.1f, 0.14f, 1f);

        var content = new GameObject("Logo and Title", typeof(RectTransform), typeof(CanvasGroup));
        var contentRect = (RectTransform)content.transform;
        contentRect.SetParent(transform, false);
        contentRect.anchorMin = Vector2.zero;
        contentRect.anchorMax = Vector2.one;
        contentRect.offsetMin = contentRect.offsetMax = Vector2.zero;
        logoGroup = content.GetComponent<CanvasGroup>();
        logoGroup.alpha = 0f;

        AudioClip bootClip = Resources.Load<AudioClip>("BootMusic");
        if (bootClip != null)
        {
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.clip = bootClip;
            logoTime = Mathf.Max(MinimumLogoTime, bootClip.length);
            HasBootMusic = true;
        }

        //-- centered logo
        Texture2D logoTex = Resources.Load<Texture2D>("LizardWizard_Icon");
        if (logoTex != null)
        {
            var logoGo = new GameObject("Logo", typeof(RectTransform), typeof(RawImage));
            logoGo.transform.SetParent(contentRect, false);
            var img = logoGo.GetComponent<RawImage>();
            img.texture = logoTex;
            logoRect = (RectTransform)logoGo.transform;
            logoRect.anchorMin = logoRect.anchorMax = new Vector2(0.5f, 0.54f);
            logoRect.sizeDelta = new Vector2(300f, 300f);
        }

        //-- title under the logo
        var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleGo.transform.SetParent(contentRect, false);
        var title = titleGo.GetComponent<TextMeshProUGUI>();
        title.text = "LIZARD WIZARD";
        title.fontSize = 48f;
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 6f;
        title.alignment = TextAlignmentOptions.Center;
        title.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        var titleRect = (RectTransform)titleGo.transform;
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 0.54f);
        titleRect.anchoredPosition = new Vector2(0f, -190f);
        titleRect.sizeDelta = new Vector2(640f, 70f);
    }

    private void Update()
    {
        //-- skip the first couple heavy startup frames so terrain gen doesnt eat the hold time
        if (warmupFrames < 3) { warmupFrames++; return; }

        if (elapsed == 0f && music != null) music.Play();
        elapsed += Time.unscaledDeltaTime;

        if (logoRect != null)
        {
            float s = 0.94f + 0.06f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.5f));
            logoRect.localScale = Vector3.one * s;
        }

        float fadeIn = Mathf.SmoothStep(0f, 1f, elapsed / FadeInTime);
        float fadeOut = Mathf.SmoothStep(0f, 1f, (logoTime - elapsed) / FadeOutTime);
        logoGroup.alpha = fadeIn * fadeOut;

        if (elapsed < logoTime) return;
        float t = (elapsed - logoTime) / RevealTime;
        group.alpha = 1f - Mathf.Clamp01(t);
        group.blocksRaycasts = t < 0.25f;
        if (t >= 1f) Destroy(gameObject);
    }

    private void OnDestroy() => HasBootMusic = false;
}
