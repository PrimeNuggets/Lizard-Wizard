using System;
using UnityEngine;


public class Projectiles : MonoBehaviour
{
    [NonSerialized] public GameObject root;
    [NonSerialized] public SpellData data;
    [NonSerialized] public Vector3 velocity;
    public Vector3 fireOffset;

    private float traveled;
    [NonSerialized] public float range = -1f;
    [NonSerialized] public Vector2 decel;
    [NonSerialized] public float lifeTime = 1f;
    [NonSerialized] public float dropLifeTime = 0.6f;
    [NonSerialized] public bool externallyMoved = false;
    Entity rootData;
    private bool dropping;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        var projCollider = GetComponentInChildren<ProjectileCollider>();
        //-- enemies don't have a Player component, so check what actually fired it (dragon fireballs go through here too)
        if (root.TryGetComponent(out Player player)) rootData = player.entityData;
        else if (root.TryGetComponent(out EnemyAI enemy)) rootData = enemy.entityData;
        else if (root.TryGetComponent(out NPC npc)) rootData = npc.entityData;
        if (projCollider != null)
        {
            projCollider.entity = root.GetComponent<Aspect>();
            projCollider.entityData = rootData;
        }
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (externallyMoved) return;
        float dt = Time.fixedDeltaTime;
        if (!dropping && range >= 0f && traveled >= range)
        {
            dropping = true;
            lifeTime = dropLifeTime;
        }
        if (dropping)
        {
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            horizontal = Vector3.MoveTowards(
                horizontal,
                Vector3.zero,
                Mathf.Max(0f, decel.x) * dt
            );

            velocity = horizontal + Vector3.up * (velocity.y - decel.y * dt);
        }
        ApplyAimAssist(dt);
        Vector3 displacement = velocity * dt;
        transform.position += displacement;
        traveled += displacement.magnitude;

        if (velocity.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(velocity);

        if (lifeTime <= 0) Destroy(gameObject);
        lifeTime -= dt;
    }
    void OnDestroy()
    {
        Destroy(data);
    }
    void OnCollisionEnter(Collision collision)
    {
        bool entityHit = collision.gameObject.GetComponent<EnemyAI>() != null;
        entityHit |= collision.gameObject.GetComponent<Player>() != null;
        entityHit |= collision.gameObject.GetComponent<NPC>() != null;
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX(data.projHitSnd); //-- hit sound
        if ((data.type == AttackData.AttackType.OneHit && entityHit) || !entityHit) Destroy(gameObject);
    }

    void ApplyAimAssist(float dt)
    {
        velocity = GetAssistedVel(velocity, dt);
    }

    public Vector3 GetAssistedVel(Vector3 incomingVel, float dt)
    {
        //Only apply assist while in range
        if (!data.aimAssist || dropping || root == null || incomingVel.sqrMagnitude < 0.001f) return incomingVel;
        
        Vector3 position = transform.position;
        Vector3 forward = incomingVel.normalized;
        Vector3 direction = forward;
        float angle = data.assistAngle;
        bool foundTarget = false;

        foreach (Collider candidate in Physics.OverlapSphere(position, data.assistRadius, ~0, QueryTriggerInteraction.Collide))
        {
            if (candidate.transform.IsChildOf(root.transform) || candidate.transform.IsChildOf(transform)) continue;

            Entity targetData = null;

            var enemy = candidate.GetComponentInParent<EnemyAI>();
            var player = candidate.GetComponentInParent<Player>();
            var npc = candidate.GetComponentInParent<NPC>();
            var fruit = candidate.GetComponentInParent<CactusFruit>();

            if (enemy != null)
            {
                //NPCs & Players can target enemies
                if (root.GetComponent<EnemyAI>() != null) continue;
                targetData = enemy.entityData;
            } else if (player != null)
            {
                //Enemies & NPCs can target the player
                if (root.GetComponent<Player>() != null) continue;
                targetData = player.entityData;
            } else if (npc != null)
            {
                //Players can target NPCs
                if (root.GetComponent<Player>() == null) continue;
                targetData = npc.entityData;
            } else if (fruit == null || root.GetComponent<Player>() == null) continue; //Players can target cactus fruit
            if (fruit == null && (targetData == null || targetData.health.GetCurrent() <= 0f)) continue;

            if (fruit != null && fruit.currentState != CactusFruit.State.Attached) continue;

            Collider body = candidate;

            if (targetData != null && targetData.entChar != null)
            {
                body = targetData.entChar;
            } else if (fruit != null)
            {
                body = fruit.GetComponent<Collider>();
            }
            if (body == null) continue;

            Vector3 targetPosition = body.bounds.center;
            Vector3 offset = targetPosition - position;

            if (offset.sqrMagnitude < 0.001f || offset.sqrMagnitude > data.assistRadius * data.assistRadius) continue;

            float _angle = Vector3.Angle(forward, offset);
            if (_angle > angle) continue;

            if (Physics.Linecast(position, targetPosition, data.assistBlockers, QueryTriggerInteraction.Ignore)) continue;

            angle = _angle;
            direction = offset.normalized;
            foundTarget = true;
        }

        if (!foundTarget) return incomingVel;
        
        return Vector3.RotateTowards(incomingVel, direction * incomingVel.magnitude, data.assistTurnSpeed * Mathf.Deg2Rad * dt, 0f);
    }
}
