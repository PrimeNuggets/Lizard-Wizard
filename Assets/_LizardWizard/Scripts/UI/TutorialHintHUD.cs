using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

//-- left-third 2d hint pill for movement, tricks, and map; also adds oasis floaters at start
public class TutorialHintHUD : MonoBehaviour
{
    private Player player;
    private PlayerInput playerInput;
    private CanvasGroup group;
    private Image bg;
    private TMP_Text hintText;
    private TMP_FontAsset font;

    private TutorialStep? activeStep;
    private float playTime, cooldown, finishFlash, fade;
    private bool showSlopeTip;

    private InputAction crouchAction, jumpAction, steamDashAction, mapAction;

    private static readonly Color DefaultBg = new Color(0.08f, 0.09f, 0.12f, 0.82f);
    private static readonly Color DoneBg = new Color(0.16f, 0.55f, 0.3f, 0.9f);

    public static void AttachTo(Canvas hudCanvas, TMP_FontAsset sharedFont)
    {
        if (hudCanvas == null || hudCanvas.GetComponent<TutorialHintHUD>() != null) return;
        hudCanvas.gameObject.AddComponent<TutorialHintHUD>().font = sharedFont;
    }

    private void Start()
    {
        player = FindAnyObjectByType<Player>();
        playerInput = player != null ? player.GetComponent<PlayerInput>() : null;
        if (playerInput != null)
        {
            crouchAction = playerInput.actions.FindAction("Player/Crouch");
            jumpAction = playerInput.actions.FindAction("Player/Jump");
            steamDashAction = playerInput.actions.FindAction("Player/Spell1");
            mapAction = playerInput.actions.FindAction("Player/Map");
        }

        BuildPill();

        foreach (var col in FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (col.CompareTag("Oasis"))
                WorldHintFloater.Attach(col.gameObject, TutorialStep.OasisRefill, "Stand in water to refill", maxRange: 30f, offset: 2.2f);
        }

        TutorialHints.OnCompleted += OnStepDone;
        TutorialHints.OnMissedTrickLanding += OnMissedLanding;
    }

    private void OnDestroy()
    {
        TutorialHints.OnCompleted -= OnStepDone;
        TutorialHints.OnMissedTrickLanding -= OnMissedLanding;
    }

    private void OnStepDone(TutorialStep step)
    {
        if (step == TutorialStep.TrickBoost) showSlopeTip = false;
        if (activeStep != step) return;
        finishFlash = 0.65f;
        cooldown = 2.2f;
        bg.color = DoneBg;
    }

    private void OnMissedLanding()
    {
        showSlopeTip = true;
        cooldown = 0f;
    }

    private void Update()
    {
        if (group == null || player == null || player.entityData == null) return;
        if (Time.timeScale == 0f || Dialogue.inDialogue) { group.alpha = 0f; return; }

        playTime += Time.deltaTime;

        if (finishFlash > 0f)
        {
            finishFlash -= Time.deltaTime;
            group.alpha = Mathf.Clamp01(finishFlash / 0.3f);
            if (finishFlash <= 0f) { activeStep = null; fade = 0f; bg.color = DefaultBg; }
            return;
        }

        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            fade = Mathf.MoveTowards(fade, 0f, Time.deltaTime * 5f);
            group.alpha = fade;
            return;
        }

        activeStep = PickNextStep();
        fade = Mathf.MoveTowards(fade, activeStep.HasValue ? 1f : 0f, Time.deltaTime * 5f);
        if (!activeStep.HasValue) { group.alpha = fade; return; }

        bg.color = DefaultBg;
        hintText.text = FormatHint(activeStep.Value);

        //-- gentle breathing on alpha + scale so it's noticeable without being in your face
        bool airCue = activeStep.Value == TutorialStep.Flip && !player.entityData.entChar.isGrounded;
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * (airCue ? 7f : 2.2f));
        group.alpha = fade * Mathf.Lerp(0.72f, 0.96f, wave);
        group.transform.localScale = Vector3.one * Mathf.Lerp(0.985f, airCue ? 1.04f : 1.015f, wave);
    }

    private TutorialStep? PickNextStep()
    {
        float maxW = player.entityData.water.GetMax();
        if (!TutorialHints.IsDone(TutorialStep.OasisRefill) && maxW > 0f && player.entityData.water.GetCurrent() / maxW < 0.4f)
            return TutorialStep.OasisRefill;
        if (showSlopeTip && !TutorialHints.IsDone(TutorialStep.TrickBoost)) return TutorialStep.TrickBoost;
        if (!TutorialHints.IsDone(TutorialStep.Slide) && Scoring.FindValue("lizard.move") >= 4) return TutorialStep.Slide;
        if (!TutorialHints.IsDone(TutorialStep.Flip) && (TutorialHints.IsDone(TutorialStep.Slide) || playTime >= 10f)) return TutorialStep.Flip;
        if (!TutorialHints.IsDone(TutorialStep.SteamDash) && (TutorialHints.IsDone(TutorialStep.Flip) || playTime >= 20f)) return TutorialStep.SteamDash;
        if (!TutorialHints.IsDone(TutorialStep.ExpandMap) && (playTime >= 30f || Scoring.FindValue("quests_started") > 0)) return TutorialStep.ExpandMap;
        return null;
    }

    private string FormatHint(TutorialStep step) => step switch
    {
        TutorialStep.Slide => $"Hold {Key(crouchAction, "Shift")} to slide",
        TutorialStep.Flip => !player.entityData.entChar.isGrounded
            ? $"Hold {Key(jumpAction, "Space")} to flip!"
            : $"{Key(jumpAction, "Space")} Jump, hold to flip",
        TutorialStep.TrickBoost => "Match the slope on landing!",
        TutorialStep.SteamDash => $"{Key(steamDashAction, "LMB")} Steam Dash",
        TutorialStep.ExpandMap => $"Hold {Key(mapAction, "Tab")} for big map",
        TutorialStep.OasisRefill => "Low water! Refill at an Oasis",
        _ => ""
    };

    private string Key(InputAction a, string fallback)
    {
        string s = a != null ? ButtonIcons.For(a, playerInput) : fallback;
        return $"<color=#FFE066>[{(string.IsNullOrEmpty(s) ? fallback : s)}]</color>";
    }

    private void BuildPill()
    {
        var pill = new GameObject("TutorialHintPill", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        pill.transform.SetParent(transform, false);

        group = pill.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        bg = pill.GetComponent<Image>();
        bg.sprite = TutorialHints.PillSprite();
        bg.type = Image.Type.Sliced;
        bg.color = DefaultBg;
        bg.raycastTarget = false;

        //-- upper-left third, clears both the minimap below and critter count above
        var rect = (RectTransform)pill.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.68f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(24f, 0f);

        pill.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(14, 14, 7, 7);
        var fit = pill.GetComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(pill.transform, false);
        hintText = textGo.GetComponent<TextMeshProUGUI>();
        if (font != null) hintText.font = font;
        hintText.fontSize = 16f;
        hintText.fontStyle = FontStyles.Bold;
        hintText.color = Color.white;
        hintText.alignment = TextAlignmentOptions.Left;
        hintText.raycastTarget = false;
    }
}
