using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class DragonHealthUI : MonoBehaviour
{
    [SerializeField] private Slider dragonHealthBar;
    [SerializeField] private DragonBossHealth healthSource;
    [SerializeField, Tooltip("Seconds the bar takes to fill up when the fight starts")] private float fillTime = 1.2f;
    private float health = 1f; //-- latest health from the dragon, 0 to 1
    private Coroutine filling;

    public void ShowHealth()
    {
        dragonHealthBar.gameObject.SetActive(true);
        if (!Application.isPlaying) return; //-- the test menu buttons also run outside play mode, no fill there
        if (filling != null) StopCoroutine(filling);
        filling = StartCoroutine(FillUp());
    }

    public void HideHealth()
    {
        if (filling != null) StopCoroutine(filling);
        filling = null;
        dragonHealthBar.gameObject.SetActive(false);
    }

    //-- bar fills up from empty instead of popping in, like most boss intros
    //-- https://discussions.unity.com/t/setting-slider-value-over-time-using-c-script/611160
    private IEnumerator FillUp()
    {
        for (float t = 0f; t < fillTime; t += Time.deltaTime)
        {
            dragonHealthBar.value = Mathf.SmoothStep(0f, health, t / fillTime);
            yield return null;
        }
        dragonHealthBar.value = health;
        filling = null;
    }

    public void UpdateHealth(float currentHP, float maxHP)
    {
        health = maxHP <= 0f ? 0f : Mathf.Clamp01(currentHP / maxHP);
        if (filling == null) dragonHealthBar.value = health; //-- while it fills, the fill catches up on its own
    }

    [ContextMenu("Full Health Testing")]
    private void FullHealthTest()
    {
        ShowHealth();
        UpdateHealth(100f, 100f);
    }

    [ContextMenu("Half Health Testing")]
    private void HalfHealthTest()
    {
        ShowHealth();
        UpdateHealth(50f, 100f);
    }

    [ContextMenu("No Health Testing")]
    private void NoHealthTest()
    {
        ShowHealth();
        UpdateHealth(0f, 100f);
    }

    private void OnEnable()
    {
        healthSource.HealthChanged += UpdateHealth;

        if (healthSource.TryGetHealth(out float currentHP, out float maxHP))
        {
            UpdateHealth(currentHP, maxHP);
        }
    }

    private void OnDisable()
    {
        healthSource.HealthChanged -= UpdateHealth;
    }
}
