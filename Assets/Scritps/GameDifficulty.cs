using UnityEngine;

public enum DifficultyType { Easy = 0, Normal = 1, Hard = 2 }

// 컴포넌트로 붙이지 않습니다. 선택값과 이번 판의 설정을 분리합니다.
public static class GameDifficulty
{
    private const string SelectionKey = "slime_selected_difficulty_v1";
    public static DifficultyType Selected
    {
        get
        {
            int value = PlayerPrefs.GetInt(SelectionKey, (int)DifficultyType.Normal);
            return value >= 0 && value <= 2 ? (DifficultyType)value : DifficultyType.Normal;
        }
    }
    public static DifficultyType RunType { get; private set; } = DifficultyType.Normal;
    public static float RunHealthMultiplier { get; private set; } = 1f;
    public static string RunName => DisplayName(RunType);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRun() { RunType = DifficultyType.Normal; RunHealthMultiplier = 1f; }

    public static void Select(DifficultyType type)
    {
        if ((int)type < 0 || (int)type > 2) return;
        PlayerPrefs.SetInt(SelectionKey, (int)type);
        PlayerPrefs.Save();
    }
    public static float HealthMultiplier(DifficultyTable table, DifficultyType type)
    {
        if (table != null) return table.GetHealthMultiplier(type);
        return type switch { DifficultyType.Easy => 0.7f, DifficultyType.Hard => 1.4f, _ => 1f };
    }
    public static void BeginRun(DifficultyTable table)
    {
        RunType = Selected;
        RunHealthMultiplier = HealthMultiplier(table, RunType);
    }
    public static float ScaleHealth(float originalHealth)
    {
        return Mathf.Max(1f, originalHealth * RunHealthMultiplier);
    }
    public static string DisplayName(DifficultyType type)
    {
        return type switch { DifficultyType.Easy => "쉬움", DifficultyType.Hard => "어려움", _ => "보통" };
    }
}
