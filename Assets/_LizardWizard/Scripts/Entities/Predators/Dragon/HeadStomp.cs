using UnityEngine;

//-- goes on a small trigger under the lizard's feet
//-- landing on the dragon's head while it's charging makes the breath blow up in its mouth
public class HeadStomp : AttackCollider
{
    [SerializeField, Tooltip("Damage and hit pause for the stomp. Used instead of whatever spell the lizard has out")] private AttackData stompAttack;
    [SerializeField, Tooltip("How hard the lizard bounces back up off the head")] private float bounce = 10f;

    private Player player;

    void Awake()
    {
        player = GetComponentInParent<Player>();
    }

    //-- replaces AttackCollider's version, same way ProjectileCollider does it
    void OnTriggerEnter(Collider other)
    {
        if (stompAttack == null || player == null || player.entityData == null) return;
        if (!other.TryGetComponent(out WeakSpot spot) || spot.Type != WeakSpotType.Mouth || !spot.Exposed) return;

        //-- only counts when coming down onto it, not running into the side of it
        Entity lizard = player.entityData;
        if (lizard.grounded || lizard.momentum.y > 0f) return;

        EnemyAI dragon = other.GetComponentInParent<EnemyAI>();
        if (dragon == null || dragon.entityData == null || dragon.entityData.invulnerable) return;

        //-- the player's data might not exist yet when Start runs, so grab it again here
        FindData();

        //-- can stomp more than once a fight, the mouth closing after the hit is what stops repeats
        hitOver = false;
        ApplyHit(dragon.entityData, dragon.gameObject, other, stompAttack);

        lizard.momentum.y = bounce;
    }
}
