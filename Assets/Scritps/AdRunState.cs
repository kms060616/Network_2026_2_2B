using UnityEngine;

// Attach to no object. Shared state for the current application session.
public static class AdRunState
{
    private const string BonusKey = "slime_pending_ad_gold";
    public const int RewardGold = 50;

    public static int CompletedRuns { get; private set; }
    public static float LastInterstitialTime { get; private set; } = -999999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        CompletedRuns = 0;
        LastInterstitialTime = -999999f;
    }

    public static void RecordCompletedRun()
    {
        CompletedRuns++;
    }

    public static void RecordInterstitial()
    {
        LastInterstitialTime = Time.realtimeSinceStartup;
        RecordLocalCount("interstitial");
    }

    public static void QueueReward()
    {
        PlayerPrefs.SetInt(BonusKey, RewardGold);
        RecordLocalCount("rewarded");
        PlayerPrefs.Save();
    }

    // 코인 사용 보상은 광고 통계에 포함하지 않습니다.
    public static void QueuePurchasedReward()
    {
        PlayerPrefs.SetInt(BonusKey, RewardGold);
        PlayerPrefs.Save();
    }

    public static int ConsumeStartingBonus()
    {
        int bonus = PlayerPrefs.GetInt(BonusKey, 0);
        PlayerPrefs.DeleteKey(BonusKey);
        PlayerPrefs.Save();
        return bonus > 0 ? RewardGold : 0;
    }

    private static void RecordLocalCount(string kind)
    {
        string key = "ad_" + kind;
        int count = PlayerPrefs.GetInt(key, 0) + 1;
        PlayerPrefs.SetInt(key, count);
        PlayerPrefs.Save();
        Debug.Log($"Local adstats {kind}: {count}");
    }
}
