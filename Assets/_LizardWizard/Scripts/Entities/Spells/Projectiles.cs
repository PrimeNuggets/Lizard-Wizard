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
}
