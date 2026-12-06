using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[System.Serializable]
public abstract class Trinket 
{
    public abstract string GiveName();
    public virtual void FixedUpdate(Player player, Entity data, WaterLevelPercentScore script)
    {

    }

}



public class WaterRegenTrinket : Trinket
{

    public bool isWaterLow = false;
    public bool didDangerRegenOccur = false;
    public override string GiveName()
    {
        return "Water Regen Trinket";
    }
    public override void FixedUpdate(Player player, Entity data, WaterLevelPercentScore script)
    {
        var waterLevel = player.GetComponent<WaterLevelPercentScore>();
        

        //waterLevel.ExternalEffectWaterRegenAmount = 10.0f;
        //waterLevel.WaterEffectRegen();

        //if (waterLevel.Water() = 25f/ En.water.GetMax())

        
        if (waterLevel.Water() <= 10.0f)
        {
            isWaterLow = true;
        }


        while (isWaterLow == true && didDangerRegenOccur == false)
        {
            waterLevel.ExternalEffectWaterRegenAmount = 10.0f;
            waterLevel.IsRegenWater = true;
            waterLevel.WaterEffectRegen();
            if (waterLevel.Water() >= 50.0f)
            {
                isWaterLow = false;
                didDangerRegenOccur = true;
                StartCoroutine(DireRegenInternalCoolDown(60f));
            }
        }

    }

    private void StartCoroutine(IEnumerator enumerator)
    {
        throw new NotImplementedException();
    }


    public void DireRegenReActive()
    {
        didDangerRegenOccur = false;
    }

    IEnumerator DireRegenInternalCoolDown(float CoolDown)
    {
        Debug.Log("Counting down");
        yield return new WaitForSeconds(CoolDown);
        DireRegenReActive();

    }
}