using UnityEngine;

public class DragonArenaGate : MonoBehaviour
{
    [SerializeField] private DragonBoss dragon;
    [SerializeField] private BoxCollider barrier;
    [SerializeField] private TextMesh sign;
    [SerializeField, Min(0)] private int crittersRequired = 3;
    [SerializeField, Min(0)] private int spidersRequired = 3;
    [SerializeField, Min(1f), Tooltip("Distance from the arena center that counts as inside. Walls sit around 26")]
    private float sealedRadius = 26.5f;
    [SerializeField, Min(1f), Tooltip("How high above the arena floor counts as inside")]
    private float sealedHeight = 22f;

    private const string TitleColor = "#FFD36B";
    private const string DoneColor = "#8CF07A";

    private int lastCritters = -1;
    private int lastSpiders = -1;
    private bool unlocked;
    private Player player;
    private Vector3 lastOutside;
    private bool hasLastOutside;

    private void Start()
    {
        player = FindAnyObjectByType<Player>();
    }

    private void Update()
    {
        int critters = Scoring.FindValue("npc.saved");
        int spiders = Scoring.FindValue("spider.killed");
        if (critters == lastCritters && spiders == lastSpiders) return;
        bool wasTrackingProgress = lastCritters >= 0;
        lastCritters = critters;
        lastSpiders = spiders;

        unlocked = critters >= crittersRequired && spiders >= spidersRequired;
        barrier.enabled = !unlocked;
        if (unlocked) dragon.gameObject.SetActive(true);
        sign.text = unlocked
            ? $"<color={TitleColor}><b>Dragon Arena</b></color>\n<color={DoneColor}>Entrance open</color>"
            : $"<color={TitleColor}><b>Dragon Arena</b></color>\n"
              + Requirement("Critters helped", critters, crittersRequired) + "\n"
              + Requirement("Spiders defeated", spiders, spidersRequired);
        if (unlocked)
        {
            if (wasTrackingProgress && AudioManager.instance != null)
                AudioManager.instance.PlaySFX("DragonGateUnlock");
            enabled = false;
        }
    }

    //-- turns the line green once it's done
    private static string Requirement(string label, int have, int need)
    {
        string line = $"{label} {Mathf.Min(have, need)}/{need}";
        return have >= need ? $"<color={DoneColor}>{line}</color>" : line;
    }

    //-- the barrier box misses some gaps in the broken walls, so if the lizard sneaks in
    //-- before it's open just put it back where it was last standing outside
    private void LateUpdate()
    {
        if (unlocked || player == null) return;

        CharacterController controller = player.entityData != null ? player.entityData.entChar : null;
        Vector3 pos = player.transform.position;
        if (!IsInside(pos))
        {
            //-- only spots on the ground. saving mid jump kept putting it back in the air every frame
            //-- while it pushed on the barrier, so it could hang there and flip forever
            if (controller != null && controller.isGrounded)
            {
                lastOutside = pos;
                hasLastOutside = true;
            }
            return;
        }
        if (!hasLastOutside) return;

        if (controller != null) controller.enabled = false;
        player.transform.position = lastOutside;
        if (controller != null) controller.enabled = true;
        if (player.entityData != null) player.entityData.momentum = Vector3.zero;
    }

    private bool IsInside(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        if (local.y < -2f || local.y > sealedHeight) return false;
        return new Vector2(local.x, local.z).sqrMagnitude < sealedRadius * sealedRadius;
    }
}
