using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Events;

public class TrinketInventory : MonoBehaviour
{
    public List<InventorySlot> playerTrinkets = new List<InventorySlot>();
    public UnityEvent onInventoryChanged = new UnityEvent();

    public void AddToInventory(TrinketDefinition _trinket, int _amount)
    {
        for (int i = 0; i < playerTrinkets.Count; i++)
        {
            if (playerTrinkets[i].Trinket == _trinket)
            {
                playerTrinkets[i].AddAmount(_amount);
                onInventoryChanged.Invoke();
                return;
            }
        }

        playerTrinkets.Add(new InventorySlot(_trinket, _amount));
        onInventoryChanged.Invoke();
    }
}

[System.Serializable]
public class InventorySlot
{
    public TrinketDefinition Trinket;
    public int amount;
    public InventorySlot(TrinketDefinition _trinket, int _amount)
    {
        Trinket = _trinket;
        amount = _amount;
    }
    public void AddAmount(int value)
    {
        amount += value;
    }
}
