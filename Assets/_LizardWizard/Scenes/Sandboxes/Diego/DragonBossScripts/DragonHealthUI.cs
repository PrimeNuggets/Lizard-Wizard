using UnityEngine;
using UnityEngine.UI;

public class DragonHealthUI : MonoBehaviour
{
    [SerializeField] private Slider dragonHealthBar;
    [SerializeField] private DragonBossHealth healthSource;

    public void ShowHealth()
    {
        dragonHealthBar.gameObject.SetActive(true);
    }

    public void HideHealth()
    {
        dragonHealthBar.gameObject.SetActive(false);
    }

    public void UpdateHealth(float currentHP, float maxHP)
    {
        if (maxHP <= 0f)
        {
            dragonHealthBar.value = 0f;
            return;
        }

        dragonHealthBar.value = Mathf.Clamp01(currentHP / maxHP);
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
