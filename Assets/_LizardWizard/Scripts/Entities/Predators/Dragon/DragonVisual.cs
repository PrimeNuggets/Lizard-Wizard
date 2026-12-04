using UnityEngine;

//-- goes next to the dragon's Animator. the boss logic calls these, the animator controller does the rest
public class DragonVisual : MonoBehaviour
{
    private static readonly int Charging = Animator.StringToHash("Charging");
    private static readonly int Flinch = Animator.StringToHash("Flinch");
    private static readonly int Flying = Animator.StringToHash("Flying");

    [SerializeField, Tooltip("The normal wings folded on its back. They hide while the fire wings are out")] private GameObject tuckedWings;

    private Animator animator;

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void SetCharging(bool on)
    {
        if (animator != null) animator.SetBool(Charging, on);
    }

    public void PlayFlinch()
    {
        if (animator != null) animator.SetTrigger(Flinch);
    }

    //-- fire wings only come out in the air, so this also switches to the flying pose (wings flapping, legs hanging)
    public void SetFireWings(bool on)
    {
        if (tuckedWings != null) tuckedWings.SetActive(!on);
        if (animator != null) animator.SetBool(Flying, on);
    }
}
