using UnityEngine;

public class TrinketPickUp : MonoBehaviour
{
    public Trinket trinketItem;
    public Trinkets trinketDrop;

    void Start()
    {
        trinketItem = AssignTrinket(trinketDrop);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.tag == "Player")
        {
            Player player = other.GetComponent<Player>();
            AddTrinket(player);
            Destroy(this.gameObject);
        }
    }

    public void AddTrinket(Player player)
    {
        foreach(TrinketList i in player.trinkets)
        {
            if (i.trinketName == trinketItem.GiveName())
            {               
                return;
            }
        }
        player.trinkets.Add(new TrinketList(trinketItem, trinketItem.GiveName()));
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX("TrinketPickup");
    }

    public Trinket AssignTrinket(Trinkets trinketToAssign)
    {
        switch(trinketToAssign)
        {
            case Trinkets.WaterRegenTrinket:
                return new WaterRegenTrinket();
            default:
                return new WaterRegenTrinket();
        }
    }
}

public enum Trinkets
{
    WaterRegenTrinket,
}
