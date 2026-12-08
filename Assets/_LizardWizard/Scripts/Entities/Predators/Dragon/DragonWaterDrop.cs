using UnityEngine;

public class DragonWaterDrop : MonoBehaviour
{
    private Vector3 landingPoint;
    private Quaternion landingRotation;
    private Material waterMaterial;
    private bool landed;
    private bool playedRechargeSound;

    public static void Spawn(Vector3 position, LayerMask groundLayer, Material material)
    {
        if (material == null || !Physics.Raycast(position + Vector3.up * 0.1f, Vector3.down,
            out RaycastHit ground, 100f, groundLayer, QueryTriggerInteraction.Ignore)) return;

        GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        drop.name = "Dragon tear";
        drop.transform.position = position;
        drop.transform.localScale = new Vector3(0.45f, 0.65f, 0.45f);
        drop.GetComponent<Collider>().enabled = false;
        drop.GetComponent<Renderer>().sharedMaterial = material;
        var water = drop.AddComponent<DragonWaterDrop>();
        water.landingPoint = ground.point + ground.normal * 0.06f;
        water.landingRotation = Quaternion.FromToRotation(Vector3.up, ground.normal);
        water.waterMaterial = material;
    }

    private void Update()
    {
        if (landed) return;
        transform.position = Vector3.MoveTowards(transform.position, landingPoint, 12f * Time.deltaTime);
        if (transform.position != landingPoint) return;

        landed = true;
        GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        surface.name = "Dragon water puddle";
        surface.transform.SetParent(transform, false);
        surface.GetComponent<Collider>().enabled = false;
        surface.GetComponent<Renderer>().sharedMaterial = waterMaterial;
        GetComponent<Renderer>().enabled = false;
        transform.SetPositionAndRotation(landingPoint, landingRotation);
        transform.localScale = Vector3.one;
        surface.transform.localScale = new Vector3(3f, 0.035f, 3f);

        var refill = gameObject.AddComponent<SphereCollider>();
        refill.radius = 1.5f;
        refill.isTrigger = true;
        var body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX("WaterSplash");
        Destroy(gameObject, 20f);
    }

    private void OnTriggerStay(Collider other)
    {
        if (other is CharacterController && other.TryGetComponent(out Player player) && player.entityData != null)
        {
            var water = player.entityData.water;
            float previousWater = water.GetCurrent();
            water.Set(previousWater + 35f * Time.fixedDeltaTime);
            if (!playedRechargeSound && water.GetCurrent() > previousWater && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX("WaterRecharge");
                playedRechargeSound = true;
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other is CharacterController && other.GetComponent<Player>() != null)
            playedRechargeSound = false;
    }
}
