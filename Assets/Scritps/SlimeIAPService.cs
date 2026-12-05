using UnityEngine;

// Title 씬의 DummyIAP와 같은 루트 오브젝트에 붙입니다.
[RequireComponent(typeof(DummyIAP))]
public class SlimeIAPService : MonoBehaviour
{
    public static SlimeIAPService Instance { get; private set; }
    public static bool Ready => Instance != null && DummyIAP.IsReady;
    public static bool NoAds => Ready && DummyIAP.IsOwned("no_ads");
    public static int PermanentStartingGold =>
        Ready && DummyIAP.IsOwned("start_support") ? 50 : 0;
    private string initializedUid = "";
    private float nextAttempt;
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }
    private void Update()
    {
        var auth = FirebaseAdService.Instance;
        if (auth == null || !auth.IsReady) return;
        DummyIAP.UpdateAuth(auth.Uid, auth.IdToken);
        if (initializedUid == auth.Uid && DummyIAP.IsReady) return;
        if (DummyIAP.IsInitializing || DummyIAP.IsBusy || Time.realtimeSinceStartup < nextAttempt) return;
        GetComponent<DummyIAP>().dbUrl = auth.DatabaseUrl;
        nextAttempt = Time.realtimeSinceStartup + 10f;
        string uid = auth.Uid;
        DummyIAP.Init(uid, auth.IdToken, () => initializedUid = uid);
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
