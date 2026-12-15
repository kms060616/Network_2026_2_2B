using UnityEngine;

// 모든 본진 슬라임이 공유하는 공격 우선순위입니다.
public static class AttackTargeting
{
    private const string BossFirstKey = "slime_boss_first_v1";
    private static bool loaded;
    private static bool bossFirst;
    private static int version;
    public static event System.Action<bool> Changed;
    public static bool BossFirst
    {
        get { LoadPreference(); return bossFirst; }
    }
    public static int Version
    {
        get { LoadPreference(); return version; }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        bossFirst = false;
        version = 0;
        Changed = null;
    }
    private static void LoadPreference()
    {
        if (loaded) return;
        bossFirst = PlayerPrefs.GetInt(BossFirstKey, 0) == 1;
        loaded = true;
    }
    public static void SetBossFirst(bool value)
    {
        LoadPreference();
        if (bossFirst == value) return;
        bossFirst = value;
        version++;
        PlayerPrefs.SetInt(BossFirstKey, value ? 1 : 0);
        PlayerPrefs.Save();
        Changed?.Invoke(value);
    }
    public static EnemyHealth FindTarget(Vector3 origin, float range, int combatId, EnemyHealth current = null)
    {
        float rangeSquared = Mathf.Max(0f, range) * Mathf.Max(0f, range);
        EnemyHealth nearest = null;
        EnemyHealth nearestBoss = null;
        float nearestDistance = float.PositiveInfinity;
        float bossDistance = float.PositiveInfinity;
        bool prioritizeBoss = BossFirst;
        foreach (var enemy in CombatSpace.FindEnemies(combatId))
        {
            if (!IsValid(enemy, origin, rangeSquared, combatId)) continue;
            float distance = ((Vector2)(enemy.transform.position - origin)).sqrMagnitude;
            if (distance < nearestDistance) { nearest = enemy; nearestDistance = distance; }
            if (prioritizeBoss && distance < bossDistance && IsMainBoss(enemy))
            {
                nearestBoss = enemy;
                bossDistance = distance;
            }
        }
        if (nearestBoss != null) return nearestBoss;
        return IsValid(current, origin, rangeSquared, combatId) ? current : nearest;
    }
    private static bool IsValid(EnemyHealth enemy, Vector3 origin, float rangeSquared, int combatId)
    {
        return enemy != null && enemy.isActiveAndEnabled && !enemy.IsDead && enemy.CombatId == combatId &&
            ((Vector2)(enemy.transform.position - origin)).sqrMagnitude <= rangeSquared;
    }
    private static bool IsMainBoss(EnemyHealth enemy)
    {
        return enemy.TryGetComponent(out BossTimer boss) && boss.isActiveAndEnabled && boss.IsAlive;
    }
}
