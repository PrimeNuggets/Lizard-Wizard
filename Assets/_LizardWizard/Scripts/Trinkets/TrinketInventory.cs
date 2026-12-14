using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Events;

[RequireComponent(typeof(Player))]
public class TrinketInventory : MonoBehaviour
{
    public List<InventorySlot> playerTrinkets = new List<InventorySlot>();
    public UnityEvent onInventoryChanged = new UnityEvent();
    Player player;
    float storedTime;

    void Awake()
    {
        player = GetComponent<Player>();
        storedTime = Time.fixedTime;
    }

    public void AddToInventory(TrinketDefinition _trinket)
    {
        for (int i = 0; i < playerTrinkets.Count; i++)
        {
            if (playerTrinkets[i].Trinket == _trinket)
            {
                playerTrinkets[i].AddAmount(1);
                onInventoryChanged.Invoke();
                return;
            }
        }

        playerTrinkets.Add(new InventorySlot(_trinket));
        Scoring.AddValue("trinkets", 1);
        Scoring.AddValue($"trinkets.{_trinket.internalName}", 1);
        onInventoryChanged.Invoke();
    }
    void FixedUpdate()
    {
        //Passive Trinkets
        foreach (var slot in playerTrinkets)
        {
            switch (slot.Trinket.internalName)
            {
                case "water_regen_trinket":
                    float cooldown = Mathf.Max(5 / slot.amount, 1);
                    if (Time.fixedTime >= storedTime + cooldown) {
                        player.entityData.water.Set(player.entityData.water.GetCurrent() + 5);
                        storedTime = Time.fixedTime;
                    }
                    break;
            }
        }
    }
    public float SpellCostTrinkets(SpellData spell)
    {
        var ret = spell.SpellCost;
        //Passive Trinkets
        foreach (var slot in playerTrinkets)
        {
            switch (slot.Trinket.internalName)
            {
                case "dragon_scale":
                    if (spell.GetElement() == ISpell.Elements.Steam) ret = spell.SpellCost * 0.5f;
                    break;
            }
        }
        return ret;
    }
}

[System.Serializable]
public class InventorySlot
{
    public TrinketDefinition Trinket;
    public int amount;
    public InventorySlot(TrinketDefinition _trinket, int _amount = 1)
    {
        Trinket = _trinket;
        amount = _amount;
    }
    public void AddAmount(int value)
    {
        amount += value;
    }
}
