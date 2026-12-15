using UnityEngine;

// Title 씬의 별도 루트 오브젝트에 DummyAnalytics와 함께 붙입니다.
[DefaultExecutionOrder(-700)]
[RequireComponent(typeof(DummyAnalytics))]
public class SlimeAnalyticsService : MonoBehaviour
{
    private static SlimeAnalyticsService instance;
    private static bool warnedMissing;
    private string previousUid = "";
    private string previousToken = "";
    private string previousUrl = "";
    private DummyAnalytics analytics;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; warnedMissing = false; }
    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        analytics = GetComponent<DummyAnalytics>();
    }
    private void Start() { EnsureInitialized(); }
    private void Update() { EnsureInitialized(); }
    private bool EnsureInitialized()
    {
        var auth = FirebaseAdService.Instance;
        if (analytics == null || auth == null || !auth.IsReady) return false;
        string uid = auth.Uid;
        string token = auth.IdToken;
        string url = auth.DatabaseUrl;
        if (DummyAnalytics.IsReady && previousUid == uid && previousToken == token && previousUrl == url) return true;
        analytics.dbUrl = url;
        DummyAnalytics.Init(uid, token);
        if (!DummyAnalytics.IsReady) return false;
        previousUid = uid;
        previousToken = token;
        previousUrl = url;
        return true;
    }
    private static bool CanTrack()
    {
        if (instance != null && instance.EnsureInitialized()) return true;
        if (!warnedMissing)
        {
            warnedMissing = true;
            Debug.LogWarning("행동 기록을 위해 Title의 AnalyticsServices를 연결하고 Login 씬부터 실행해주세요.");
        }
        return false;
    }
    public static void Track(string name)
    {
        if (CanTrack()) DummyAnalytics.Log(name);
    }
    public static void Track(string name, string key, object value)
    {
        if (CanTrack()) DummyAnalytics.Log(name, key, value);
    }
    public static void Track(string name, string key1, object value1, string key2, object value2)
    {
        if (CanTrack()) DummyAnalytics.Log(name, key1, value1, key2, value2);
    }
    private void OnDestroy() { if (instance == this) instance = null; }
}
