using UnityEngine;
using UnityEngine.UI;

public class BeetleScript : NPC
{
    [SerializeField] private Quests rescueQuest;
    [SerializeField] private Conversations rescuedConversation;
    [SerializeField] private Conversations offeringConversation;
    [SerializeField] private TrinketDefinition offeringTrinket;
    [SerializeField, Range(0f, 1f), Tooltip("Chance the beetle gives a gift after being rescued")] private float offeringChance = 0.3f;
    [SerializeField] private RectTransform waterBarFill;
    [SerializeField] private RectTransform waterIcon;
    [SerializeField] private BoxCollider waterHitbox;
    [SerializeField, Min(1)] private int shotsNeeded = 5;

    private bool needsWater;
    private bool rescued;
    private bool offeringPending;
    private int shotsTaken;

    public override Conversations GetConversation()
    {
        if (offeringPending) return offeringConversation;
        return rescued ? rescuedConversation : base.GetConversation();
    }

    //-- drop the gift on the last line of the thank you talk
    public override void OnDialogueLineShown(Conversations conversation, int lineIndex)
    {
        if (!offeringPending || conversation != offeringConversation || lineIndex != conversation.lines.Count - 1)
            return;

        offeringPending = false;
        DropOffering();
    }

    public override void OnDialogueFinished(Player speaker)
    {
        if (rescued || needsWater) return;

        if (!speaker.ongoingQuests.Contains(rescueQuest) && !speaker.completedQuests.Contains(rescueQuest))
        {
            speaker.StartQuest(rescueQuest);
        }

        needsWater = true;
        //-- make the hitbox cover the whole beetle so its easier to hit
        Bounds bounds = promptBoundsRenderer.bounds;
        Vector3 scale = transform.lossyScale;
        waterHitbox.center = transform.InverseTransformPoint(bounds.center);
        waterHitbox.size = new Vector3(bounds.size.x / scale.x, bounds.size.y / scale.y, bounds.size.z / scale.z);
        waterHitbox.enabled = true;

        //-- line between each chunk so you can tell how many shots are left
        for (int i = 1; i < shotsNeeded; i++)
        {
            var divider = new GameObject("Divider", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            divider.SetParent(waterBarFill.parent, false);
            divider.anchorMin = new Vector2((float)i / shotsNeeded, 0f);
            divider.anchorMax = new Vector2((float)i / shotsNeeded, 1f);
            divider.sizeDelta = new Vector2(0.4f, 0f);
            divider.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.8f);
        }
    }

    protected override bool ShowAlternatePrompt(float distance)
    {
        bool showBar = needsWater && distance <= 8f;
        waterBarFill.parent.gameObject.SetActive(showBar);
        if (showBar) waterIcon.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 5f) * 0.12f); //-- pulse so you notice it
        return showBar;
    }

    public bool IsWaterHitbox(Collider other) => other == waterHitbox;

    public void ReceiveWaterShot()
    {
        if (!needsWater) return;

        shotsTaken++;
        float progress = (float)shotsTaken / shotsNeeded;
        entityData.water.Set(entityData.water.GetMax() * progress);
        waterBarFill.anchorMax = new Vector2(progress, 1f);
        if (shotsTaken < shotsNeeded) return;

        needsWater = false;
        rescued = true;
        waterHitbox.enabled = false;
        RecordRescue("npc.beetle.saved"); //-- spawned beetles share the same rescue objective

        if (offeringConversation != null && offeringTrinket != null && Random.value < offeringChance)
        {
            offeringPending = true; //-- the "?" shows he has something to give
            WorldHintFloater.Attach(gameObject, null, "?", visibleWhen: () => offeringPending);
        }
    }

    //-- set the gift on the ground just beside the beetle
    //-- https://discussions.unity.com/t/raycast-from-a-point-straight-down/118532
    private void DropOffering()
    {
        Bounds bounds = promptBoundsRenderer.bounds;
        Vector3 position = new Vector3(bounds.max.x + 0.65f, transform.position.y, bounds.center.z);
        if (Physics.Raycast(position + Vector3.up * 4f, Vector3.down, out RaycastHit ground,
            8f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
        {
            position.y = ground.point.y;
        }

        GameObject pickup = Instantiate(offeringTrinket.prefab, position + Vector3.up * 0.45f, Quaternion.identity); //-- a bit above the sand so it doesn't clip
        offeringTrinket.Initialize(pickup);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        UpdateAnim();
    }
    void UpdateAnim()
    {
        var animator = entityData.animator;
        if (animator == null) return;

        animator.SetBool("Hydrated", rescued);
    }
}
