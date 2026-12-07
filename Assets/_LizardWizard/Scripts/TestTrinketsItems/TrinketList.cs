using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class TrinketList
{

    public Trinket trinketItem;
    public string trinketName;


    public TrinketList(Trinket newtrinketItem, string newtrinketName)
    {
        trinketItem = newtrinketItem;
        trinketName = newtrinketName;
    }
}
