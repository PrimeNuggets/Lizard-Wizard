using UnityEngine;

public class FireballSpawner : MonoBehaviour
{
    public GameObject fireball;
    public float timetospawn;
    public float time;// Start is called once before the first execution of Update after the MonoBehaviour is created
    //-- what a fireball does to the lizard when it connects
    public AttackData fireballAttack;
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        time -= Time.deltaTime;
        if (time < 0f)
        {
            time = timetospawn;
            for (int i = 0; i < 5; i++)
            {
                GameObject ball = Instantiate(fireball, transform.position + Random.onUnitSphere, Quaternion.LookRotation(transform.position));
                Arm(ball);
            }
        }
    }

    //-- set up like the spit so the hitbox knows the dragon shot it (won't hit the dragon) and what attack it is
    void Arm(GameObject ball)
    {
        if (!ball.TryGetComponent(out Projectiles projectile)) return;

        EnemyAI owner = GetComponentInParent<EnemyAI>();
        if (owner == null || fireballAttack == null)
        {
            //-- no dragon to own it (like the test spawner in Main), so it's just for looks
            projectile.enabled = false;
            var hitbox = ball.GetComponentInChildren<ProjectileCollider>();
            if (hitbox != null) hitbox.gameObject.SetActive(false);
            return;
        }

        projectile.root = owner.gameObject;
        projectile.data = Instantiate(fireballAttack);
        //-- fireballSwarming already gets rid of it after its own lifetime
        projectile.lifeTime = float.PositiveInfinity;
    }
}
