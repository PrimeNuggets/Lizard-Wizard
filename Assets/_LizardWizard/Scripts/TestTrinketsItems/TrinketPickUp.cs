using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TrinketPickUp : MonoBehaviour
{
    public Trinket trinketItem;
    public Trinkets trinketDrop;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        trinketItem = AssignTrinket(trinketDrop);
    }

    // Update is called once per frame
    void Update()
    {
        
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