using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static ScorpionAI;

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
    public float internalCooldownEnd = 0f;
    public float internalCooldownCounter = 120f;
    public float internalCooldownTime;
    public bool isWaterLow = false;
    public float DangerRegenInternalCooldownEnd = 0f;
    public float DangerRegenInternalCooldownCounter = 1000000f;
    public float DangerRegenInternalCooldownTime;
    public bool didDangerRegenOccur = false;
    public override string GiveName()
    {
        return "Water Regen Trinket";
    }
    public override void FixedUpdate(Player player, Entity data, WaterLevelPercentScore script)
    {
        var waterLevel = player.GetComponent<WaterLevelPercentScore>();
        internalCooldownCounter -= internalCooldownTime;
        internalCooldownTime = 1f;
        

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
                waterLevel.IsRegenWater = false;
                DireRegen(didDangerRegenOccur == true);
                //DangerRegenInternalCooldownCounter = 1000000f;
                //DireRegenInternalCoolDown(1);
            }
        }

        /*
        if (internalCooldownCounter <= internalCooldownEnd)
        {
            waterLevel.IsRegenWater = true;
            if (waterLevel.Water() >= 60.0f)
            {
                waterLevel.ExternalEffectWaterRegenAmount = 0.0f;
                internalCooldownTime = 1f;
                internalCooldownCounter = 120f;
                //isWaterLow = false;

            }
            else if (waterLevel.Water() <= 0.0f)
            {
                waterLevel.ExternalEffectWaterRegenAmount = 0.0f;
                internalCooldownTime = 1f;
                internalCooldownCounter = 120f;
                //isWaterLow = false;
            }
            else if (waterLevel.Water() <= 60.0f || waterLevel.Water() >= 20.0f)
            {
                waterLevel.ExternalEffectWaterRegenAmount = 5.0f;
                internalCooldownTime = 1f;
                internalCooldownCounter = 120f;
                //isWaterLow = false;
            }
            waterLevel.WaterEffectRegen();
        }*/
        

    }

    private void StartCoroutine(IEnumerator enumerator)
    {
        throw new NotImplementedException();
    }

    
    public void DireRegen(bool boolean)
    {
        Debug.Log("Counting down");
        while (didDangerRegenOccur == true)
        {
            Debug.Log("Counting down");
            //DangerRegenInternalCooldownEnd;
            DangerRegenInternalCooldownCounter -= DangerRegenInternalCooldownTime;
            DangerRegenInternalCooldownTime = 1;
            if (DangerRegenInternalCooldownCounter <= DangerRegenInternalCooldownEnd)
            {
                didDangerRegenOccur = false;
            }
        }
    }

    public void DireRegenReActive()
    {
        didDangerRegenOccur = false;
    }

    IEnumerator DireRegenInternalCoolDown(float TimerDuration)
    {
        Debug.Log("Counting down");
        yield return new WaitForSeconds(TimerDuration);
        DireRegenReActive();

    }
}