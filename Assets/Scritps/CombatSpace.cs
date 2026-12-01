using System.Collections.Generic;
using UnityEngine;

// 파견 전장은 (100, 0)을 중심으로 사용합니다.
public static class CombatSpace
{
    public static readonly Vector3 DispatchCenter = new Vector3(100f, 0f, 0f);
    public static int DispatchSession { get; private set; } = 1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { DispatchSession = 1; }
    public static void NextDispatch() { DispatchSession++; }
    public static int At(Vector3 position)
    {
        return Mathf.Abs(position.x - DispatchCenter.x) < 30f &&
            Mathf.Abs(position.y - DispatchCenter.y) < 30f ? DispatchSession : 0;
    }
    public static EnemyHealth[] FindEnemies(int combatId)
    {
        var result = new List<EnemyHealth>();
        foreach (var enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            if (enemy.CombatId == combatId && !enemy.IsDead && enemy.isActiveAndEnabled)
                result.Add(enemy);
        return result.ToArray();
    }
}
