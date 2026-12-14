using System;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using static DebugHandler;
using ScreenEffects;

[RequireComponent(typeof(Collider))]
public class ProjectileCollider : AttackCollider
{
    [NonSerialized] public Aspect entity;
    [NonSerialized] public Entity entityData;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    void OnEnable()
    {
        hitOver = false;
    }
    void OnDisable()
    {
        hitOver = true;
    }

    public override void ApplyHit(Entity otherData, GameObject enemy, Collider struck = null, AttackData attackOverride = null)
    {
        //=========================================
        // Initialization
        //=========================================
        if (otherData == null || hitOver || otherData == entityData) return;
        AttackData attack = entity.GetComponent<EnemyAI>()?.currentAttack;
        switch (entity.aspectName)
        {
            case Aspect.aspect.NPC:
                //attack = entity.GetComponent<NPC>().currentAttack;
                break;
            case Aspect.aspect.Player:
                attack = entity.GetComponent<Player>().currentAttack;
                break;
        }
        //-- use the copy the projectile got when it was fired, so swapping spells mid-flight doesn't change it
        var projectile = GetComponentInParent<Projectiles>();
        if (projectile != null && projectile.data != null) attack = projectile.data;
        if (attackOverride != null) attack = attackOverride;
        Aspect.aspect enemyType = enemy.GetComponent<Aspect>().aspectName;
        bool screenVignette = enemyType == Aspect.aspect.Player;
        if (attack == null) return;
        float damage = attack.power;
        //Debug.Log("Applying hit: " + attack.name);

        //=========================================
        // Palette
        //=========================================
        PaletteReciever reciever = otherData.entObj.GetComponent<PaletteReciever>();

        if (reciever != null) reciever.Inflict(attack.palFX);

        if (screenVignette)
        {
            PaletteFX mainPalette = null;
            foreach(var pal in attack.palFX)
            {
                if (mainPalette == null)
                {
                    mainPalette = pal;
                    continue;
                }
                if (pal.frames > mainPalette.frames) mainPalette = pal;
            }
            Color tintColor = mainPalette.color;
            float intensity = tintColor.a;
            tintColor.a = 1f;
            ColoredVignette.Instance.Tint(
                tintColor,
                intensity, //Alpha is transparent at 0
                Mathf.Clamp01(damage / (otherData.health.GetMax() * 2/3f)),
                mainPalette.frames / 60f
            );
        }

        //=========================================
        // Damage
        //=========================================
        //if (moveGuarded && !attack.flags.Contains("unguardable")) damage *= AttackData.GUARD_DAMAGE_REDUCTION;
        //-- open weak spots (dragon mouth/wings) take bonus damage
        WeakSpot weakSpot = struck != null ? struck.GetComponent<WeakSpot>() : null;
        bool weakSpotHit = false;
        if (weakSpot != null && weakSpot.TryGetMultiplier(out float weakScale))
        {
            damage *= weakScale;
            weakSpotHit = damage > 0f;
        }
        float absorbedDamage = Mathf.Min(otherData.water.GetCurrent(), damage);
        float remainingDamage = damage - absorbedDamage;
        //Damage
        otherData.water.Set(
            otherData.water.GetCurrent() -
            absorbedDamage
        );
        otherData.health.Set(
            otherData.health.GetCurrent() -
            remainingDamage
        );

        otherData.water.Set(
            otherData.water.GetCurrent() -
            attack.drainWater
        );
        //-- let the dragon react, even if its water soaked up all the damage
        if (weakSpotHit) weakSpot.ReportHit();
        //=========================================
        // Aggro
        //=========================================
        if (damage > 0f && otherData.entObj.TryGetComponent(out EnemyAI victim))
        {
            victim.RecieveAggro(entity);
            if (entity != null && entity.aspectName == Aspect.aspect.Player)
            {
                TutorialHints.Complete(TutorialStep.ShootEnemy);
            }
        }
        //=========================================
        // Knockback
        //=========================================
        //-- super armor still takes damage, it just doesn't get knocked around (bosses)
        if (!attack.flags.Contains("no_flinch") && !otherData.superArmor) {
            Transform attacker = entityData.visualRoot != null ? entityData.visualRoot : entity.transform;
            //-- push the way the shot was flying, not the way the shooter faces (the dragon's fireballs come in from all sides)
            if (projectile != null) attacker = projectile.transform;

            Vector3 forward = Vector3.ProjectOnPlane(attacker.forward, Vector3.up).normalized;
            if (!VerifyVector(forward)) forward = Vector3.forward;

            Vector3 right = Vector3.Cross(Vector3.up, forward);

            Vector3 knockback = (
                right * attack.knockback.x +
                Vector3.up * attack.knockback.y + 
                forward * attack.knockback.z
            );
            if (otherData.grounded && knockback.y > 0f) {
                otherData.SetStateType('A', false);
            } else if (!otherData.grounded)
            {
                otherData.SetStateType(otherData.GetStateType(), false);
            }
            otherData.BeginHurt(attack.pauseTime, knockback, attack.recoverTime);
            //otherData.velocity += ; //Apply after pausetime
        }

        entityData.BeginHitTime(attack.hitTime);

        //=========================================
        // Entity Specific
        //=========================================
        switch (enemyType)
        {
            case Aspect.aspect.Enemy:
                //-- spider chitters now and then when it gets shot
                if (enemy.GetComponent<SpiderAI>() != null && UnityEngine.Random.value < 0.35f && AudioManager.instance != null)
                    AudioManager.instance.PlaySFX("SpiderHit");
                break;
            case Aspect.aspect.NPC:
                break;
            case Aspect.aspect.Player:
                var waterLevel = enemy.GetComponent<WaterLevelPercentScore>();
                waterLevel.DisplayGraphic(attack.recoverTime);
                break;
        }

        //=========================================
        // End of Hit
        //=========================================
        if (attack.type == AttackData.AttackType.OneHit) {
            hitOver = true;
            Destroy(projectile.gameObject);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        //Debug.Log("Hit: " + other.GameObject().name);
        Aspect entity = other.GetComponentInParent<Aspect>();
        if (entity == null) return;
        var gameObj = entity.GameObject();
        //-- water spit fills up the beetle instead of hurting it
        if (gameObj.TryGetComponent(out BeetleScript beetle))
        {
            var projectile = GetComponentInParent<Projectiles>();
            if (this.entity != null && this.entity.aspectName == Aspect.aspect.Player
                && projectile != null && projectile.data is SpellData spell && spell.GetElement() == ISpell.Elements.Water)
            {
                if (hitOver) return;

                hitOver = true;
                beetle.ReceiveWaterShot();
                if (AudioManager.instance != null) AudioManager.instance.PlaySFX("WaterSplash");
                Destroy(projectile.gameObject);
                return;
            }

            if (beetle.IsWaterHitbox(other)) return;
        }
        //Debug.Log(gameObj.name + " is an entity");

        Entity otherData = null;
        switch (entity.aspectName)
        {
            case Aspect.aspect.Enemy:
                otherData = gameObj.GetComponent<EnemyAI>().entityData;
                //Debug.Log(gameObj.name + " is an enemy");
                break;
            case Aspect.aspect.NPC:
                otherData = gameObj.GetComponent<NPC>().entityData;
                //Debug.Log(gameObj.name + " is an NPC");
                break;
            case Aspect.aspect.Player:
                otherData = gameObj.GetComponent<Player>().entityData;
                //Debug.Log(gameObj.name + " is a player");
                break;
        }
        if (otherData == null || otherData == entityData) return;
        if (otherData.invulnerable)
        {
            //Debug.Log(gameObj.name + " is currently invulnerable");
            return;
        }
        ApplyHit(otherData, gameObj, other);
    }
}
