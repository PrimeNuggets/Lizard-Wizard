/*
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System;
using static Entity;
*/

using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System;
using static Entity;
using Unity.VisualScripting;
using System.Threading.Tasks;
using System.Collections;
using static Aspect;
using System.Collections.Generic;
using static UnityEngine.EventSystems.EventTrigger;

public class WaterLevelPercentScore : MonoBehaviour
{
    //=========================================
    //Entity Data
    [NonSerialized] public Entity entityData;
    [NonSerialized] public Aspect aspect;
    //=============
    //Water Capacity
    //[NonSerialized] public float water;
    //[SerializeField] public Stat water;
    //[SerializeField] public Stat health;
    //[SerializeField] public Terrain terrain;
    //None of the above variables are referenced. therefore unneeded - Xavier
    //=========================================


    //public int waterAmount;
    public TextMeshProUGUI waterLevelPercentText;
    //public Image waterLevelLowTextDisplay;
    public Image healthDangerTextDisplay;
    //private PlayerInput playerInput;

    private CharacterController playerController;
    private Player player;
    private Collider playerCollider;
    public Collider OasisCollider;
    public ParticleSystem hitParticleEffect;
    //Colliders don't need to be public since they grab the appropriate versions dynamically - Xavier
    public Image WaterMeter;

    public float MaxWaterLevel;
    public float WaterMovementMinDrainAmount;
    //public float WaterMovementMaxDrainAmount;
    public float WaterMovementMinSpeed = 0.1f;
    //public float WaterMovementMaxSpeed = 10.0f;
    public float WaterMagicDrainAmount;
    public float WaterTakeDamageDrainAmount;
    public float WaterRestRegenAmount;
    public float ExternalEffectWaterRegenAmount;
    //public float WaterEmptyValue = 0;
    public Image HeartShieldIcon;
    public Image HeartFrailIcon;
    public Image HeartBrokenIcon;
    public Image HeartDamagedIcon;
    private bool IsHeartShieldBroken = false;
    private bool IsInvulnerable = false;
    private float WaterNearEmptyValue = 1f;
    public bool IsRegenWater = false;
    private bool IsNearWaterSource = false; //for water regen sources that exist on the map (excluding trinket effects)
    private bool playedRechargeSound;
    private float oasisHintTime;
    //-- water always shows, the heart hides until you get hit or water gets low
    private List<Graphic> hudGraphics = new List<Graphic>();
    private float hudAlpha = 1f;
    private float hudWakeTimer;
    private float lowWaterPercent = 30f;
    //-- damaged heart pops out from behind the heart like a ring when you get hit
    private Vector3 damagedBaseScale;
    private float ringTimer = -1f;
    private float ringTime = 0.3f;
    private Color waterRingColor = new Color(0.45f, 0.9f, 1f);
    private Color healthRingColor = new Color(1f, 0.25f, 0.25f);
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public void StartScoring(Entity entityTemplate) //Replacing the start method & using player entity data to remove the need for multiple initializations - Xavier
    {
        entityData = entityTemplate;
        SetWater(100); //Force sets current water to 100
        playerCollider = GetComponentInChildren<Collider>(); //Colliders exist in the mesh's skeleton
        playerController = entityData.entChar; //entChar already obtains the character controller - Xavier
        player = GetComponent<Player>();
        OasisCollider = GetComponent<Collider>(); //May want to handle this in the oasis rather than the player if oasis will be spawned
        //hitParticleEffect = GetComponent<ParticleSystem>();
        HeartShieldIcon.gameObject.SetActive(true);
        HeartFrailIcon.gameObject.SetActive(false);
        HeartBrokenIcon.gameObject.SetActive(false);
        HeartDamagedIcon.gameObject.SetActive(false);
        IsHeartShieldBroken = false;
        IsInvulnerable = false;
        healthDangerTextDisplay.gameObject.SetActive(false);
        //waterLevelLowTextDisplay.gameObject.SetActive(false);
        //entityData.water.Set(entityData.water.GetMax());
        Debug.Log(Water().ToString());
        MaxWaterLevel = Water(true);
        //waterAmount = 100;
        //waterLevelPercentText.text = "H20: " + waterAmount + "%";
        waterLevelPercentText.text = WaterText();
        //Debug.Log(entityData.water.GetCurrent().ToString());
        WaterMeter.fillAmount = MaxWaterLevel;
        damagedBaseScale = HeartDamagedIcon.transform.localScale;
        hudGraphics.Clear();
        hudGraphics.Add(HeartShieldIcon);
        hudGraphics.Add(HeartFrailIcon);
        hudGraphics.Add(HeartBrokenIcon);
        hudWakeTimer = 3f;
        //-- dark edge so it all reads on the sand
        AddEdge(WaterMeter.transform.parent.GetComponent<Graphic>());
        AddEdge(HeartShieldIcon);
        AddEdge(HeartFrailIcon);
        AddEdge(HeartBrokenIcon);
        //playerInput = GetComponent<PlayerInput>();
    }

    public float Water(bool max = false)
    {
        return !max ? entityData.water.GetCurrent() : entityData.water.GetMax();
    }

    // FixedUpdate is called once per frame
    void FixedUpdate() 
    {
        if (IsNearWaterSource == false) 
        {
            WaterMovementLoss();
        }
        UpdateText(WaterText());
        MortalDanger();
    }

    void Update()
    {
        UpdateHudFade();
        UpdateDamageRing();
    }

    //-- just a whole number now, the hat fill already shows the amount
    private string WaterText()
    {
        return Mathf.RoundToInt(WaterPercentage()) + "%";
    }

    private void AddEdge(Graphic g)
    {
        if (g == null || g.GetComponent<Outline>() != null) return;
        Outline edge = g.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(0.15f, 0.1f, 0.05f, 0.8f);
        //-- the icons are scaled down, so push the edge out more to keep it about 1.5px on screen
        float scale = Mathf.Max(0.01f, g.transform.localScale.x);
        edge.effectDistance = new Vector2(1.5f, -1.5f) / scale;
    }

    private void UpdateHudFade()
    {
        if (WaterPercentage() < lowWaterPercent) hudWakeTimer = 2f;
        hudWakeTimer -= Time.deltaTime;
        bool awake = hudWakeTimer > 0f;
        //-- quick to show up, slower to go away
        hudAlpha = Mathf.MoveTowards(hudAlpha, awake ? 1f : 0f, Time.deltaTime * (awake ? 6f : 1.5f));
        foreach (Graphic g in hudGraphics)
        {
            if (g != null) g.canvasRenderer.SetAlpha(hudAlpha);
        }
    }

    private void UpdateDamageRing()
    {
        if (ringTimer < 0f) return;
        ringTimer += Time.deltaTime;
        float t = Mathf.Clamp01(ringTimer / ringTime);
        HeartDamagedIcon.transform.localScale = damagedBaseScale * Mathf.Lerp(1f, 1.6f, t);
        HeartDamagedIcon.canvasRenderer.SetAlpha(1f - t);
        if (t >= 1f) ringTimer = -1f;
    }

    private float WaterPercentage()
    {
        return Mathf.Clamp01(Water() / MaxWaterLevel) * 100f;
    }

    private void WaterMovementLoss()
    {
        bool PlayerGrounded = entityData.entChar.isGrounded;
        if (entityData.GetMoveType() == 'H' || (player != null && player.IsTrickBoostMovement)) return;
        //gets player velocity to detrimine how fast the player is going
        if (playerController == null)
        {
            Debug.LogError("Player Controller is Undefined");
            return;
        }
        Vector3 playerVelocity = playerController.velocity;
        if ((playerVelocity.magnitude > WaterMovementMinSpeed) && PlayerGrounded)
        {
            //if player is moving
            SetWater(Water() - (WaterMovementMinDrainAmount * Time.deltaTime));
            if (Water() < 0f)
            {
                SetWater(0);
            }
            // this was to ensure the display would always be 0 and not go further.
            waterLevelPercentText.text = WaterText();
            WaterMeter.fillAmount = WaterPercentage() / 100f;
        }
        else
        {
            //update just to be sure everything is working
            //waterLevelPercentText.text = "H20: " + WaterLevel.ToString("F2") + "%";
            if (Water() < 0f)
            {
                SetWater(0);
            }
            //Debug.Log(entityData.water.GetCurrent().ToString());
        }
    }

    void UpdateText(string text)
    {
        waterLevelPercentText.text = text;
        WaterMeter.fillAmount = WaterPercentage() / 100f;
    }

    void SetWater(float value)
    {
        entityData.water.Set(value);
    }

    public void WaterGain()
    {
        if (entityData.GetMoveType() == 'H') return; //Don't gain water when hurt
        if (playerController == null)
        {
            Debug.LogError("Player Controller is Undefined");
            return;
        }
        //Vector3 playerVelocity = playerController.velocity;
        if (IsNearWaterSource == true)
        {
            //if player is moving
            float previousWater = Water();
            SetWater(previousWater + (WaterRestRegenAmount * Time.deltaTime));
            if (!playedRechargeSound && Water() > previousWater && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX("WaterRecharge");
                playedRechargeSound = true;
            }
            WaterMeter.fillAmount = Water() / MaxWaterLevel;
        }
        else
        {
            //update just to be sure everything is working
            //waterLevelPercentText.text = "H20: " + Water().ToString("F2") + "%";
            if (Water() < 0f)
            {
                SetWater(0);
            }
            waterLevelPercentText.text = WaterText();
            //Debug.Log(entityData.water.GetCurrent().ToString());
        }


    }

    //indepedant water regen for trinkets or other effects that aren't from objects in the world - Ibrahim
    public void WaterEffectRegen()
    {
        
        if (entityData.GetMoveType() == 'H') return; //Don't gain water when hurt
        if (playerController == null)
        {
            Debug.LogError("Player Controller is Undefined");
            return;
        }
        //Vector3 playerVelocity = playerController.velocity;
        if (IsRegenWater == true)
        {
            //if player is moving
            SetWater(Water() + (ExternalEffectWaterRegenAmount * Time.deltaTime));
            WaterMeter.fillAmount = Water() / MaxWaterLevel;
        }
        else
        {
            //update just to be sure everything is working
            //waterLevelPercentText.text = "H20: " + Water().ToString("F2") + "%";
            if (Water() < 0f)
            {
                SetWater(0);
            }
            waterLevelPercentText.text = WaterText();
            //Debug.Log(entityData.water.GetCurrent().ToString());
        }

    }

    private void OnTriggerStay(Collider other)
    {
        if (other.CompareTag("Oasis")) 
        {
            Debug.Log("Getting Water");
            //IsRegenWater = true;
            IsNearWaterSource = true;
            WaterGain();
            if (!TutorialHints.IsDone(TutorialStep.OasisRefill))
            {
                oasisHintTime += Time.deltaTime;
                if (oasisHintTime >= 0.8f) TutorialHints.Complete(TutorialStep.OasisRefill);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Oasis"))
        {
            //IsRegenWater = false;
            IsNearWaterSource = false;
            playedRechargeSound = false;
        }
    }

    public void DisplayShield()
    {
        HeartFrailIcon.gameObject.SetActive(false);
        HeartBrokenIcon.gameObject.SetActive(false); //make sure to hide the other ui when context changes to being healthy

        HeartShieldIcon.gameObject.SetActive(true);
        //StartCoroutine(HeartIconDisplayTimer(3f));
        //IsInvulnerable = false;
    }
    public void DisplayEmptyHealth()
    {
        HeartFrailIcon.gameObject.SetActive(false);
        HeartShieldIcon.gameObject.SetActive(false); //make sure to hide the other ui when context changes to being on death's door, different than before where this was being called.

        HeartBrokenIcon.gameObject.SetActive(true);
        //IsInvulnerable = true;
        //StartCoroutine(HeartIconDisplayTimer(3f));
    }

    public void DisplayDamagedHealth()
    {
        HeartDamagedIcon.gameObject.SetActive(true);
        //-- blue if the water took the hit, red if it went to health
        HeartDamagedIcon.color = Water() > 0 ? waterRingColor : healthRingColor;
        HeartDamagedIcon.transform.localScale = damagedBaseScale;
        ringTimer = 0f;
        hudAlpha = 1f;
        hudWakeTimer = 2f;
    }
    public void DisplayHealth()
    {
        if (Water() > 0 || IsHeartShieldBroken) return;
        HeartShieldIcon.gameObject.SetActive(false); //make sure to hide the other ui when context changes to being on death's door

        HeartFrailIcon.gameObject.SetActive(true);
        //IsInvulnerable = true;
        //StartCoroutine(HeartIconDisplayTimer(12f));
        //IsHeartShieldBroken = entityData.health.GetCurrent() <= 0f;
        IsHeartShieldBroken = true;
    }

    public void DisplayGraphic(float time)
    {
        if (entityData.health.GetCurrent() > 0f && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX("PlayerHit");
            if (UnityEngine.Random.value < 0.2f)
                AudioManager.instance.PlaySFX("PlayerHurtCry");          
        }

        //PlayerDisplayParticle();

        if (Water() > WaterNearEmptyValue) DisplayShield();
        if (Water() <= 0 && !IsHeartShieldBroken) DisplayHealth();
        if (Water() <= 0 && entityData.health.GetCurrent() <= 0f) DisplayEmptyHealth();
        DisplayDamagedHealth();
        StartCoroutine(HeartIconDisplayTimer(time / 60f));
    }

    public void PlayerDisplayParticle()
    {

        //Vector3 hitParticlePoint = player.transform.position;
        //hitParticleEffect.HitFXSpawn(hitParticlePoint);
        ParticleSystem hitParticleSpawnAtPoint = Instantiate(hitParticleEffect, transform.position, Quaternion.identity);
        //hitParticleEffect.Play();
    }

    public void MortalDanger()
    {
        if (Water() <= 0 && IsHeartShieldBroken == true)
        {
            healthDangerTextDisplay.gameObject.SetActive(true);
        }
        if (!IsHeartShieldBroken)
        {
            healthDangerTextDisplay.gameObject.SetActive(false);
        }
    }
    IEnumerator HeartIconDisplayTimer(float TimerDuration)
    {
        //IsInvulnerable = true;

        yield return new WaitForSeconds(TimerDuration);

        HideHealthGraphics();
    }

    
    public void HideHealthGraphics()
    {
        /*
        if (Water() > WaterNearEmptyValue)
        {
            HeartShieldIcon.gameObject.SetActive(false);
        }
        if ((Water() == 0) && IsHeartShieldBroken == false)
        {
            HeartFrailIcon.gameObject.SetActive(false);
        }
        if ((Water() == 0) && IsHeartShieldBroken == true)
        {
            HeartBrokenIcon.gameObject.SetActive(false);
        }

        */
        HeartDamagedIcon.gameObject.SetActive(false);
    } 

}
