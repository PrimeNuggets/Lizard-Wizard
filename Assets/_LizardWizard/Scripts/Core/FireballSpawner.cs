using System.Collections.Generic;
using UnityEngine;

public class FireballSpawner : MonoBehaviour
{
    public GameObject fireball;
    public float timetospawn;
    public float time;
    //-- what a fireball does to the lizard when it connects
    public AttackData fireballAttack;
    private readonly List<GameObject> activeFireballs = new();

    void Update()
    {
        time -= Time.deltaTime;
        if (time < 0f)
        {
            time = timetospawn;
            activeFireballs.RemoveAll(ball => ball == null);
            for (int i = 0; i < 5; i++)
            {
                GameObject ball = Instantiate(fireball, transform.position + Random.onUnitSphere, Quaternion.LookRotation(transform.position));
                activeFireballs.Add(ball);
                Arm(ball);
            }
        }
    }

    public void ClearFireballs()
    {
        foreach (GameObject ball in activeFireballs)
        {
            if (ball == null) continue;
            ball.SetActive(false);
            Destroy(ball);
        }
        activeFireballs.Clear();
        time = 0f;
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
