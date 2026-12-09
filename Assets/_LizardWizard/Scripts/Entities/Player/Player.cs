using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static Entity;

[RequireComponent(typeof(Aspect))]
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(WaterLevelPercentScore))]
[RequireComponent(typeof(TrinketInventory))]
[DisallowMultipleComponent]
public class Player : MonoBehaviour
{
    #region Variables
        //=========================================
        #region Entity Data
            [Header("Entity Data")]
            [LabelOverride("Data")] public Entity entityTemplate;
            [NonSerialized] public Entity entityData;
        #endregion
        //=========================================
        #region Turning
            [Header("Turning")]
            [SerializeField, Tooltip("Meant to rotate the camera without rotating the whole player"), LabelOverride("Camera Reference")] private GameObject cameraRef;
            [SerializeField, LabelOverride("Mouse Sensitivity")] float sensitivity;
            [SerializeField, LabelOverride("Stick Sensitivity"), Tooltip("Degrees per second at full tilt")] float stickSensitivity = 180f; //-- controller look
            [SerializeField] private Transform cameraPitch;
            [SerializeField] private float maxLookAngle = 75f;
            //-- camera collision so it doesn't end up inside rocks
            [SerializeField, Tooltip("What the camera bumps into")] private LayerMask cameraBlockLayers = (1 << 0) | (1 << 3) | (1 << 6); //-- Default, Ground, Props
            [SerializeField] private float cameraRadius = 0.08f;
            private Vector3 cameraRestPos;
            private float cameraDist = float.MaxValue;
            private readonly RaycastHit[] cameraHits = new RaycastHit[8];
            //-- capsule is too thin to stop the head, so the snout gets its own wall check
            [SerializeField, Tooltip("What the snout can't go into")] private LayerMask snoutBlockLayers = (1 << 0) | (1 << 3) | (1 << 6); //-- Default, Ground, Props
            [SerializeField] private float snoutRadius = 0.03f;
            private Transform snout;
            private readonly RaycastHit[] snoutHits = new RaycastHit[8];
        #endregion
        //=========================================
        #region Movement
            private InputAction moveAction;
            private InputAction lookAction;
            private InputAction jumpAction;
            private bool jumpRequested; //-- set in Update, used in FixedUpdate so presses don't get missed
            private InputAction crouchAction;
            private InputAction interactAction;
            private float pitch;
            //-- trick boost: land a full flip = short speed burst that fades out
            private const float TrickBoostDuration = 0.45f;
            private const float TrickBoostSpeed = 17f;
            private float trickBoostSpeed = TrickBoostSpeed;
            private float trickBoostRemaining;
            private string landSound; //-- which sound the current landing gets, the crash wins over the rest
            private Vector3 trickBoostDirection;
            private bool trickBoostAppliedThisTick;
            private float slideHintTime;
            private float jumpSpinProgress;
        #endregion
        //=========================================
        #region Spells
            public Transform aimPoint;
            private InputAction spell1Action;
            private InputAction spell2Action;
            private InputAction spell3Action;
            private InputAction spell4Action;
            [SerializeField] private SpellData[] spells;
        #endregion
        //=========================================
        private LizardAnimation lizardAnimation;
        private MenuUIScript menu;
        //=========================================
        #region Quests
            [Header("Quest Data")]
            [SerializeField] private Quests tutorialQuest;
            [SerializeField] private QuestRunner questRunner;
            [NonSerialized] public List<Quests> ongoingQuests = new List<Quests>();
            [NonSerialized] public List<Quests> completedQuests = new List<Quests>();
            public List<Quests> achievements;
            [NonSerialized] public List<Quests> completedAchievements = new List<Quests>();
            [NonSerialized] private float movementToAchieve;
        #endregion
        //=========================================
        #region Landing
            [Header("Landing")]
            [SerializeField] private LandingCheck[] landingChecks;
            [SerializeField] private float checkDist = 5f;
            [SerializeField] private LayerMask groundLayers;
            [SerializeField] private LandingCheck.Threshold[] checkThresholds;
            [SerializeField] private bool showDebug;
        #endregion
        //=========================================
        #region Trinkets
            public TrinketInventory trinketInventory;
        #endregion
        //=========================================
        [Header("Misc Data")]
        [SerializeField] private Transform mesh;
        [NonSerialized] public WaterLevelPercentScore waterLevel;
        [NonSerialized] public AttackData currentAttack;
        private bool hadZeroHealth;
    //=========================================
        #region Trinket/Items
        //Ibrahim - Test to get trinkets working somehow
        #endregion
    #endregion

    public bool IsTrickBoosting => trickBoostRemaining > 0f && entityData.ctrl && !entityData.IsHitPaused;
    //-- also true on the last boost tick, so the water meter doesn't drain on that frame
    public bool IsTrickBoostMovement => IsTrickBoosting || (trickBoostAppliedThisTick && entityData.ctrl && !entityData.IsHitPaused);
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        //=========================================================
        #region Controls
            var input = GetComponent<UnityEngine.InputSystem.PlayerInput>();
            lizardAnimation = GetComponent<LizardAnimation>();
            menu = FindAnyObjectByType<MenuUIScript>();

            moveAction = input.actions.FindAction("Player/Move", true);
            lookAction = input.actions.FindAction("Player/Look", true);
            jumpAction = input.actions.FindAction("Player/Jump", true);
            crouchAction = input.actions.FindAction("Player/Crouch", true);
            interactAction = input.actions.FindAction("Player/Interact");
            spell1Action = input.actions.FindAction("Player/Spell1", true);
            spell2Action = input.actions.FindAction("Player/Spell2", true);
            spell3Action = input.actions.FindAction("Player/Spell3", true);
            spell4Action = input.actions.FindAction("Player/Spell4", true);
        #endregion
        //=========================================================
        #region Entity Instantiation
            entityData = Instantiate(entityTemplate);
            entityData.Initialize(gameObject, mesh);
            waterLevel = GetComponent<WaterLevelPercentScore>();
            waterLevel.StartScoring(entityData);
            foreach (var check in landingChecks)
            {
                check.showDebug = showDebug;
                check.checkDist = checkDist;
                check.groundLayers = groundLayers;
                check.checkThresholds = checkThresholds;
                check.player = transform;
            }
            for (var i = 0; i < spells.Length; i++)
            {
                SetSpell(spells[i], i); //Initializes each spell in the array
            }
        #endregion
        //=========================================================
        #region Quest Initialization
            if (tutorialQuest != null) {
                StartQuest(tutorialQuest);
            }
            LoreSite.RestoreProgress(); //-- load saved inscriptions before the lore achievements start
            foreach (var toast in achievements)
            {
                StartAchievement(toast);
            }
        #endregion
        //=========================================================
        #region Camera
            cameraRestPos = cameraPitch.localPosition;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Snout") { snout = t; break; }
            }
            pitch = cameraPitch.localEulerAngles.x;
            if (pitch > 180f)
                pitch -= 360f;
            GetLookDir();
        #endregion
        //=========================================================
        #region Trinket/Items
        //Ibrahim - Test to get trinkets working somehow

        //adds trinket on start to test
        //WaterRegenTrinket testTrinket = new WaterRegenTrinket();
        //trinkets.Add(new TrinketList(testTrinket, testTrinket.GiveName()));
        trinketInventory = GetComponent<TrinketInventory>();
        #endregion
    }
    // Update is called once per frame
    void Update()
    {
        //-- F or the pad button reads the nearest inscription
        //-- https://discussions.unity.com/t/interaction-system-856107/856107
        if (Time.timeScale > 0f && interactAction?.WasPressedThisFrame() == true)
            LoreSite.ReadNearest(transform.position);

        //-- one jump per press, holding doesn't re-jump on landing (holding in the air still flips)
        if (Time.timeScale > 0f && jumpAction.WasPressedThisFrame())
        {
            jumpRequested = true;
        }
        //=========================================================
        #region Camera
            if (Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 mouseDelta = lookAction.ReadValue<Vector2>();

            //-- mouse gives pixels per frame, sticks give -1..1 so they need deltaTime or it's super slow
            bool fromStick = !(lookAction.activeControl?.device is Pointer);
            float lookSens = fromStick ? stickSensitivity * Time.deltaTime : sensitivity;

            cameraRef.transform.Rotate(Vector3.up, mouseDelta.x * lookSens, Space.World);

            //-- Keep the camera from turning too far up or down
            pitch = Mathf.Clamp(
                pitch - mouseDelta.y * lookSens,
                -maxLookAngle,
                maxLookAngle
            );

            cameraPitch.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        #endregion
        //===========================================================
        #region Spells
            //NOTE: This implementation of a 'released' function hypothetically might miss sometimes.
            //Stress testing i havent gotten it to miss yet, but if it starts missing(esp in high framerate) try changing updateMode to FixedUpdate
            //or move this to update ig idk
            for (var i = 0; i < spells.Length; i++)
            {
                var spell = spells[i];
                if (spell != null)
                {
                    switch (i)
                    {
                        case 0:
                            if (spell1Action.WasPressedThisFrame()) OnSpell(i);
                            if (spell1Action.WasReleasedThisFrame()) OnSpellReleased(i);
                            break;
                        case 1:
                            if (spell2Action.WasPressedThisFrame()) OnSpell(i);
                            if (spell2Action.WasReleasedThisFrame()) OnSpellReleased(i);
                            break;
                        case 2:
                            if (spell3Action.WasPressedThisFrame()) OnSpell(i);
                            if (spell3Action.WasReleasedThisFrame()) OnSpellReleased(i);
                            break;
                        case 3:
                            if (spell4Action.WasPressedThisFrame()) OnSpell(i);
                            if (spell4Action.WasReleasedThisFrame()) OnSpellReleased(i);
                            break;
                    }
                    spell.CastSpellTick(Time.deltaTime);
                }
            }
        #endregion
    }
    void FixedUpdate() //Using this saves a lot of fps
    {
        //=========================================================
        #region Entity Processing
            entityData?.BeginTick();
            bool hasZeroHealth = entityData.health.GetCurrent() <= 0f;
            if (hasZeroHealth && !hadZeroHealth && AudioManager.instance != null)
                AudioManager.instance.PlaySFX("PlayerDeath");
            hadZeroHealth = hasZeroHealth;

            trickBoostAppliedThisTick = false;
            bool jumpPressed = jumpRequested;
            jumpRequested = false;
            //-- getting hit or losing control cancels the boost and the flip
            if (!entityData.ctrl || entityData.IsHitPaused)
            {
                trickBoostRemaining = 0f;
                lizardAnimation?.ResetTrick();
            }
            if (entityData.IsHitPaused)
            {
                entityData.ApplyMove(Vector2.zero, false);
                return;
            }
            Scoring.SetValue($"{name.ToLowerInvariant()}.water", (int)Mathf.Round(entityData.water.GetCurrent()));
        #endregion
        //=========================================================
        #region Movement
            Vector2 move = moveAction.ReadValue<Vector2>();
            if (move.x > 0) Scoring.AddValue("lizard.move.d", 1);
            if (move.x < 0) Scoring.AddValue("lizard.move.a", 1);
            if (move.y > 0) Scoring.AddValue("lizard.move.w", 1);
            if (move.y < 0) Scoring.AddValue("lizard.move.s", 1);
            bool wasGrounded = entityData.entChar.isGrounded;
            bool crouchPressed = crouchAction.IsPressed();
            entityData.crouched = crouchPressed;
            if (crouchPressed) {
                if (wasGrounded) {
                    Scoring.AddValue("lizard.slide", 1);
                } else {
                    Scoring.AddValue("lizard.dive", 1);
                }
            }
            bool jumped = entityData.jumped; //stores the jumped bool before it updates

            Vector3 previousPosition = transform.position;

            //-- jumping again ends the boost early
            if (jumpPressed && wasGrounded && entityData.ctrl) {
                PlayLizardSFX("LizardJump", 5);
                trickBoostRemaining = 0f;
                jumpSpinProgress = 0f;
            }
            //-- boost fades from full speed to 0 over the duration
            Vector3 boostVelocity = Vector3.zero;
            if (IsTrickBoosting)
            {
                trickBoostAppliedThisTick = true;
                //boostVelocity = trickBoostDirection * (trickBoostSpeed * trickBoostRemaining / TrickBoostDuration);
                trickBoostRemaining = Mathf.Max(0f, trickBoostRemaining - Time.fixedDeltaTime);
            } else trickBoostSpeed = TrickBoostSpeed;
            if (!wasGrounded && lizardAnimation != null)
            {
                lizardAnimation.SampleSpinProgress();

                jumpSpinProgress = Mathf.Max(jumpSpinProgress, lizardAnimation.spinProgress);
            }
            entityData.ApplyMove(move, jumpPressed && entityData.ctrl, cameraRef.transform);

            Vector3 movement = transform.position - previousPosition;
            movement.y = 0f;

            movementToAchieve += movement.magnitude;

            int wholeMovingUnits = Mathf.FloorToInt(movementToAchieve);

            if (wholeMovingUnits > 0)
            {
                Scoring.AddValue("lizard.move", wholeMovingUnits);
                movementToAchieve -= wholeMovingUnits;
            }

            //-- count a short slide so the slide hint clears
            if (!TutorialHints.IsDone(TutorialStep.Slide) && crouchPressed && entityData.entChar.isGrounded && movement.magnitude > 0.02f)
            {
                slideHintTime += Time.fixedDeltaTime;
                if (slideHintTime >= 0.5f) TutorialHints.Complete(TutorialStep.Slide);
            }

            bool landed = !wasGrounded && entityData.entChar.isGrounded;

            int[] trickLandingChecks = new int[2];

            if (landed && jumped)
            {
                for (var i = 0; i < landingChecks.Count(); i++)
                {
                    var landing = landingChecks[i];
                    int threshIndex = landing.Check();
                    if (threshIndex != -1)
                    {
                        Debug.Log($"{landing.GameObject().name}: {checkThresholds[threshIndex].name} landing");
                        switch (checkThresholds[threshIndex].name)
                        {
                            case "Perfect":
                                trickLandingChecks[i] = 2; //Max 4
                                break;
                            case "Good":
                                trickLandingChecks[i] = 1; //Max 2
                                break;
                            case "Ok":
                                trickLandingChecks[i] = 0;
                                break;
                            default:
                                trickLandingChecks[i] = -1; //Min -2
                                break;
                        }
                    }
                }

                //-- half+ flip landing = boost + sand puff + rumble + text
                landSound = "LizardLand";
                ProcessTrick(movement, jumpSpinProgress, trickLandingChecks);
                if (trickLandingChecks.Sum() <= -2)
                {
                    Debug.Log($"Crash Landing: {trickLandingChecks.Sum()}");
                    Tumble(movement, -0.25f); //Lesser punishment for not attempting a trick
                }
                //-- only one sound per landing, Tumble can run twice on a bad one
                if (landSound == "LizardLand") PlayLizardSFX(landSound);
                else PlayLizardSFX(landSound, 5);
            }
            /*
                NOTE: This implementation of a 'released' function hypothetically might miss sometimes.

                Stress testing i havent gotten it to miss yet, but if it starts missing(esp in high framerate) try changing updateMode to FixedUpdate
                or move this to update ig idk
            */
            if (crouchAction.WasReleasedThisFrame())
            {
                OnCrouchReleased();
            }
        #endregion

        #region Trinket/Items
        //Ibrahim - Test to get trinkets working somehow
        //StartCoroutine(CallTrinketUpdate());
        #endregion
    }
    void LateUpdate()
    {
        #region Entity Processing
            entityData?.AfterTick();
            //-- keep the slide pose during the boost even if we bounce off a dune for a frame
            if (IsTrickBoosting && entityData.animator != null) entityData.animator.SetBool("Grounded", true);
            //-- same for the tumble, or the landing delay flips it straight back to the air pose
            if (lizardAnimation != null && lizardAnimation.IsTumbling && entityData.animator != null) entityData.animator.SetBool("Grounded", true);
        #endregion
        KeepSnoutOutOfWalls();
        KeepCameraOutOfWalls();
    }
    //-- idle leans the head forward into walls, push the lizard back if the snout would go in
    void KeepSnoutOutOfWalls()
    {
        if (snout == null || entityData == null || entityData.entChar == null) return;
        CharacterController cc = entityData.entChar;
        Vector3 center = transform.TransformPoint(cc.center);
        Vector3 toSnout = snout.position - center;
        toSnout.y = 0f;
        float reach = toSnout.magnitude;
        if (reach <= cc.radius) return;
        Vector3 dir = toSnout / reach;
        Vector3 origin = new Vector3(center.x, snout.position.y, center.z);

        float closest = reach;
        int count = Physics.SphereCastNonAlloc(origin, snoutRadius, dir, snoutHits, reach, snoutBlockLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = snoutHits[i];
            if (hit.distance <= 0f || hit.transform.IsChildOf(transform)) continue;
            //-- walkable ground like dunes is fine, only walls count
            if (Vector3.Angle(hit.normal, Vector3.up) <= cc.slopeLimit) continue;
            closest = Mathf.Min(closest, hit.distance);
        }
        if (closest < reach) cc.Move(-dir * (reach - closest));
    }
    //-- stop the camera from going inside rocks
    void KeepCameraOutOfWalls()
    {
        Transform rig = cameraRef.transform;
        Vector3 pivot = rig.TransformPoint(0f, cameraRestPos.y, 0f);
        Vector3 toCam = rig.TransformPoint(cameraRestPos) - pivot;
        float full = toCam.magnitude;
        if (full < 0.0001f) return;
        Vector3 dir = toCam / full;

        float dist = full;
        int count = Physics.SphereCastNonAlloc(pivot, cameraRadius, dir, cameraHits, full, cameraBlockLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            //-- ignore the lizard's own colliders
            if (cameraHits[i].transform.IsChildOf(transform) || cameraHits[i].distance <= 0f) continue;
            dist = Mathf.Min(dist, cameraHits[i].distance);
        }

        //-- snap in right away, ease back out so it doesn't jitter
        cameraDist = dist < cameraDist ? dist : Mathf.Lerp(cameraDist, dist, 1f - Mathf.Exp(-Time.deltaTime * 8f));
        cameraPitch.position = pivot + dir * cameraDist;
    }
    void OnDisable()
    {
        jumpRequested = false;
        trickBoostRemaining = 0f;
        trickBoostAppliedThisTick = false;
        lizardAnimation?.ResetTrick();
        #region Entity Processing
            entityData?.Disable();
        #endregion
        MenuUIScript.SetCursorLocked(false);
    }
    void OnDestroy()
    {
        #region Entity Processing
            foreach (var spell in spells) Destroy(spell);
            Destroy(entityData);
        #endregion
    }

    private void OnTriggerEnter(Collider other)
    {
        TrinketPickup pickup = other.GetComponentInParent<TrinketPickup>();
        if (pickup == null || pickup.collected) return; //-- stops a second collider picking it up twice

        pickup.collected = true;
        trinketInventory.AddToInventory(pickup.trinket);
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX("TrinketPickup");

        Debug.Log(
            $"Inventory object: {trinketInventory.gameObject.name}, " +
            $"Slots: {trinketInventory.playerTrinkets.Count}, " +
            $"Trinket: {pickup.trinket.name}, ",
            trinketInventory
        );

        Destroy(pickup.gameObject);
    }
    #region Movement Methods
        void OnCrouch()
        {
            entityData.CrouchDown();
        }
        void OnCrouchReleased()
        {
            entityData.CrouchUp();
        }
        void ProcessTrick(Vector3 movement, float spinProgress, int[] landingChecks)
        {
            if (lizardAnimation == null) return;
            if (spinProgress < LizardAnimation.SpinCommitProgress) return; //Trick not attempted

            bool anyBad = landingChecks.Any(result => result < 0);
            bool anyGood = landingChecks.Any(result => result > 0);
            if (anyBad) {
                FailTrick(movement, landingChecks);
            } else if (spinProgress >= 0.5f) {
                if (anyGood) {
                    CompleteTrick(movement, landingChecks);
                } else Debug.Log($"Landed Trick: {landingChecks.Sum()}\nNo Boost Applied");
            } else Debug.Log($"Landed Incomplete Trick: No Boost Applied");
        }
        void FailTrick(Vector3 movement, int[] landingChecks)
        {
            int badFeet = landingChecks.Count(result => result < 0);


            Debug.Log($"Missed Trick: {landingChecks.Sum()}\nBad Landing");
            TutorialHints.ReportMissedTrickLanding();
            float retainedMomentum = badFeet >= 2 ? -0.5f : 0f;
            Tumble(movement, retainedMomentum); //-- messed up the landing, he rolls
        }
        void CompleteTrick(Vector3 movement, int[] landingChecks)
        {
            var landingCheck = landingChecks.Sum();
            Debug.Log($"Landed Trick: {landingCheck}");
            TutorialHints.Complete(TutorialStep.Flip);
            //-- boost the way we're moving, or where the camera faces if we landed standing still
            Vector3 boostDirection = movement.sqrMagnitude > 0.0001f
                ? movement.normalized
                : Vector3.ProjectOnPlane(cameraRef.transform.forward, Vector3.up).normalized;
            trickBoostDirection = boostDirection;
            trickBoostRemaining = TrickBoostDuration;

            //Trick Speed Mod
            trickBoostSpeed = (
                TrickBoostSpeed *
                (1f + jumpSpinProgress) *
                (1f + (float)landingCheck / 10f)
            ); //2 Perfects == 1.4x Speed
            Vector3 boost = trickBoostDirection * trickBoostSpeed;
            if (entityData.grounded)
            {
                boost = Vector3.ProjectOnPlane(boost, entityData.GroundNormal).normalized * trickBoostSpeed;
            }

            entityData.momentum += boost;

            landSound = "TrickDash";
            lizardAnimation.PlayTrickLanding(boostDirection);
            GetComponent<ControllerHaptics>()?.Play(0.7f, 0.45f, 0.19f);
            menu?.ShowTrickBoost();
            TutorialHints.Complete(TutorialStep.TrickBoost);
        }
        void Tumble(Vector3 movement, float momentumMod = 1f)
        {
            lizardAnimation?.PlayTumble(movement);
            landSound = "LizardCrash";
            
            entityData.momentum *= momentumMod;
            entityData.storedMomentum *= momentumMod;
            trickBoostRemaining = 0f;
        }
        void PlayLizardSFX(string name, int takes = 0)
        {
            if (AudioManager.instance == null) return;
            if (takes > 0) AudioManager.instance.PlayRandomSFX(name, takes);
            else AudioManager.instance.PlaySFX(name);
        }
    #endregion
    #region Spell Methods
        void OnSpell(int slot)
        {
            if (slot >= spells.Length) return;
            if (slot == 0 && spells[slot].CanActivate()) TutorialHints.Complete(TutorialStep.SteamDash);
            currentAttack = spells[slot];
            spells[slot].CastSpellDown();
        }
        void OnSpellReleased(int slot)
        {
            if (slot >= spells.Length) return;
            spells[slot].CastSpellReleased();
        }
        public SpellData GetSpell(int slot) => spells != null && slot >= 0 && slot < spells.Length ? spells[slot] : null; //-- for the hud
        public void SetSpell(SpellData spell, int slot){
            spells[slot] = Instantiate(spell);
            spells[slot].root = gameObject;
            spells[slot].rootData = entityData;
            spells[slot].aimPoint = aimPoint;
        }
    #endregion
    public Vector3 GetLookDir() { //Subject to move to Entity.cs
        /*
            OKAY IM DOING DUMB SHIT FOR THIS
            the children gotta be in the right order
            
            camera ref is 2nd, camera 1st inside that, reticle 1st inside that
            
            dumbass way to do this smh my head
            -vv
        */
        return entityData.GetLookDir(GetComponentInChildren<Camera>(), transform.GetChild(1).GetChild(0).GetChild(0));
    }
    #region Quest Methods
        public void StartQuest(Quests quest)
        {
            questRunner.SetQuest(quest);
            ongoingQuests.Add(questRunner.quest);
            questRunner.StartQuest(questRunner.quest);
        }
        public void OnQuestEnd(Quests quest)
        {
            completedQuests.Add(quest);
            Scoring.AddValue($"quest.{quest.questId}.completed", 1); //tracks which quests have been completed
            Scoring.AddValue($"quests_completed", 1); //tracks how many quests have been completed
            ongoingQuests.Remove(quest);
            questRunner.quest = null;
        }
        public void StartAchievement(Quests quest)
        {
            questRunner.TrackAchievement(quest, OnAchievementEnd);
        }
        public void OnAchievementEnd(Quests quest)
        {
            completedAchievements.Add(quest);

            Scoring.AddValue($"achievement.{quest.questId}.completed", 1); //tracks which achievements have been completed
            Scoring.AddValue($"achievements_completed", 1); //tracks how many achievements have been completed
        }
    #endregion

    #region Trinket/Items
    //Ibrahim - Test to get trinkets working somehow
    /*IEnumerator CallTrinketUpdate()
    {
        foreach (TrinketList i in trinkets)
        {
            i.trinketItem.FixedUpdate(this, entityData, waterLevel);
        }
        yield return new WaitForSeconds(5);
        StartCoroutine(CallTrinketUpdate());
    }*/
    #endregion
    
}
