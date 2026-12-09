using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

//-- floats a small hint bubble above an enemy or oasis and fades out once done
//-- https://docs.unity3d.com/ScriptReference/Bounds.Encapsulate.html
public class WorldHintFloater : MonoBehaviour
{
    private const float ReactionDuration = 1f;

    [SerializeField] private TutorialStep step;
    [SerializeField] private string label = "Shoot";
    [SerializeField] private string inputActionName = "";
    [SerializeField] private Sprite icon;
    [SerializeField] private float offset = 0.7f;
    [SerializeField] private float maxRange = 22f;
    [SerializeField, Tooltip("Bigger for things seen from far away, like the dragon's taunts")] private float size = 1f;

    private Player player;
    private PlayerInput playerInput;
    private InputAction action;
    private Renderer[] renderers;
    private Collider boundsCollider;
    private Transform canvasTransform;
    private CanvasGroup group;
    private Image bg;
    private TMP_Text text;
    private float alpha;
    private float finishTimer;
    private bool finishing;
    private bool tracksTutorial = true;
    private Func<bool> visibleWhen;
    private bool isReaction;
    private float reactionUntil;
    private Color labelColor = Color.white;

    public static WorldHintFloater Attach(GameObject target, TutorialStep? step, string label,
        string actionName = "", Sprite icon = null, float maxRange = 22f, float offset = 0.7f,
        Func<bool> visibleWhen = null, float size = 1f)
    {
        if (target == null || (step.HasValue && TutorialHints.IsDone(step.Value))) return null;
        foreach (var existing in target.GetComponents<WorldHintFloater>())
        {
            if (!existing.isReaction) return existing;
        }

        var f = target.AddComponent<WorldHintFloater>();
        f.step = step.GetValueOrDefault();
        f.tracksTutorial = step.HasValue;
        f.visibleWhen = visibleWhen;
        f.label = label;
        f.inputActionName = actionName;
        f.icon = icon;
        f.maxRange = maxRange;
        f.offset = offset;
        f.size = size;
        return f;
    }

    public static WorldHintFloater AttachReaction(GameObject target)
    {
        var floater = target.AddComponent<WorldHintFloater>();
        floater.isReaction = true;
        floater.tracksTutorial = false;
        floater.maxRange = 30f;
        floater.offset = 1.8f;
        return floater;
    }

    public void PlayReaction(string symbol, Color color)
    {
        if (label == symbol && Time.time < reactionUntil) return;

        label = symbol;
        labelColor = color;
        reactionUntil = Time.time + ReactionDuration;
        if (text != null)
        {
            text.text = label;
            text.color = labelColor;
        }
    }

    //-- change the text after it spawns, used for the dragon's taunts
    public void SetLabel(string value)
    {
        label = value;
        if (text != null) text.text = label;
    }

    private void Start()
    {
        if (tracksTutorial && TutorialHints.IsDone(step)) { Destroy(this); return; }

        player = FindAnyObjectByType<Player>();
        playerInput = player != null ? player.GetComponent<PlayerInput>() : null;
        if (playerInput != null && !string.IsNullOrEmpty(inputActionName))
            action = playerInput.actions.FindAction(inputActionName);

        renderers = GetComponentsInChildren<Renderer>();
        boundsCollider = GetComponent<Collider>();

        BuildCanvas();
        if (tracksTutorial) TutorialHints.OnCompleted += OnStepDone;
    }

    private void OnDisable() { if (canvasTransform != null) canvasTransform.gameObject.SetActive(false); }

    private void OnDestroy()
    {
        TutorialHints.OnCompleted -= OnStepDone;
        if (canvasTransform != null) Destroy(canvasTransform.gameObject);
    }

    private void OnStepDone(TutorialStep done)
    {
        if (done != step || finishing) return;
        finishing = true;
        finishTimer = 0.35f;
        if (bg != null) bg.color = new Color(0.16f, 0.55f, 0.3f, 0.9f);
    }

    private void LateUpdate()
    {
        if (canvasTransform == null || player == null) return;

        if (finishing)
        {
            finishTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(finishTimer / 0.35f);
            group.alpha = t;
            canvasTransform.localScale = Vector3.one * (0.018f * size * (1f + (1f - t) * 0.25f));
            UpdatePose();
            if (finishTimer <= 0f) Destroy(this);
            return;
        }

        bool shouldShow = ShouldShow();
        alpha = isReaction
            ? (shouldShow ? Mathf.Clamp01((reactionUntil - Time.time) / 0.15f) : 0f)
            : Mathf.MoveTowards(alpha, shouldShow ? 1f : 0f, Time.deltaTime * 6f);
        group.alpha = alpha;
        bool visible = alpha > 0.01f;
        if (canvasTransform.gameObject.activeSelf != visible) canvasTransform.gameObject.SetActive(visible);
        if (!visible) return;

        if (action != null)
            text.text = $"<color=#FFE066>[{ButtonIcons.For(action, playerInput)}]</color> {label}";

        UpdatePose();
    }

    private bool ShouldShow()
    {
        if (Dialogue.inDialogue || Time.timeScale == 0f || (visibleWhen != null && !visibleWhen())) return false;
        if (isReaction && Time.time >= reactionUntil) return false;
        Vector3 center = TryGetBounds(out Bounds b) ? b.center : transform.position;
        return Vector3.Distance(player.transform.position, center) <= maxRange;
    }

    private void UpdatePose()
    {
        if (Camera.main is not Camera cam) return;
        Vector3 pos = TryGetBounds(out Bounds b)
            ? new Vector3(b.center.x, b.max.y + offset, b.center.z)
            : transform.position + Vector3.up * offset;

        pos += cam.transform.up * (Mathf.Sin(Time.time * Mathf.PI) * 0.1f);
        Quaternion rotation = cam.transform.rotation;
        if (isReaction)
        {
            float elapsed = ReactionDuration - (reactionUntil - Time.time);
            float wobble = 16f * Mathf.Sin(elapsed * 20f) * Mathf.Clamp01(1f - elapsed * 2.5f);
            rotation *= Quaternion.Euler(0f, 0f, wobble);
        }
        canvasTransform.SetPositionAndRotation(pos, rotation);
    }

    //-- combine all child mesh bounds so multi-part models like the spider dont clip the bubble
    private bool TryGetBounds(out Bounds b)
    {
        bool found = false;
        b = default;
        if (renderers != null)
        {
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled || r.gameObject.layer == 7 || r is ParticleSystemRenderer) continue;
                if (!found) { b = r.bounds; found = true; }
                else b.Encapsulate(r.bounds);
            }
        }
        if (found) return true;
        if (boundsCollider != null) { b = boundsCollider.bounds; return true; }
        return false;
    }

    private void BuildCanvas()
    {
        //-- unparented so scaled props (like 100x fbx) dont distort the bubble
        var go = new GameObject(isReaction ? $"ReactionFloater_{name}" : $"HintFloater_{name}", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        canvasTransform = go.transform;
        group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        ((RectTransform)go.transform).localScale = Vector3.one * (0.018f * size);

        var pill = new GameObject("Pill", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        pill.transform.SetParent(go.transform, false);
        bg = pill.GetComponent<Image>();
        bg.sprite = TutorialHints.PillSprite();
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.08f, 0.09f, 0.12f, 0.84f);
        bg.raycastTarget = false;

        var layout = pill.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 8, 8);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        var fit = pill.GetComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (icon != null)
        {
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconGo.transform.SetParent(pill.transform, false);
            var img = iconGo.GetComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var le = iconGo.GetComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 28f;
        }

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(pill.transform, false);
        text = textGo.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = isReaction ? 34f : 22f;
        text.fontStyle = FontStyles.Bold;
        text.color = labelColor;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;

        go.SetActive(false);
    }
}
