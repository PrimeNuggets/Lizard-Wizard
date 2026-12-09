using System;
using UnityEngine;
using static DebugHandler;

[CreateAssetMenu(fileName = "SpellData", menuName = "Scriptable Objects/SpellData")]
public class SpellData : AttackData, ISpell
{//This will be used for ALL spells!
//implements the following behaviours:
//Holding an amount of 'power' that shrinks over time
    public enum FireAttachment
    {
        Root,
        Head,
    }
    [SerializeField] private float cost;
    public float SpellCost => cost;
    [SerializeField] private ISpell.Elements element;
    [Tooltip("Shows up in the spell slot on the hud")] public Sprite icon;
    [NonSerialized] public float chargeTime;
    [LabelOverride("Charge Time"), Min(1f)] public float maxChargeTime = 1f;
    [Header("Movement")]
    [LabelOverride("Is Movement Spell?")] public bool moveSpell = false;
    public Vector3 velocity;
    //[LabelOverride("Alter FOV?")] public bool alterFov;
    //public float fov;
    [Header("Prefab")]
    [Tooltip("Attach the desired prefab for the spell projectile/VFX")] public GameObject spellObj;
    public Vector3 objVelocity;
    [LabelOverride("Decelerates?")] public bool decel;
    public Vector2 objDecel;
    public float dropLifeTime = 0.6f;
    public FireAttachment fireAttachment;
    public LayerMask aimMask;
    [LabelOverride("Projectile On-Hit Sound")] public string projHitSnd;
    [NonSerialized] public GameObject root;
    [NonSerialized] public Entity rootData;
    [NonSerialized] public Transform aimPoint;
    [Header("Aim Assist")]
    [LabelOverride("Enable?")] public bool aimAssist;
    [Min(0f)] public float assistRadius = 2f;
    [Range(0f, 90f)] public float assistAngle = 15f;
    [Min(0f), Tooltip("Degrees per Second")] public float assistTurnSpeed = 35f;
    public LayerMask assistBlockers;
    private bool charging;
    private float cooldownRemaining;

    public bool IsCharging() => charging;
    public bool IsOnCooldown() => cooldownRemaining > 0f;
    public float CooldownPercent() => cooldown > 0f ? cooldownRemaining / cooldown : 0f; //-- 1 right after casting, 0 when ready

    public ISpell.Elements GetElement()
    {
        return element;
    }
    public bool CanActivate()
    {
        return !IsOnCooldown() && rootData.water.GetCurrent() >= GetCost();
    }

    float GetCost()
    {
        var _cost = cost;
        var player = root.GetComponent<Player>();
        if (player != null) _cost = player.trinketInventory.SpellCostTrinkets(this);
        return _cost;
    }
    void Fov(float val)
    {
        var cam = root.GetComponentInChildren<Camera>();
        cam.fieldOfView = val;
    }

    public void SetElement(ISpell.Elements elmnt)
    {
        element = elmnt;
    }
    public void CastSpellDown()
    {
        if (!CanActivate() || charging) return;
        chargeTime = 0f;
        charging = true;
        rootData.water.Set(rootData.water.GetCurrent() - GetCost());
    }
    public void CastSpellTick(float dt)
    {
        cooldownRemaining = Mathf.Max(0f, cooldownRemaining - dt);
        if (!charging) return;

        chargeTime = Mathf.Min(chargeTime + dt, maxChargeTime);
        if (chargeTime >= maxChargeTime) CastSpellReleased();
    }
    public void CastSpellReleased()
    {
        if (!charging) return; //-- water was already paid when charging started
        charging = false;
        cooldownRemaining = cooldown; //-- start cooldown
        float chargePercent = Mathf.Clamp01(chargeTime / maxChargeTime);
        var player = root.GetComponent<Player>();

        var lookDir = rootData.GetLookDir();
        if (player != null)
        {
            lookDir = player.GetLookDir(); //optimizes to use the camera
        }
        Vector3 forward = lookDir.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        if (!VerifyVector(right)) right = rootData.visualRoot.right;
        right.Normalize();

        #region Movement
            if (moveSpell)
            {
                //if (alterFov) Fov(fov);
                var velocity = this.velocity; //Set here to prevent data overwriting
                //if (rootData.GetStateType() == 'A') velocity *= 0.25f; //The lack of friction in the air requires a dampener


                if (player != null && AudioManager.instance != null) AudioManager.instance.PlayRandomSFX("Dash", 4); //-- dash whoosh
                rootData.momentum = (
                    right * velocity.x +
                    Vector3.up * velocity.y +
                    forward * velocity.z
                ); //+ _% * chargePercent
            }
        #endregion
        if (spellObj != null)
        {
            if (rootData.noiseChannel != null)
            {
                //Spell Volume is proportional to power. Subject to change
                rootData.noiseChannel.Raise(root.transform.position, root.GetComponent<Aspect>(), power);
            }
            var projSettings = spellObj.GetComponent<Projectiles>();
            Transform origin = null;
            switch (fireAttachment)
            {
                case FireAttachment.Head:
                    foreach (Transform child in rootData.visualRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (child.name == "Snout")
                        {
                            origin = child;
                            break;
                        }
                    }
                    break;
                default:
                    origin = rootData.visualRoot;
                    break;
            }
            Vector3 spawnPosition = origin.TransformPoint(projSettings.fireOffset);
            
            Vector3 shotDirection = (aimPoint.position - spawnPosition).normalized;
            if (player != null)
            {
                Camera cam = player.GetComponentInChildren<Camera>();
                Canvas canvas = aimPoint.GetComponentInParent<Canvas>();
                Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

                Vector2 crosshairScreenPos = RectTransformUtility.WorldToScreenPoint(uiCam, aimPoint.position);
                Ray aimRay = cam.ScreenPointToRay(crosshairScreenPos);

                float fallbackDist = range;
                Vector3 targetPosition = aimRay.GetPoint(fallbackDist);
                float closestDist = float.PositiveInfinity;
                foreach (RaycastHit hit in Physics.RaycastAll(aimRay, fallbackDist, aimMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(root.transform)) continue;

                    if (hit.distance < closestDist){
                        closestDist = hit.distance;
                        targetPosition = hit.point;
                    }
                }

                shotDirection = (targetPosition - spawnPosition).normalized;
            }
            Quaternion rotation = Quaternion.LookRotation(shotDirection);

            var projObj = Instantiate(spellObj, spawnPosition, rotation);
            var projectile = projObj.GetComponent<Projectiles>();

            projectile.data = Instantiate(this);
            projectile.root = root;
            Vector3 inheritVel = Vector3.Project(rootData.GetSpeed(), shotDirection);
            projectile.velocity = inheritVel + rotation * objVelocity;
            projectile.lifeTime = cooldown;

            if (decel) {
                projectile.range = range;
                projectile.decel = objDecel;
                projectile.dropLifeTime = dropLifeTime;
            }

            if (AudioManager.instance != null) AudioManager.instance.PlaySFX("WaterShot"); //-- cast sound
        }
    }
    public void UpgradeSpell() {}
}
