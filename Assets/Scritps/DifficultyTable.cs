using UnityEngine;

[CreateAssetMenu(fileName = "DifficultyTable", menuName = "Slime Defense/Difficulty Table")]
public class DifficultyTable : ScriptableObject
{
    [Header("일반 적과 본진 보스 체력 배율")]
    [Min(0.01f)] public float easyHealthMultiplier = 0.7f;
    [Min(0.01f)] public float normalHealthMultiplier = 1f;
    [Min(0.01f)] public float hardHealthMultiplier = 1.4f;

    public float GetHealthMultiplier(DifficultyType type)
    {
        float value = type switch
        {
            DifficultyType.Easy => easyHealthMultiplier,
            DifficultyType.Hard => hardHealthMultiplier,
            _ => normalHealthMultiplier
        };
        return float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? 1f : value;
    }
}
