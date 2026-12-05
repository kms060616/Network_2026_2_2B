using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// One independent root object; persists across Title, Lobby and Game.
// Uses Firebase REST APIs, so no Firebase Unity SDK is required.
public class FirebaseAdService : MonoBehaviour
{
    public static FirebaseAdService Instance { get; private set; }

    [Header("Firebase - enter these in the Inspector")]
    [SerializeField] private string apiKey;
    [SerializeField] private string databaseUrl;

    [Header("Network")]
    [SerializeField, Min(1f)] private float retrySeconds = 10f;

    public string IdToken => IsReady ? idToken : "";
    public string DatabaseUrl => databaseUrl;
    public string Uid { get; private set; } = "";
    public bool IsReady => HasValidLogin;
    public bool LoginStarted { get; private set; }
    public string StatusMessage { get; private set; } = "게스트 로그인을 눌러주세요.";
    public string ScoreSaveStatus { get; private set; } = "";
    private string idToken = "";
    private string refreshToken = "";
    private string tokenStorageKey;
    private float expiresAt;
    private bool lastAuthSucceeded;

    private bool HasValidLogin =>
        !string.IsNullOrEmpty(Uid) &&
        !string.IsNullOrEmpty(idToken) &&
        Time.realtimeSinceStartup < expiresAt - 5f;

    [Serializable]
    private class SignupResponse
    {
        public string localId;
        public string idToken;
        public string refreshToken;
        public string expiresIn;
    }

    [Serializable]
    private class ScoreRecord
    {
        public string name;
        public int score;
    }

    private string ScoreStorageKey =>
        "slime_best_wave_" + Hash128.Compute((apiKey ?? "").Trim()).ToString();

    public void SaveBestScore(int reachedWave)
    {
        int candidate = Mathf.Max(0, reachedWave);
        int best = Mathf.Max(PlayerPrefs.GetInt(ScoreStorageKey, 0), candidate);
        PlayerPrefs.SetInt(ScoreStorageKey, best);
        PlayerPrefs.Save();
        ScoreSaveStatus = "최고 기록 저장 대기 중...";
        Debug.Log("Score save queued. Best wave: " + best, this);
    }

    [Serializable]
    private class RefreshResponse
    {
        public string user_id;
        public string id_token;
        public string refresh_token;
        public string expires_in;
    }

    [Serializable]
    private class ErrorBody
    {
        public ErrorDetail error;
    }

    [Serializable]
    private class ErrorDetail
    {
        public string message;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        // Put this component on a separate root object, not on Canvas or Game managers.
        DontDestroyOnLoad(gameObject);
    }

    public void GuestLogin()
    {
        if (LoginStarted) return;
        apiKey = apiKey == null ? "" : apiKey.Trim();
        databaseUrl = databaseUrl == null ? "" : databaseUrl.Trim().TrimEnd('/');

        if (string.IsNullOrEmpty(apiKey) ||
            !Uri.TryCreate(databaseUrl, UriKind.Absolute, out Uri databaseUri) ||
            databaseUri.Scheme != "https" ||
            !(databaseUri.Host.EndsWith(".firebaseio.com", StringComparison.OrdinalIgnoreCase) ||
              databaseUri.Host.EndsWith(".firebasedatabase.app", StringComparison.OrdinalIgnoreCase)) ||
            databaseUri.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(databaseUri.Query))
        {
            StatusMessage = "Api Key와 Database Url 설정을 확인해주세요.";
            Debug.LogError("FirebaseAdService: enter Api Key and the HTTPS Realtime Database root URL in the Inspector.", this);
            return;
        }

        tokenStorageKey = "slime_firebase_refresh_" + Hash128.Compute(apiKey).ToString();
        refreshToken = PlayerPrefs.GetString(tokenStorageKey, "");

        LoginStarted = true;
        StatusMessage = "게스트 로그인 중...";
        StartCoroutine(MaintainLogin());
        StartCoroutine(SyncAdCounts());
        StartCoroutine(SyncBestScore());
    }

    private IEnumerator MaintainLogin()
    {
        while (true)
        {
            lastAuthSucceeded = false;

            if (string.IsNullOrEmpty(refreshToken))
                yield return SignUpAnonymous();
            else
                yield return RefreshLogin();

            if (lastAuthSucceeded)
            {
                // Renew before the ID token expires; works while the game is paused.
                float wait = Mathf.Max(1f, expiresAt - Time.realtimeSinceStartup - 60f);
                yield return new WaitForSecondsRealtime(wait);
            }
            else
            {
                yield return new WaitForSecondsRealtime(Mathf.Max(1f, retrySeconds));
            }
        }
    }

    private IEnumerator SignUpAnonymous()
    {
        string url = "https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=" +
            UnityWebRequest.EscapeURL(apiKey);

        using (UnityWebRequest request = JsonRequest(url, "POST", "{\"returnSecureToken\":true}"))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                StatusMessage = "로그인 실패. 설정과 인터넷 연결을 확인해주세요. 잠시 후 자동 재시도합니다.";
                Debug.LogWarning($"Firebase anonymous login failed (HTTP {request.responseCode}): {ReadError(request)}", this);
                yield break;
            }

            SignupResponse response = null;
            try { response = JsonUtility.FromJson<SignupResponse>(request.downloadHandler.text); }
            catch (Exception) { Debug.LogWarning("Firebase returned an unreadable login response.", this); }

            if (response != null)
                ApplyLogin(response.localId, response.idToken, response.refreshToken, response.expiresIn);
        }
    }

    private IEnumerator RefreshLogin()
    {
        string url = "https://securetoken.googleapis.com/v1/token?key=" +
            UnityWebRequest.EscapeURL(apiKey);
        string body = "grant_type=refresh_token&refresh_token=" +
            UnityWebRequest.EscapeURL(refreshToken);

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
            request.timeout = 20;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                string error = ReadError(request);
                StatusMessage = "로그인 복원 실패. 잠시 후 자동 재시도합니다.";
                Debug.LogWarning($"Firebase login refresh failed (HTTP {request.responseCode}): {error}", this);

                // A temporary network failure must not create a different guest account.
                if (error == "INVALID_REFRESH_TOKEN" || error == "TOKEN_EXPIRED" || error == "USER_NOT_FOUND")
                {
                    refreshToken = "";
                    idToken = "";
                    Uid = "";
                    PlayerPrefs.DeleteKey(tokenStorageKey);
                    PlayerPrefs.Save();
                }
                yield break;
            }

            RefreshResponse response = null;
            try { response = JsonUtility.FromJson<RefreshResponse>(request.downloadHandler.text); }
            catch (Exception) { Debug.LogWarning("Firebase returned an unreadable refresh response.", this); }

            if (response != null)
                ApplyLogin(response.user_id, response.id_token, response.refresh_token, response.expires_in);
        }
    }

    private void ApplyLogin(string uid, string token, string refresh, string lifetime)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(token) || string.IsNullOrEmpty(refresh))
        {
            Debug.LogWarning("Firebase login response is missing required fields.", this);
            return;
        }

        if (!float.TryParse(lifetime, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float seconds)) seconds = 3600f;

        bool firstLoginThisSession = string.IsNullOrEmpty(Uid);
        Uid = uid;
        idToken = token;
        refreshToken = refresh;
        expiresAt = Time.realtimeSinceStartup + Mathf.Max(1f, seconds);
        PlayerPrefs.SetString(tokenStorageKey, refreshToken);
        PlayerPrefs.Save();
        lastAuthSucceeded = true;
        StatusMessage = "로그인 완료!";

        // Never log API requests, ID tokens or refresh tokens.
        if (firstLoginThisSession)
            Debug.Log("Firebase guest login ready. UID: " + Uid, this);
    }

    private IEnumerator SyncAdCounts()
    {
        string savedUid = "";
        int savedInterstitial = -1;
        int savedRewarded = -1;

        while (true)
        {
            if (!HasValidLogin)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                continue;
            }

            int interstitial = Mathf.Max(0, PlayerPrefs.GetInt("ad_interstitial", 0));
            int rewarded = Mathf.Max(0, PlayerPrefs.GetInt("ad_rewarded", 0));
            string currentUid = Uid;

            if (savedUid == currentUid && savedInterstitial == interstitial && savedRewarded == rewarded)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                continue;
            }

            string url = databaseUrl + "/adstats/" + UnityWebRequest.EscapeURL(currentUid) +
                ".json?auth=" + UnityWebRequest.EscapeURL(idToken);
            string json = "{\"interstitial\":" + interstitial + ",\"rewarded\":" + rewarded + "}";
            bool success;

            using (UnityWebRequest request = JsonRequest(url, "PATCH", json))
            {
                yield return request.SendWebRequest();
                success = request.result == UnityWebRequest.Result.Success;

                if (success)
                {
                    savedUid = currentUid;
                    savedInterstitial = interstitial;
                    savedRewarded = rewarded;
                    Debug.Log($"Firebase adstats saved: interstitial={interstitial}, rewarded={rewarded}", this);
                }
                else
                {
                    // Do not print request.error: some network errors include the authenticated URL.
                    Debug.LogWarning($"Firebase adstats save failed (HTTP {request.responseCode}). Check Database URL, rules and connectivity.", this);
                }
            }

            yield return new WaitForSecondsRealtime(success ? 0.5f : Mathf.Max(1f, retrySeconds));
        }
    }

    private IEnumerator SyncBestScore()
    {
        string savedUid = "";
        int savedScore = -1;

        while (true)
        {
            if (!HasValidLogin || !PlayerPrefs.HasKey(ScoreStorageKey))
            {
                yield return new WaitForSecondsRealtime(0.5f);
                continue;
            }

            int candidate = Mathf.Max(0, PlayerPrefs.GetInt(ScoreStorageKey, 0));
            string currentUid = Uid;

            if (savedUid == currentUid && candidate <= savedScore)
            {
                ScoreSaveStatus = "최고 기록 저장 완료";
                yield return new WaitForSecondsRealtime(0.5f);
                continue;
            }

            string url = databaseUrl + "/scores/" + UnityWebRequest.EscapeURL(currentUid) +
                ".json?auth=" + UnityWebRequest.EscapeURL(idToken);
            bool readSucceeded;
            bool exists = false;
            int serverScore = 0;

            using (UnityWebRequest get = UnityWebRequest.Get(url))
            {
                get.timeout = 20;
                yield return get.SendWebRequest();
                readSucceeded = get.result == UnityWebRequest.Result.Success;

                if (readSucceeded)
                {
                    string body = get.downloadHandler.text.Trim();
                    if (body != "null")
                    {
                        try
                        {
                            if (!body.StartsWith("{")) throw new Exception();
                            ScoreRecord record = JsonUtility.FromJson<ScoreRecord>(body);
                            if (record == null || record.score < 0 || record.name == null)
                                throw new Exception();
                            serverScore = record.score;
                            exists = true;
                        }
                        catch (Exception)
                        {
                            readSucceeded = false;
                            Debug.LogWarning("Score record has an unexpected format; it was not overwritten.", this);
                        }
                    }
                }
                else
                {
                    Debug.LogWarning($"Firebase score read failed (HTTP {get.responseCode}). Check scores rules.", this);
                }
            }

            if (!readSucceeded)
            {
                ScoreSaveStatus = "최고 기록 읽기 실패. 재시도합니다.";
                yield return new WaitForSecondsRealtime(Mathf.Max(1f, retrySeconds));
                continue;
            }

            if (exists && serverScore >= candidate)
            {
                savedUid = currentUid;
                savedScore = serverScore;
                PlayerPrefs.SetInt(ScoreStorageKey,
                    Mathf.Max(serverScore, PlayerPrefs.GetInt(ScoreStorageKey, 0)));
                PlayerPrefs.Save();
                ScoreSaveStatus = "최고 기록 유지";
                Debug.Log("Firebase score kept. Best wave: " + serverScore, this);
                continue;
            }

            // Re-check credentials after the read; token renewal may have completed.
            if (!HasValidLogin || Uid != currentUid) continue;

            url = databaseUrl + "/scores/" + UnityWebRequest.EscapeURL(currentUid) +
                ".json?auth=" + UnityWebRequest.EscapeURL(idToken);

            string json = JsonUtility.ToJson(new ScoreRecord
            {
                name = "손님 " + currentUid.Substring(0, Mathf.Min(6, currentUid.Length)),
                score = candidate
            });

            bool saved;
            using (UnityWebRequest put = JsonRequest(url, "PUT", json))
            {
                yield return put.SendWebRequest();
                saved = put.result == UnityWebRequest.Result.Success;
                if (saved)
                {
                    savedUid = currentUid;
                    savedScore = candidate;
                    ScoreSaveStatus = "최고 기록 저장 완료";
                    Debug.Log("Firebase score saved. Best wave: " + candidate, this);
                }
                else
                {
                    ScoreSaveStatus = "최고 기록 저장 실패. 재시도합니다.";
                    Debug.LogWarning($"Firebase score save failed (HTTP {put.responseCode}). Check scores rules.", this);
                }
            }

            yield return new WaitForSecondsRealtime(saved ? 0.5f : Mathf.Max(1f, retrySeconds));
        }
    }

    private static UnityWebRequest JsonRequest(string url, string method, string json)
    {
        UnityWebRequest request = new UnityWebRequest(url, method);
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.timeout = 20;
        return request;
    }

    private static string ReadError(UnityWebRequest request)
    {
        try
        {
            ErrorBody body = JsonUtility.FromJson<ErrorBody>(request.downloadHandler.text);
            if (body != null && body.error != null && !string.IsNullOrEmpty(body.error.message))
                return body.error.message;
        }
        catch (Exception) { }
        return "NETWORK_OR_CONFIGURATION_ERROR";
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
