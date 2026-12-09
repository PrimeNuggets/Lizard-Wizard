using UnityEngine;

//-- fruit that grows on the cactus. slide past low ones to grab them, or shoot high ones to knock them down
[RequireComponent(typeof(Collider))]
public class CactusFruit : MonoBehaviour
{
    [SerializeField] private float waterAmount = 15f;
    [SerializeField] private float fallGravity = 18f;

    public enum State { Attached, Falling, Grounded }
    private State state = State.Attached;
    public State currentState => state;
    private Vector3 velocity;
    private Vector3 basePos;
    private Vector3 cactusCenter;

    private void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        cactusCenter = transform.parent != null ? transform.parent.position : transform.position;
    }

    private void Update()
    {
        if (state == State.Falling)
        {
            velocity.y -= fallGravity * Time.deltaTime;
            Vector3 pos = transform.position + velocity * Time.deltaTime;
            float groundY = GroundHeight(pos);
            if (pos.y <= groundY)
            {
                pos.y = groundY;
                basePos = pos;
                state = State.Grounded;
            }
            transform.position = pos;
        }
        else if (state == State.Grounded)
        {
            //-- same bounce rhythm as the interact prompt next to the critter
            transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * Mathf.PI) * 0.1f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other is CharacterController && other.TryGetComponent(out Player player) && player.entityData != null)
        {
            Entity target = player.entityData;
            target.water.Set(target.water.GetCurrent() + waterAmount);
            if (AudioManager.instance != null) AudioManager.instance.PlaySFX("FruitPickup");
            Destroy(gameObject);
            return;
        }

        //-- player spit knocks attached fruit off the cactus
        if (state != State.Attached) return;
        var proj = other.GetComponentInParent<Projectiles>();
        if (proj == null || proj.root == null || proj.root.GetComponent<Player>() == null) return;

        TryKnockDown();
        Destroy(proj.gameObject);
    }

    public bool TryKnockDown()
    {
        if (state != State.Attached) return false;
        state = State.Falling;
        transform.SetParent(null, true);

        //-- pop slightly away from the cactus so it lands clear of the spikes
        Vector3 away = transform.position - cactusCenter;
        away.y = 0f;
        away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.forward;
        velocity = away * 2.2f + Vector3.up * 2.4f;
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX("WaterSplash");
        return true;
    }

    private float GroundHeight(Vector3 pos)
    {
        if (Terrain.activeTerrain != null)
            return Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y + 0.35f;
        return cactusCenter.y + 0.35f;
    }
}
