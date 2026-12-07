using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using static DebugHandler;

[CreateAssetMenu(fileName = "Entity", menuName = "Scriptable Objects/Entity")]
public class Entity : ScriptableObject
{
    [Serializable]
    public class Stat
    {
        private bool initialized = false;
        float current;
        [SerializeField] float max;
        public float GetCurrent([CallerFilePath] string file = "",
            [CallerLineNumber] int line = 0)
        {
            if (!initialized) //Reference Entity.Initialize() in Start/Awake method before using
            {
                Debug.LogWarning($"{System.IO.Path.GetFileName(file)}:{line}\nGetCurrent(): Stats never initialized");
            }
            return current;
        }
        public float GetMax()
        {
            return max;
        }
        public void Set(float value, bool max = false)
        {
            if (!max)
            {
                float minimum = GetMax() < 0f ? GetMax() : 0f;
                float maximum = GetMax() >= 0f ? GetMax() : 0f;
                current = Mathf.Clamp(value, minimum, maximum);
            }
            else
            {
                this.max = value;
            }
        }
        public void Initialize(float current, [CallerFilePath] string file = "",
            [CallerLineNumber] int line = 0)
        {
            if (initialized)
            {
                Debug.LogWarning($"{System.IO.Path.GetFileName(file)}:{line}\nThis stat has already been initialized.\nAborting Method");
                return;
            }
            Set(current);
            initialized = true;
        }
    }
    public enum StateTypes // Sets what physics should be used based on the lizard's current animation. Will also help with future additions like stealth.
    {
        Unchanged,
        Standing,
        Crouching,
        Air,
        LyingDown,
        Diving,
    }
    public enum MoveTypes
    {
        Unchanged,
        Idling,
        Attacking,
        Guarding,
        Hurt,
    }
    //===================================================
    //Serializable Variables
    //===================================================
    [Header("Stats")]
    public Stat health;
    [Tooltip("Effectively Mana")] public Stat water;
    public Stat speed;
    public Stat jumpHeight;

    [Tooltip("Hits still do damage but don't knock it back or stun it. For big enemies like the dragon")] public bool superArmor;

    //-- crawl at a light push, hold a full push and it builds up into the slide
    [Header("Speed Ramp")]
    [Tooltip("Off = full speed right away like before")] public bool useSpeedRamp;
    [Tooltip("Crawl speed at a light push (x) and a full push (y)")] public Vector2 crawlSpeed = new Vector2(0.35f, 1f);
    [Tooltip("How fast the crawl gets right before it switches to the slide")] public float crawlChargeSpeed = 1.5f;
    [Min(0.1f), Tooltip("Seconds of full push before it switches to the slide")] public float slideChargeTime = 0.75f;
    [Range(0.1f, 1f)] public float fullPushTilt = 0.9f;
    [Min(0f)] public float crawlAcceleration = 4f;
    [Min(0f)] public float slideAcceleration = 30f;

    [Header("Sound")]
    public NoiseChannel noiseChannel;

    [Header("Surface Alignment")]
    public LayerMask groundLayer = ~0;
    public float groundProbeDist = 0.3f;
    [Min(0f)] public float groundSnapDistance; //-- 0 = off. keeps sliding downhill stuck to the ground
    [Min(0f)] public float modelTurnSpeed = 540f;
    [Min(0f)] public float modelTurnSmoothing; //-- 0 = off. eases the model's tilt so it doesn't snap on bumpy ground
    [Min(0f)] public float groundContactDelay = 0.08f;

    //===================================================
    //Non-Serializable Variables
    //===================================================
    [NonSerialized] public bool grounded = false;
    [NonSerialized] public bool crouched = false;
    [NonSerialized] public bool ctrl = false; //Whether the entity is in control of their own actions
    private readonly Movement.Physics physics = new Movement.Physics();
    [NonSerialized] public UnityEngine.Vector3 momentum;
    [NonSerialized] public UnityEngine.Vector3 storedMomentum;
    [NonSerialized] public UnityEngine.Vector3 velocity;
    [NonSerialized] public GameObject entObj;
    [NonSerialized] public CharacterController entChar;
    [NonSerialized] public StateTypes stateType = StateTypes.Standing;
    [NonSerialized] public StateTypes prevStateType = StateTypes.Standing;
    bool stateTypeChanged = false;
    [NonSerialized] public MoveTypes moveType = MoveTypes.Idling;
    [NonSerialized] public MoveTypes prevMoveType = MoveTypes.Idling;
    bool moveTypeChanged = false;
    private Aspect aspect;
    [NonSerialized] public Transform visualRoot;
    private UnityEngine.Vector3 facingDir;
    private UnityEngine.Vector3 GroundNormal;
    private UnityEngine.Vector3 LastGroundNormal;
    private char LastState;
    protected bool initialized = false;
    [NonSerialized] public Animator animator;
    private float groundedTime;
    [NonSerialized] public bool attackFacingLocked;
    private bool hurtActive;
    private float pauseRemaining;
    private float recoveryRemaining;
    private UnityEngine.Vector3 pendingKnockback;
    private bool hitPaused;
    private float animatorSpeed = 1f;
    public bool jumped { get; private set; } = false;
    [NonSerialized] public bool invulnerable = false;
    [NonSerialized] public float slideCharge; //-- 0 = crawling, 1 = sliding
    [NonSerialized] public bool slideMode;
    //===================================================
    //TrapManager Plugin - Xavier
    //===================================================
    public class StatusEffects
    {
        public bool onFire;
        public bool onPoison;
    }
    [NonSerialized] public StatusEffects status;

    public bool IsHurt => hurtActive;
    public bool IsHitPaused => hitPaused;

    public void Initialize(GameObject obj, Transform model = null)
    {
        InitializeStats();
        ctrl = true;
        entObj = obj;
        entChar = entObj.GetComponent<CharacterController>();
        aspect = entObj.GetComponent<Aspect>();
        visualRoot = model != null ? model.transform : entObj.transform;
        facingDir = UnityEngine.Vector3.ProjectOnPlane(
            visualRoot.forward,
            UnityEngine.Vector3.up
        );
        try
        {
            animator = entObj.GetComponentInChildren<Animator>();
        }
        catch
        {
            Debug.LogWarning("No animator was found under the object: " + entObj.name); //Occurs so that unity doesn't treat this as a fatal error
        }
        attackFacingLocked = false;
        ResetHurt();
        initialized = true;
    }
    public void InitializeStats()
    {
        health.Initialize(health.GetMax());
        water.Initialize(water.GetMax() / 2);
        speed.Initialize(speed.GetMax());
        jumpHeight.Initialize(jumpHeight.GetMax());
    }
    public void BeginTick() //reference in every entity's fixed update method
    {
        stateTypeChanged = false;
        moveTypeChanged = false;

        prevStateType = stateType;
        prevMoveType = moveType;
    }
    public void AfterTick()
    {
        if (hitPaused) return;
        AlignToGround(Time.deltaTime);
    }
    public void Disable()
    {
        groundedTime = 0f;
        attackFacingLocked = false;
        slideCharge = 0f;
        slideMode = false;
        ResetHurt();

        if (animator == null || !animator.isInitialized) return;
        animator.SetFloat("Speed", 0f);
        animator.SetBool("Grounded", false);
        animator.ResetTrigger("Jump");
    }

    public Vector3 GetLookDir(Camera cam = null, Transform ret = null)
    {
        if (cam != null && ret != null) return (ret.position - cam.transform.position).normalized;
        return visualRoot.forward;
    }
    //OKAY SO i separated getting ground normals out and realized this is gonna be on every entity
    //which is, uh, maybe a few raycasts per frame. apparently first 100 raycasts per frame are basically free cpu wise
    //so! if performance starts suffering, or if you wanna make this bitch more efficient for the toasters among us
    //make this thing memoized, as in if it already ran this frame just throw the shit it already calculated and skip the raycast
    //--vv
    public Vector3 GetGroundNormal()
    {
        UnityEngine.Vector3 normal = UnityEngine.Vector3.up;
        if (grounded)
        {
            Bounds bounds = entChar.bounds;
            float dist = bounds.extents.y + groundProbeDist;

            bool foundGround = UnityEngine.Physics.Raycast(
                bounds.center,
                UnityEngine.Vector3.down,
                out RaycastHit hit,
                dist,
                groundLayer,
                QueryTriggerInteraction.Ignore
            );

            Debug.DrawRay(
                bounds.center,
                UnityEngine.Vector3.down * (bounds.extents.y + groundProbeDist),
                foundGround ? Color.darkGreen : Color.red
            );

            if (foundGround)
            {
                normal = hit.normal;
                Debug.DrawRay(hit.point, normal * 0.5f);
            }

        }
        return normal;
    }
    public void AlignToGround(float deltaTime)
    {
        if (visualRoot == null)
        {
            Debug.LogError("AlignToGround: Entity Data references no GameObject");
            return;
        }

        UnityEngine.Vector3 movement = momentum + storedMomentum + velocity;
        movement.y = 0;

        if (movement.sqrMagnitude > 0.0001f)
        {
            facingDir = movement.normalized;
        }
        if (animator != null)
        {
            groundedTime = grounded ? groundedTime + deltaTime : 0f;
            animator.SetBool("Grounded", grounded && groundedTime >= groundContactDelay);
            animator.SetFloat("Speed", movement.magnitude);
        }

        Vector3 normal = GetGroundNormal();
        //-- don't tilt up walls, only slopes we can walk on
        if (entChar != null && Vector3.Angle(normal, Vector3.up) > entChar.slopeLimit) normal = Vector3.up;
        UnityEngine.Vector3 forward = UnityEngine.Vector3.ProjectOnPlane(facingDir, normal);
        if (!VerifyVector(forward)) return;

        UnityEngine.Quaternion target = UnityEngine.Quaternion.LookRotation(forward, normal);
        //-- framerate independent smoothing, then RotateTowards below still caps the turn speed
        if (modelTurnSmoothing > 0f)
        {
            float blend = 1f - Mathf.Exp(-deltaTime / modelTurnSmoothing);
            target = UnityEngine.Quaternion.Slerp(visualRoot.rotation, target, blend);
        }

        visualRoot.rotation = UnityEngine.Quaternion.RotateTowards(
            visualRoot.rotation,
            target,
            modelTurnSpeed * deltaTime
        );
    }
    public void ApplyMove(UnityEngine.Vector2 move, bool jumped, Transform moveRef = null, Vector3 extraVelocity = default)
    {
        //Setup Input
        Transform reference = moveRef == null ? entObj.transform : moveRef;
        UnityEngine.Vector3 fwd = UnityEngine.Vector3.ProjectOnPlane(reference.forward, UnityEngine.Vector3.up).normalized;
        UnityEngine.Vector3 right = UnityEngine.Vector3.Cross(UnityEngine.Vector3.up, fwd);
        UnityEngine.Vector3 direction = right * move.x + fwd * move.y;


        LastGroundNormal = GroundNormal;
        GroundNormal = GetGroundNormal();
        float dt = Time.deltaTime;
        grounded = entChar.isGrounded;
        if (TickHurt(dt)) return;

        if (grounded && velocity.y < 0f)
        {
            //  velocity.y = -0.1f;
        }

        move = UnityEngine.Vector2.ClampMagnitude(move, 1f); //Processes WASD
        if (!ctrl)
        {
            move = UnityEngine.Vector2.zero;

        }

        float gravity = physics.applyGravity(0f, 1f);
        if (ctrl)
        {




        }

        //Slide gains momentum from hills, but loses it uphill
        //Run loses momentum over time, but can maintain it up hills


        //VELOCITY is INSTANTANEOUS. RESETS each frame. use for speed boosts
        velocity = Vector3.zero;
        //MOMENTUM is ADDITIVE. DOES NOT RESET.
        //STOREDMOMENTUM is for BUILDING UP SPEED BY SLIDING.
        switch (GetStateType())
        {
            //AIRSTRAFE
            case 'A':
                //grav
                momentum.y = physics.applyGravity(momentum.y, dt);

                if (ctrl)
                {
                    //air movement code here
                    momentum += direction * (1.0f - Vector3.Dot(direction.normalized, (Vector3.Scale((storedMomentum + momentum + velocity), new Vector3(1f, 0f, 1f))).normalized));
                    //TODO: reduce airstrafe strength
                }
                break;
            //DIVING
            case 'D':
                //grav
                momentum.y = physics.applyGravity(momentum.y, dt);
                //without control divespeed won't be added
                if (ctrl)
                {
                    //diving movement code here
                    momentum += direction * (1.0f - Vector3.Dot(direction.normalized, (Vector3.Scale((storedMomentum + momentum + velocity), new Vector3(1f, 0f, 1f))).normalized));
                    //TODO: reduce airstrafe strength
                    velocity.y -= 2.0f;//instantaneous fallspeed
                    momentum.y -= 1.0f;//gravity increase

                }
                break;
            //RUNNING
            case 'S':
                //downforce
                velocity.y -= 1.0f;
                this.jumped = false;

                if (RemoveY(momentum).magnitude <= speed.GetCurrent() * 1.1f)
                {
                    float groundSpeed = useSpeedRamp ? RampGroundSpeed(move.magnitude, dt) : speed.GetCurrent();
                    momentum = Vector3.MoveTowards(momentum, direction.normalized * groundSpeed, 1.0f); //1 = accel. tweak maybe
                }
                else
                {
                    float angle = Vector3.Angle(RemoveY(momentum).normalized, direction.normalized);
                    momentum = Vector3.RotateTowards(momentum, direction, 0.05f, 0f);//0.1f is turn radius. tinker
                    float drag = Mathf.InverseLerp(60f, 180f, angle);

                    momentum = Vector3.ProjectOnPlane(momentum, GroundNormal).normalized * Mathf.Max(0f, (momentum.magnitude - drag) - 0.5f);

                }

                /*    //Friction

                    momentum *= 0.8f;

                    if (ctrl)
                    {
                        if (Vector3.Scale(momentum, new Vector3(1f, 0f, 1f)).magnitude < speed.GetCurrent())
                        {
                            //standing movement code here
                            momentum.x += direction.x * 1.0f; //acceleration const
                            momentum.z += direction.z * 1.0f; //acceleration const
                        }
                        //TODO: Add removal of storedMomentum that would be cancelled by movement

                    }
                    if ((storedMomentum + momentum).magnitude > storedMomentum.magnitude)
                    {
                        storedMomentum *= 0.95f;
                    }
                    else
                    {
                        storedMomentum += momentum;
                    }
                    */

                break;
            //SLIDING
            case 'C':
                //downforce
                velocity.y -= 2.0f;
                this.jumped = false;
                //friction
                storedMomentum *= 0.95f;
                //without control slide will behave the same as stand
                if (ctrl)
                {
                    momentum += UnityEngine.Vector3.ProjectOnPlane((velocity), GroundNormal);

                    //Slide strafe currently same as airstrafe. unhappy with current behavior. experiment. --vv
                    velocity += direction * (1.0f - Vector3.Dot(direction.normalized, RemoveY(momentum).normalized));
                }
                momentum = momentum.normalized * MathF.Max(0f, momentum.magnitude - 0.1f);

                break;
        }
        if (jumped && grounded)
        {
            PlayJump(gravity);
        }
        //-- extra push from outside (player trick boost). enemies/npcs just leave it at zero
        //-- on the ground it follows the slope so we don't launch off dunes
        if (ctrl && extraVelocity != Vector3.zero)
        {
            velocity += grounded
                ? Vector3.ProjectOnPlane(extraVelocity, GroundNormal).normalized * extraVelocity.magnitude
                : extraVelocity;
        }
        //State before moving. Used to check landings.
        LastState = GetStateType();
        //MOVE
        Vector3 displacement = (momentum + storedMomentum + velocity) * dt;
        //-- only snap when sliding/crouching on the ground and not moving up,
        //-- so going over the top of a dune still launches you
        bool canSnapToGround = groundSnapDistance > 0f && grounded && !jumped && ctrl && !hurtActive
            && (LastState == 'S' || LastState == 'C') && displacement.y <= 0f;
        CollisionFlags collisions = entChar.Move(displacement);
        if (canSnapToGround && !entChar.isGrounded)
        {
            SnapToGround();
        }
        //POSTMOVE BELOW

        //
        grounded = entChar.isGrounded;
        //there's a questionable edge case here I'd like to address
        //it's possible for the lizard to be grounded and have upwards momentum
        //which would keep airstate.
        //personally i smell tech here so i didnt change it
        //-vv
        if (grounded && momentum.y < 0f)
        {
            float landingSpeed = Mathf.Abs(velocity.y);
            // velocity.y = -0.1f;
            if (crouched)
            {
                SetStateType('C', true);
            }
            else
            {
                SetStateType('S', true);
            }
            if (LastState == 'A' || LastState == 'D')
            {//LANDING CODE
                //Debug.Log("LANDED");
                //Debug.Log(Vector3.Dot(GroundNormal.normalized, (storedMomentum + momentum + velocity).normalized));

                momentum *= (
                    1.0f -
                    MathF.Pow(
                        Vector3.Dot(GroundNormal.normalized, (storedMomentum + momentum + velocity).normalized),
                        2f
                    )
                );
                storedMomentum *= 1.0f - MathF.Pow(Vector3.Dot(GroundNormal.normalized, (storedMomentum + momentum + velocity).normalized), 2f);
            }
            //-- TODO: landing check if we were spinning. within ~35 of upright = normal landing, otherwise animator.SetTrigger("Crash")
            //-- TODO: on crash turn off ctrl for the Crash clip (~2.2s) and reset combo
            //-- TODO: clean flip landing should add to combo too (boost is in Player.cs)
            if (prevStateType == StateTypes.Air && noiseChannel != null)
            {
                //-- Harder landings make more noise
                float strength = Mathf.Clamp(landingSpeed / 15f, 0.5f, 2f);
                noiseChannel.Raise(entObj.transform.position, aspect, strength);
            }
        }
        else if (!grounded)
        {
            if (crouched)
            {
                SetStateType('D', ctrl);
            }
            else
            {
                SetStateType('A', ctrl);
            }

        }

        if ((collisions & CollisionFlags.Above) != 0 && momentum.y > 0f)
        {
            //velocity.y = 0f;
        }

        Scoring.AddValue($"{entObj.name.ToLowerInvariant()}.move", (int)(velocity.x + velocity.z));
    }

    //-- light push = slow crawl, more push = faster crawl. holding a full push charges up and switches to the slide
    private float RampGroundSpeed(float tilt, float dt)
    {
        float current = RemoveY(momentum).magnitude;
        bool fullPush = tilt >= fullPushTilt;

        //-- already fast (landing, boost, downhill) and still holding full = stay in the slide
        if (fullPush && current > crawlChargeSpeed + 0.5f) slideCharge = 1f;
        slideCharge = Mathf.MoveTowards(slideCharge, fullPush ? 1f : 0f, dt / (fullPush ? slideChargeTime : 0.6f));
        //-- little gap so a wobbly stick doesn't flicker between crawl and slide
        if (slideCharge >= 1f) slideMode = true;
        else if (slideCharge <= 0.6f) slideMode = false;

        float target;
        if (tilt < 0.01f) target = 0f;
        else if (slideMode) target = speed.GetCurrent();
        else if (fullPush) target = Mathf.Lerp(crawlSpeed.y, crawlChargeSpeed, slideCharge);
        else target = Mathf.Lerp(crawlSpeed.x, crawlSpeed.y, tilt / fullPushTilt);

        //-- speeding up eases in, slowing down stays snappy like before
        float rate = target > current ? (slideMode ? slideAcceleration : crawlAcceleration) : 50f;
        return Mathf.MoveTowards(current, target, rate * dt);
    }

    //-- if there's walkable ground just below us, push down onto it instead of floating off the slope
    private void SnapToGround()
    {
        Bounds bounds = entChar.bounds;
        if (!UnityEngine.Physics.Raycast(bounds.center, Vector3.down, out RaycastHit hit,
                bounds.extents.y + groundSnapDistance, groundLayer, QueryTriggerInteraction.Ignore)
            || Vector3.Angle(hit.normal, Vector3.up) > entChar.slopeLimit)
        {
            return;
        }

        entChar.Move(Vector3.down * groundSnapDistance);
    }

    //Now that jumping logic is separate, this opens opportunities for uncontrolled/mid-air jumps as long as a gravity value is given
    public void PlayJump(float gravity)
    {
        if (storedMomentum.y < 0.0f)
        {
            storedMomentum.y = 0.0f;
        }
        //-- TODO: one flip takes 0.7s, so most height should come from launching off dune crests, not a taller jump. maybe less gravity while held
        jumped = true;
        //Physics
        momentum.y = Mathf.Sqrt(
            2f *
            Mathf.Abs(gravity) *
            Mathf.Max(0f, jumpHeight.GetCurrent())
        );
        if (crouched)
        {
            SetStateType('D', true);
            groundedTime = 0f;
        }
        else
        {
            SetStateType('A', true);
            groundedTime = 0f;
        }

        //Scoring
        Scoring.AddValue($"{entObj.name.ToLowerInvariant()}.jump", 1);

        //Animation
        if (animator == null) return;
        animator.SetBool("Grounded", false);
        animator.ResetTrigger("Jump");
        animator.SetTrigger("Jump");
    }
    public void SetAttackFacing(UnityEngine.Vector3 direction)
    {
        direction.y = 0f;

        if (!VerifyVector(direction)) return;
        facingDir = direction.normalized;
        attackFacingLocked = true;

        if (visualRoot != null)
        {
            visualRoot.rotation = UnityEngine.Quaternion.LookRotation(facingDir, UnityEngine.Vector3.up);
        }
    }
    public void BeginHurt(int stunFrames, UnityEngine.Vector3 knockback, int recoveryFrames)
    {
        hurtActive = true;
        pauseRemaining = Mathf.Max(0, stunFrames) / 60f;
        recoveryRemaining = Mathf.Max(1, recoveryFrames) / 60f;
        pendingKnockback = knockback;

        ctrl = false;
        SetMoveType('H');

        BeginHitTime(stunFrames);

        if (!hitPaused)
        {
            momentum += pendingKnockback;
            pendingKnockback = UnityEngine.Vector3.zero;
        }
    }
    private bool TickHurt(float dt)
    {
        if (hitPaused)
        {
            pauseRemaining = Mathf.Max(0f, pauseRemaining - dt);
            if (pauseRemaining > 0f) return true;

            hitPaused = false;
            if (animator != null) animator.speed = animatorSpeed;
            if (hurtActive)
            {
                momentum += pendingKnockback;
                pendingKnockback = UnityEngine.Vector3.zero;
            }

            return false;
        }
        if (!hurtActive) return false;

        ctrl = false;
        recoveryRemaining = Mathf.Max(0f, recoveryRemaining - dt);
        if (recoveryRemaining <= 0f)
        {
            hurtActive = false;
            SetMoveType('I');
            ctrl = true;
        }

        return false;
    }
    private void ResetHurt()
    {
        if (hitPaused && animator != null) animator.speed = animatorSpeed;

        invulnerable = false;
        hitPaused = false;
        hurtActive = false;
        pauseRemaining = 0f;
        recoveryRemaining = 0f;
        pendingKnockback = UnityEngine.Vector3.zero;
    }
    public void BeginHitTime(int frames)
    {
        float duration = Mathf.Max(0, frames) / 60f;
        if (duration <= 0f) return;

        if (!hitPaused && animator != null) animatorSpeed = animator.speed;

        pauseRemaining = Mathf.Max(pauseRemaining, duration);
        hitPaused = true;
        if (animator != null) animator.speed = 0f;
    }
    public char GetStateType()
    {
        char ret = 'U';
        switch (stateType)
        {
            case StateTypes.Standing:
                ret = 'S';
                break;
            case StateTypes.Air:
                ret = 'A';
                break;
            case StateTypes.Crouching:
                ret = 'C';
                break;
            case StateTypes.LyingDown:
                ret = 'L';
                break;
            case StateTypes.Diving:
                ret = 'D';
                break;
        }
        return ret;
    }
    public char GetMoveType()
    {
        char ret = 'U';
        switch (moveType)
        {
            case MoveTypes.Idling:
                ret = 'I';
                break;
            case MoveTypes.Attacking:
                ret = 'A';
                break;
            case MoveTypes.Guarding:
                ret = 'G';
                break;
            case MoveTypes.Hurt:
                ret = 'H';
                break;
        }
        return ret;
    }
    public void SetStateType(char state, bool ctrl)
    {
        if (!stateTypeChanged)
        {
            prevStateType = stateType;
        }
        switch (state)
        {
            case 'A':
                stateType = StateTypes.Air;
                grounded = false;
                stateTypeChanged = true;
                break;
            case 'C':
                stateType = StateTypes.Crouching;
                grounded = true;
                stateTypeChanged = true;
                break;
            case 'D':
                stateType = StateTypes.Diving;
                grounded = false;
                ctrl = true; //Unlike Air, Diving specifically sets control to true to allow for state cancels. Transitions to LyingDown (L) when colliding with the ground
                stateTypeChanged = true;
                break;
            case 'S':
                stateType = StateTypes.Standing;
                grounded = true;
                stateTypeChanged = true;
                break;
            case 'L':
                stateType = StateTypes.LyingDown;
                grounded = true;
                stateTypeChanged = true;
                break;
            default:
                stateType = StateTypes.Unchanged;
                if (state != 'U')
                {
                    Debug.LogWarning("StateType \"" + state + "\" doesn't exist.\nKeeping the previous state to prevent errors.");
                }
                break;
        }
        if (stateType == StateTypes.Unchanged)
        {
            stateType = prevStateType;
        }
        this.ctrl = ctrl;
    }
    public void SetMoveType(char move)
    {
        if (!moveTypeChanged)
        {
            prevMoveType = moveType;
        }
        switch (move)
        {
            case 'I':
                moveType = MoveTypes.Idling;
                moveTypeChanged = true;
                break;
            case 'H':
                moveType = MoveTypes.Hurt;
                moveTypeChanged = true;
                break;
            case 'A':
                moveType = MoveTypes.Attacking;
                moveTypeChanged = true;
                break;
            case 'G':
                moveType = MoveTypes.Guarding;
                moveTypeChanged = true;
                break;
            default:
                moveType = MoveTypes.Unchanged;
                if (move != 'U')
                {
                    Debug.LogWarning("MoveType \"" + move + "\" doesn't exist.\nKeeping the previous type to prevent errors.");
                }
                break;
        }
        if (moveType == MoveTypes.Unchanged)
        {
            moveType = prevMoveType;
        }
    }
    public void CrouchDown()
    {
        //Debug.Log("CrouchDown");
        if (GetStateType() == 'A') //Air --> Dive
        {
            SetStateType('D', true);
            //Debug.Log(GetStateType());
        }
        if (GetStateType() == 'S') //Stand --> Crouch
        {
            SetStateType('C', true);
            // Debug.Log(GetStateType());
        }
    }
    public void CrouchUp()
    {
        if (GetStateType() == 'C') //Crouch --> Stand
        {
            SetStateType('S', true);
            //Debug.Log(GetStateType());
        }
        if (GetStateType() == 'D') //Dive --> Air
        {
            SetStateType('A', true);
            // Debug.Log(GetStateType());
        }
    }
    public Vector3 RemoveY(Vector3 vector)
    {
        return new Vector3(vector.x, 0f, vector.z);
    }


}
