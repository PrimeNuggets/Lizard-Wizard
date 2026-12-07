using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public class DragonBossHealth : MonoBehaviour
{
    [SerializeField] private EnemyAI bossAI;

    public event Action<float, float> HealthChanged;

    private float lastCurrentHP = float.NaN;
    private float lastMaxHP = float.NaN;

    private bool hasReadHealth;

    private void Update()
    {
        RefreshHealth();
    }

    private void RefreshHealth()
    {
        if (bossAI == null)
        {
            if (hasReadHealth)
            {
                hasReadHealth = false;
                lastCurrentHP = 0f;

                HealthChanged?.Invoke(0f, lastMaxHP);
            }

            return;
        }

        if (!TryGetHealth(out float currentHP, out float maxHP))
        {
            return;
        }

        hasReadHealth = true;

        if (currentHP == lastCurrentHP && maxHP == lastMaxHP)
        {
            return;
        }

        lastCurrentHP = currentHP;
        lastMaxHP = maxHP;

        HealthChanged?.Invoke(currentHP, maxHP);
    }

    public bool TryGetHealth(out float currentHP, out float maxHP)
    {
        currentHP = 0f;
        maxHP = 0f;

        if (bossAI == null || bossAI.entityData == null || bossAI.entityData.health == null)
        {
            return false;
        }

        currentHP = bossAI.entityData.health.GetCurrent();
        maxHP = bossAI.entityData.health.GetMax();

        return true;
    }

    [ContextMenu("Deal 1 Damage")]
    private void HealthRemovalTest()
    {
        if (!TryGetHealth(out float currentHP, out float maxHP))
        {
            Debug.LogWarning("Enemy health unavailable!", this);
            return;
        }

        bossAI.entityData.health.Set(currentHP - 1f);
    }
}
