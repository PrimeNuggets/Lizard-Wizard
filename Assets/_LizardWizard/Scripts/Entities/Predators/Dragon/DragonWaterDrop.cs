using System;
using UnityEngine;

//-- how much a puddle gives back. lives on the dragon so it can be tuned in the inspector
[Serializable]
public class PuddleSettings
{
    [Min(0f), Tooltip("Water per second while standing in it")] public float refillPerSecond = 15f;
    [Min(0.5f), Tooltip("Seconds before it dries up")] public float lifetime = 8f;
    [Min(0.5f), Tooltip("Width in meters")] public float size = 2f;
}

public class DragonWaterDrop : MonoBehaviour
{
    private Vector3 landingPoint;
    private Quaternion landingRotation;
    private Material waterMaterial;
    private PuddleSettings settings;
    private bool landed;
    private bool playedRechargeSound;

    public static void Spawn(Vector3 position, LayerMask groundLayer, Material material, PuddleSettings settings)
        => Spawn(position, position, groundLayer, material, settings);

    //-- starts at from and lands on the ground under landOn
    public static void Spawn(Vector3 from, Vector3 landOn, LayerMask groundLayer, Material material, PuddleSettings settings)
    {
        landOn.y = Mathf.Max(landOn.y, from.y);
        if (material == null || settings == null || !Physics.Raycast(landOn + Vector3.up * 0.1f, Vector3.down,
            out RaycastHit ground, 100f, groundLayer, QueryTriggerInteraction.Ignore)) return;

        GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        drop.name = "Dragon tear";
        drop.transform.position = from;
        drop.transform.localScale = new Vector3(0.45f, 0.65f, 0.45f);
        drop.GetComponent<Collider>().enabled = false;
        drop.GetComponent<Renderer>().sharedMaterial = material;
        var water = drop.AddComponent<DragonWaterDrop>();
        water.landingPoint = ground.point + ground.normal * 0.06f;
        water.landingRotation = Quaternion.FromToRotation(Vector3.up, ground.normal);
        water.waterMaterial = material;
        water.settings = settings;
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
        surface.transform.localScale = new Vector3(settings.size, 0.035f, settings.size);

        var refill = gameObject.AddComponent<SphereCollider>();
        refill.radius = settings.size * 0.5f;
        refill.isTrigger = true;
        var body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX("WaterSplash");
        Destroy(gameObject, settings.lifetime);
    }

    private void OnTriggerStay(Collider other)
    {
        if (other is CharacterController && other.TryGetComponent(out Player player) && player.entityData != null)
        {
            var water = player.entityData.water;
            float previousWater = water.GetCurrent();
            water.Set(previousWater + settings.refillPerSecond * Time.fixedDeltaTime);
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
