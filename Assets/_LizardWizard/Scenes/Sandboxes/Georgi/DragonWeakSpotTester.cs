using UnityEngine;

//-- sandbox only. stands in for the boss state machine so the weak spots can be playtested
//-- opens the mouth every few seconds, and the wings can be flipped on from the inspector
public class DragonWeakSpotTester : MonoBehaviour
{
    [SerializeField] private DragonBoss dragon;
    [SerializeField, Tooltip("Seconds between charges")] private float restTime = 4f;
    [SerializeField, Tooltip("How long the mouth stays open if nobody stomps it")] private float chargeTime = 3f;
    [SerializeField, Tooltip("Turn on to test the wing weak spots")] private bool fireWings;

    private float timer;

    void OnEnable()
    {
        if (dragon != null) dragon.WeakSpotHit += RestartTimer;
    }

    void OnDisable()
    {
        if (dragon != null) dragon.WeakSpotHit -= RestartTimer;
    }

    void Update()
    {
        if (dragon == null) return;
        if (dragon.WingsActive != fireWings) dragon.SetWingsActive(fireWings);

        timer += Time.deltaTime;
        if (dragon.IsCharging)
        {
            //-- nobody interrupted it, just close back up. the actual breath attack would go off here
            if (timer >= chargeTime) StopCharge();
        }
        else if (timer >= restTime && !dragon.IsRecoiling)
        {
            dragon.SetCharging(true);
            timer = 0f;
        }
    }

    void StopCharge()
    {
        dragon.SetCharging(false);
        timer = 0f;
    }

    void RestartTimer(WeakSpot spot) => timer = 0f;
}
