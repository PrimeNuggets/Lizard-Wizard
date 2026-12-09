using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public sealed class LizardAnimation : MonoBehaviour
{
    private const float BoostFieldOfView = 9f; //-- how much the camera zooms out while boosting
    //-- how fast each crawl clip moves at 1x speed, before the model's scale. the fast one takes longer steps
    private const float CrawlClipSpeed = 2.4f;
    private const float CrawlFastClipSpeed = 4.2f;
    private const float MaxCrawlPlayback = 1.15f; //-- keep legs at a natural pace even as walk speed covers more ground
    public const float SpinCommitProgress = 0.1f; //-- about 60 degrees into the flip. let go before this and it just cancels
    private const float SpinSettleSpeed = 0.45f; //-- how fast he drifts back upright after letting go
    private const float CrawlRootClearance = 0.055f; //-- gap between his belly and the sand
    private const float CrawlHalfLength = 0.25f; //-- half his body length, used to tilt him on slopes

    [SerializeField] private Animator animator;
    [SerializeField, Tooltip("On: Surf while idle, Sprawl while sliding.\nOff reverses them.")]
    private bool swapIdleAndSlideAnimations = true; //Since this applies to the lizard specifically, I'll keep this here.
    [SerializeField] private Material landingDustMaterial;
    [Header("Hover Glow")]
    [SerializeField, Tooltip("See-through particle material for the cloud under his feet while sliding")] private Material hoverGlowMaterial;
    [SerializeField, ColorUsage(true, true)] private Color hoverGlowColor = new Color(0.08f, 0.32f, 0.95f, 1f);
    [SerializeField, Min(0f), Tooltip("Cloud puffs per second, more = thicker cloud")] private float hoverGlowRate = 70f;
    [SerializeField, Min(0.1f), Tooltip("Scales the whole cloud")] private float hoverCloudSize = 1f;
    [SerializeField, Range(0f, 1f), Tooltip("How solid the cloud looks, 1 = fully solid")] private float hoverCloudOpacity = 0.9f;
    [Header("Tail Swing")]
    [SerializeField, Range(0f, 2f), Tooltip("How much the tail reacts to turning, jumping and landing on top of the animations. 0 = off")] private float tailSwing = 1f;
    [SerializeField, Range(1f, 6f), Tooltip("How fast the tail catches up, lower = floppier")] private float tailStiffness = 3f;
    [Header("Tumble")]
    [SerializeField, Tooltip("Lizard_XEyes model. Dazed X eyes he gets while he tumbles")] private GameObject xEyesModel;
    [SerializeField, Min(0f), Tooltip("How long the X eyes stay on after he hits the ground")] private float xEyesTime = 0.8f;

    private CharacterController character;
    private Player player;
    private InputAction jumpAction;
    private bool completedFlip;
    private bool ignoreCurrentSpin;
    private ParticleSystem landingDust;
    private Camera playerCamera;
    private float boostFieldOfViewOffset;
    private Transform hoverAura;
    private Renderer hoverAuraRenderer;
    private TrailRenderer hoverTrail;
    private Light hoverLight;
    private float hoverBlend;
    private float visualRestY;
    private bool hasVisualRestY;
    private Transform footL;
    private Transform footR;
    private bool wasHurt;
    private readonly Transform[] tail = new Transform[8];
    private readonly Vector2[] tailBend = new Vector2[8]; //-- x = side to side, y = up/down, in degrees
    private readonly Vector2[] tailBendSpeed = new Vector2[8];
    private float tailWeight = 1f;
    private float lastYaw;
    private float lastFallSpeed;
    private bool tailWasGrounded = true;
    private float spinSettleAt = -1f;
    private float tumbleUntil;
    private float xEyesUntil;
    private SkinnedMeshRenderer xEyes;
    //-- true while the botched landing roll plays, so the landing delay can't yank him back into the air pose
    public bool IsTumbling => Time.time < tumbleUntil;
    [NonSerialized] public float spinProgress;

    private void Awake()
    {
        character = GetComponent<CharacterController>();
        player = GetComponent<Player>();
        playerCamera = GetComponentInChildren<Camera>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        var input = GetComponent<PlayerInput>();
        if (input != null) jumpAction = input.actions.FindAction("Player/Jump");
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Foot_L") footL = t;
            else if (t.name == "Foot_R") footR = t;
            else if (t.name.StartsWith("Tail_") && int.TryParse(t.name.Substring(5), out int n) && n >= 1 && n <= tail.Length) tail[n - 1] = t;
        }
        CreateXEyes();
    }

    private void LateUpdate()
    {
        if (animator == null || !animator.isInitialized) return;
        Entity data = player != null ? player.entityData : null;
        bool boosting = player != null && player.IsTrickBoosting;
        animator.SetFloat("SwapClips", swapIdleAndSlideAnimations || boosting ? 1f : 0f);
        UpdateBoostFieldOfView(boosting);

        //-- crawl vs slide. without the speed ramp it just goes by speed like before
        float groundSpeed = GroundSpeed(data);
        bool sliding = boosting || (data != null && (data.useSpeedRamp ? data.slideMode : groundSpeed > 0.5f));
        animator.SetBool("Sliding", sliding);
        //-- faster crawl blends into longer strides first, then plays faster so the feet don't skate
        float scale = Mathf.Max(0.01f, animator.transform.lossyScale.x);
        float clipSpeed = groundSpeed / scale;
        float stride = Mathf.InverseLerp(CrawlClipSpeed, CrawlFastClipSpeed * 1.4f, clipSpeed); //-- fully long steps a bit past the fast clip's own speed
        animator.SetFloat("CrawlBlend", stride, 0.15f, Time.deltaTime);
        float strideSpeed = Mathf.Lerp(CrawlClipSpeed, CrawlFastClipSpeed, animator.GetFloat("CrawlBlend"));
        animator.SetFloat("CrawlSpeed", Mathf.Clamp(clipSpeed / strideSpeed, 0.3f, MaxCrawlPlayback));
        UpdateHoverGlow(data, sliding, groundSpeed);

        //-- flinch on the Hit layer the moment he gets hurt, it adds on top of whatever he's doing
        bool hurt = data != null && data.IsHurt;
        if (hurt && !wasHurt) animator.SetTrigger("Hit");
        wasHurt = hurt;

        //-- Hold jump in the air = backflip (Spin state)
        bool canSpin = !boosting && !character.isGrounded && (data == null || data.ctrl);
        if (canSpin) SampleSpinProgress();
        //-- letting go doesn't snap him upright anymore. he slows down, drifts to the next upright point and holds there,
        //-- so letting go too late or too low means he hits the ground crooked and tumbles. a quick tap still cancels like before
        bool holdingJump = jumpAction != null && jumpAction.IsPressed();
        bool committed = canSpin && GetAnimationState().IsName("Base Layer.Spin") && spinProgress >= SpinCommitProgress;
        if (holdingJump || !committed) spinSettleAt = -1f;
        else if (spinSettleAt < 0f) spinSettleAt = Mathf.Ceil(spinProgress * 2f) / 2f; //-- 2 flips per loop, upright every 0.5
        float spinSpeed = spinSettleAt < 0f ? 1f : (spinProgress < spinSettleAt ? SpinSettleSpeed : 0f);
        animator.SetFloat("SpinSpeed", spinSpeed);
        //-- stop after 1 full flip so you land upright even if you keep holding jump
        animator.SetBool("Spinning", canSpin && !completedFlip && (holdingJump || committed));
        UpdateTailSwing();
        if (xEyes != null) xEyes.enabled = Time.time < xEyesUntil;

        //-- TODO: count flips (each whole normalizedTime = 1 flip) and send to Scoring
        //-- TODO: blend Tuck up to 1 for a moment before Spin so it curls up first

        //-- Rotation functionality moved to Entity.cs AlignToGround()
    }

    //-- PlayJump() moved to Entity.cs

    private AnimatorStateInfo GetAnimationState()
    {
        if (animator == null || !animator.isInitialized) return default;
        return animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);
    }

    //-- Spin clip is 2 flips per loop (1s each), so 0.5 = one full flip and 1 = two
    public void SampleSpinProgress()
    {
        spinProgress = 0f;
        AnimatorStateInfo state = GetAnimationState();
        if (!state.IsName("Base Layer.Spin"))
        {
            ignoreCurrentSpin = false;
            return;
        }
        if (ignoreCurrentSpin) return;
        spinProgress = state.normalizedTime;
    }

    //-- Player calls this on landing. true = landed a full flip
    public bool ConsumeCleanTrickLanding()
    {
        SampleSpinProgress();
        completedFlip = spinProgress >= 1f;
        bool clean = completedFlip;
        ResetTrick();
        return clean;
    }

    public void ResetTrick()
    {
        completedFlip = false;
        ignoreCurrentSpin = GetAnimationState().IsName("Base Layer.Spin");
    }

    public void PlayTrickLanding(Vector3 direction)
    {
        animator.SetBool("Spinning", false);
        animator.SetBool("Grounded", true);
        animator.SetFloat("SwapClips", 1f);
        animator.CrossFadeInFixedTime("Base Layer.Slide", 0.07f);

        if (landingDustMaterial == null) return;
        if (landingDust == null) CreateLandingDust();

        Bounds bounds = character.bounds;
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y + 0.13f, bounds.center.z);
        landingDust.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(-direction + Vector3.up * 0.25f));
        landingDust.Play();
        landingDust.Emit(22);
    }

    //-- botched trick landing: he eats sand, rolls once and pops back up into the slide
    public void PlayTumble(Vector3 direction)
    {
        animator.SetBool("Spinning", false);
        animator.SetBool("Grounded", true);
        animator.CrossFadeInFixedTime("Base Layer.Tumble", 0.12f); //-- a bit softer so a crooked landing doesn't snap into the roll
        tumbleUntil = Time.time + 1.1f; //-- clip is 1.2s and starts leaving at 0.92 of it
        xEyesUntil = Time.time + xEyesTime;

        if (landingDustMaterial == null) return;
        if (landingDust == null) CreateLandingDust();
        Bounds bounds = character.bounds;
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y + 0.1f, bounds.center.z);
        Vector3 back = direction.sqrMagnitude > 0.0001f ? -direction.normalized : -transform.forward;
        landingDust.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(back + Vector3.up * 0.4f));
        landingDust.Play();
        landingDust.Emit(30);
    }

    //-- tail swing on top of whatever clip is playing. turning swings it out the other way, going up drags it down,
    //-- falling floats it up and landing flicks it. springs get softer toward the tip so it ripples instead of moving as a stick
    private void UpdateTailSwing()
    {
        if (tail[0] == null || tail[tail.Length - 1] == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        Transform body = animator.transform;
        Vector3 flat = Vector3.ProjectOnPlane(body.forward, Vector3.up);
        float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        float turnRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;

        bool grounded = character.isGrounded;
        float upSpeed = character.velocity.y;
        float landKick = grounded && !tailWasGrounded ? Mathf.Clamp(-lastFallSpeed * 25f, 0f, 260f) : 0f;
        tailWasGrounded = grounded;
        lastFallSpeed = upSpeed;

        //-- flips and the tumble already throw the tail around, so back off there
        AnimatorStateInfo state = GetAnimationState();
        bool ownTail = state.IsName("Base Layer.Spin") || state.IsName("Base Layer.Tumble");
        tailWeight = Mathf.MoveTowards(tailWeight, ownTail ? 0f : 1f, dt * 5f);

        float side = Mathf.Clamp(-turnRate * 0.09f, -32f, 32f);
        float lift = grounded ? 0f : Mathf.Clamp(-upSpeed * 3.5f, -22f, 22f);
        Vector2 target = new Vector2(side, lift) * (tailSwing * tailWeight / tail.Length);

        int last = tail.Length - 1;
        for (int i = 0; i <= last; i++)
        {
            float along = (float)i / last;
            float w = 2f * Mathf.PI * tailStiffness * Mathf.Lerp(1.5f, 0.6f, along);
            if (landKick > 0f) tailBendSpeed[i].y += landKick * (0.4f + along) * tailSwing * tailWeight / tail.Length;
            for (int step = 0; step < 2; step++)
            {
                float h = dt * 0.5f;
                Vector2 accel = w * w * (target - tailBend[i]) - 2f * 0.45f * w * tailBendSpeed[i];
                tailBendSpeed[i] += accel * h;
                tailBend[i] += tailBendSpeed[i] * h;
            }

            //-- lift axis comes from where this piece points right now, after the pieces above it already moved
            Transform seg = tail[i];
            Vector3 dir = i < last ? tail[i + 1].position - seg.position : seg.position - tail[i - 1].position;
            Vector3 liftAxis = Vector3.Cross(dir, body.up);
            if (liftAxis.sqrMagnitude < 1e-8f) continue;
            seg.rotation = Quaternion.AngleAxis(tailBend[i].x, body.up) * Quaternion.AngleAxis(tailBend[i].y, liftAxis.normalized) * seg.rotation;
        }
    }

    //-- X eyes are their own small mesh skinned to the Head bone. it gets bound to his bones by name so it sits right on
    //-- the eyeballs, white cap over the pupil + black X on top. hidden until he tumbles
    private void CreateXEyes()
    {
        if (xEyesModel == null || animator == null) return;
        SkinnedMeshRenderer source = xEyesModel.GetComponentInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer body = null;
        foreach (SkinnedMeshRenderer r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name == "Body") body = r;
        }
        if (source == null || body == null) return;

        var bones = new Dictionary<string, Transform>();
        foreach (Transform t in animator.GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);
        var mapped = new Transform[source.bones.Length];
        for (int i = 0; i < mapped.Length; i++)
        {
            if (source.bones[i] == null || !bones.TryGetValue(source.bones[i].name, out mapped[i])) return;
        }

        var go = new GameObject("XEyes");
        go.transform.SetParent(body.transform.parent, false);
        go.transform.SetLocalPositionAndRotation(body.transform.localPosition, body.transform.localRotation);
        go.transform.localScale = body.transform.localScale;
        xEyes = go.AddComponent<SkinnedMeshRenderer>();
        xEyes.sharedMesh = source.sharedMesh;
        xEyes.bones = mapped;
        xEyes.rootBone = body.rootBone;
        xEyes.localBounds = body.localBounds;
        xEyes.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Material skin = body.sharedMaterial;
        Color tint = skin != null && skin.HasProperty("_BaseColor") ? skin.GetColor("_BaseColor") : Color.white;
        xEyes.sharedMaterials = new[]
        {
            XEyesMaterial(skin, new Color(0.89f, 0.88f, 0.85f) * tint), //-- same white as his eyeballs in the skin texture
            XEyesMaterial(skin, new Color(0.03f, 0.025f, 0.03f)),
        };
        xEyes.enabled = false;
    }

    private static Material XEyesMaterial(Material skin, Color color)
    {
        var m = skin != null ? new Material(skin) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.name = "XEyes";
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 1f));
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
        if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0f); //-- an outline would draw a ring around the cap
        return m;
    }

    private static float GroundSpeed(Entity data)
    {
        if (data == null) return 0f;
        Vector3 move = data.GetSpeed();
        move.y = 0f;
        return move.magnitude;
    }

    //-- blue hover spell under his feet while he surfs, plus a short trail behind it
    private void UpdateHoverGlow(Entity data, bool sliding, float groundSpeed)
    {
        if (hoverGlowMaterial == null || footL == null || footR == null) return;
        if (hoverAura == null) CreateHoverGlow();

        AnimatorStateInfo state = GetAnimationState();
        bool popping = state.IsName("Base Layer.CrawlToSlide");
        bool hovering = character.isGrounded && (data == null || !data.IsHitPaused)
            && (state.IsName("Base Layer.Slide") || (popping && state.normalizedTime > 0.45f));

        hoverBlend = Mathf.MoveTowards(hoverBlend, hovering ? 1f : 0f, Time.deltaTime * (hovering ? 10f : 8f));
        bool active = hoverBlend > 0.005f;

        //-- Entity rotates visualRoot/animator, not the root Player transform
        Transform visual = data != null && data.visualRoot != null ? data.visualRoot : (animator != null ? animator.transform : transform);
        if (!hasVisualRestY) { visualRestY = visual.localPosition.y; hasVisualRestY = true; }
        //-- lift him a little off the sand while hovering so his feet sit on top of the hover spell
        Vector3 visPos = visual.localPosition;
        visPos.y = visualRestY + 0.08f * hoverBlend;

        //-- on a fast uphill dash, keep him from sinking into the slope
        //-- https://discussions.unity.com/t/walking-down-slopes-and-positioning-char-with-raycast/403805
        if (!sliding && data != null && !data.jumped && groundSpeed > data.speed.GetCurrent() * 1.1f)
        {
            Bounds bounds = character.bounds;
            if (Physics.Raycast(bounds.center, Vector3.down, out RaycastHit hit,
                    bounds.extents.y + data.groundProbeDist, data.groundLayer, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(hit.normal, Vector3.up) <= character.slopeLimit)
            {
                float slopePitch = Vector3.ProjectOnPlane(visual.forward, hit.normal).normalized.y;
                float pitchClearance = Mathf.Abs(slopePitch - visual.forward.y) * CrawlHalfLength;
                float lift = hit.point.y + CrawlRootClearance + pitchClearance - transform.position.y;
                visPos.y = Mathf.Max(visPos.y, visualRestY + lift);
            }
        }
        visual.localPosition = visPos;

        Vector3 up = visual.up;
        Quaternion rot = visual.rotation;

        Vector3 mid = (footL.position + footR.position) * 0.5f;
        mid.y = character.bounds.min.y - 0.015f;
        float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.03f;

        hoverAura.SetPositionAndRotation(mid, rot);
        hoverAura.localScale = new Vector3(0.2f, 0.1f, 0.48f) * (hoverCloudSize * hoverBlend * pulse);
        hoverAuraRenderer.enabled = active;

        hoverTrail.transform.position = mid;
        hoverTrail.emitting = hovering;

        //-- small glow on the sand under the hover spell, kept low so it doesnt light up his legs
        hoverLight.transform.position = mid + up * 0.015f;
        hoverLight.intensity = hoverBlend * 1.15f * hoverCloudOpacity;
        hoverLight.enabled = active;
    }

    private void CreateHoverGlow()
    {
        Color cyan = Color.Lerp(hoverGlowColor, new Color(0.04f, 0.85f, 1f, 1f), 0.8f);
        Color core = Color.Lerp(cyan, Color.white, 0.65f);

        Shader auraShader = Shader.Find("LizardWizard/HoverAura");
        Material auraMat = auraShader != null
            ? MakeAuraMaterial(auraShader, core, new Color(cyan.r, cyan.g, cyan.b, 0.78f))
            : MakeHoverMaterial(MakeTrailTexture(), new Color(cyan.r, cyan.g, cyan.b, 0.78f));

        //-- the hover spell itself
        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "Hover Aura";
        Destroy(orb.GetComponent<Collider>());
        hoverAura = orb.transform;
        hoverAura.SetParent(transform, false);
        hoverAuraRenderer = orb.GetComponent<Renderer>();
        hoverAuraRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        hoverAuraRenderer.receiveShadows = false;
        hoverAuraRenderer.sharedMaterial = auraMat;
        hoverAuraRenderer.enabled = false;

        //-- short trail behind his feet
        var trailGo = new GameObject("Hover Trail");
        trailGo.transform.SetParent(transform, false);
        hoverTrail = trailGo.AddComponent<TrailRenderer>();
        hoverTrail.sharedMaterial = MakeHoverMaterial(MakeTrailTexture(), new Color(cyan.r, cyan.g, cyan.b, 0.3f * hoverCloudOpacity));
        hoverTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        hoverTrail.receiveShadows = false;
        hoverTrail.time = 0.14f;
        hoverTrail.minVertexDistance = 0.04f;
        hoverTrail.alignment = LineAlignment.View;
        hoverTrail.emitting = false;
        hoverTrail.widthMultiplier = 0.12f * hoverCloudSize;
        hoverTrail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));

        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(core, 0f), new GradientColorKey(cyan, 1f) },
            new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        hoverTrail.colorGradient = grad;

        var lightGo = new GameObject("Hover Light");
        lightGo.transform.SetParent(transform, false);
        hoverLight = lightGo.AddComponent<Light>();
        hoverLight.type = LightType.Point;
        hoverLight.color = cyan;
        hoverLight.range = 0.52f * hoverCloudSize;
        hoverLight.intensity = 0f;
        hoverLight.enabled = false;
    }

    private static Material MakeAuraMaterial(Shader shader, Color core, Color outer)
    {
        var mat = new Material(shader);
        mat.SetColor("_CoreColor", core);
        mat.SetColor("_OuterColor", outer);
        mat.SetFloat("_Falloff", 0.42f);
        return mat;
    }

    private Material MakeHoverMaterial(Texture2D tex, Color tint)
    {
        var mat = new Material(hoverGlowMaterial);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_Cull", 0f);
        mat.renderQueue = 3000;
        return mat;
    }

    //-- faded strip texture for the trail
    private static Texture2D MakeTrailTexture()
    {
        const int w = 8, h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Hover Trail" };
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float s = Mathf.Sin((y + 0.5f) / h * Mathf.PI);
            var col = new Color32(255, 255, 255, (byte)(s * s * 255f));
            for (int x = 0; x < w; x++) pixels[y * w + x] = col;
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    //-- zoom the camera out a bit while boosting
    private void UpdateBoostFieldOfView(bool boosting)
    {
        if (playerCamera == null || playerCamera.orthographic) return;
        float nextOffset = Mathf.MoveTowards(boostFieldOfViewOffset, boosting ? BoostFieldOfView : 0f,
            (boosting ? 75f : 40f) * Time.deltaTime);
        playerCamera.fieldOfView += nextOffset - boostFieldOfViewOffset;
        boostFieldOfViewOffset = nextOffset;
    }

    //-- OnDisable() functionality move to Entity.cs Disable(), this one just undoes the boost zoom + trick state
    private void OnDisable()
    {
        if (playerCamera != null) playerCamera.fieldOfView -= boostFieldOfViewOffset;
        boostFieldOfViewOffset = 0f;
        ResetTrick();
    }

    //-- sand puff for trick landings, made once the first time we need it
    //-- TODO: bigger puff on crash
    private void CreateLandingDust()
    {
        var dust = new GameObject("Trick Landing Dust");
        dust.transform.SetParent(transform, false);
        landingDust = dust.AddComponent<ParticleSystem>();
        landingDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = landingDustMaterial;

        var main = landingDust.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.45f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.43f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.46f);
        main.startColor = new Color(0.92f, 0.74f, 0.48f, 0.8f);
        main.maxParticles = 32;

        var emission = landingDust.emission;
        emission.enabled = false;
        var shape = landingDust.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.14f;
        shape.angle = 37f;

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        var color = landingDust.colorOverLifetime;
        color.enabled = true;
        color.color = fade;
    }
}
