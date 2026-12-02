using UnityEngine;

public enum WeakSpotType
{
    Mouth,
    FireWings,
}

//-- goes on one of the dragon's hit colliders (mouth or a wing)
//-- AttackCollider/ProjectileCollider check for this on whatever collider they hit
[RequireComponent(typeof(Collider))]
public class WeakSpot : MonoBehaviour
{
    [SerializeField] private WeakSpotType type;
    [SerializeField, Min(1f), Tooltip("Damage gets multiplied by this while the spot is open")] private float damageMultiplier = 2f;
    [SerializeField, Tooltip("Only for testing in the editor, the dragon opens and closes it during the fight")] private bool exposed;

    private DragonBoss boss;

    public WeakSpotType Type => type;
    public bool Exposed => exposed;

    void Awake()
    {
        boss = GetComponentInParent<DragonBoss>();
    }

    public void SetExposed(bool on)
    {
        exposed = on;
    }

    //-- closed spots just take normal damage
    public bool TryGetMultiplier(out float scale)
    {
        scale = exposed ? damageMultiplier : 1f;
        return exposed;
    }

    //-- called by the hit code after damage goes through on an open spot
    public void ReportHit()
    {
        if (boss != null) boss.OnWeakSpotHit(this);
    }
}
