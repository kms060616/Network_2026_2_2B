using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ResultUI : MonoBehaviour
{
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text resultInfo;
    [SerializeField] private Button retryButton;

    [Header("광고")]
    [SerializeField] private Button rewardedButton;
    [SerializeField] private TMP_Text rewardStatusText;
    [SerializeField, Min(0f)] private float adCooldown = 30f;

    private bool restarting;
    private bool adBusy;
    private bool resultShown;
    private bool rewardClaimed;

    private void Awake()
    {
        if (resultPanel != null) resultPanel.SetActive(false);
        if (rewardedButton != null) rewardedButton.gameObject.SetActive(false);
        if (rewardStatusText != null) rewardStatusText.text = "";
    }

    private void Update()
    {
        if (!resultShown) return;
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        DummyAds ads = DummyAds.Instance;
        bool ready = ads != null && ads.IsRewardedReady();

        if (rewardedButton != null)
        {
            rewardedButton.gameObject.SetActive(!rewardClaimed && ready);
            rewardedButton.interactable = !adBusy && !restarting;
        }

        if (retryButton != null)
            retryButton.interactable = !adBusy && !restarting;
    }

    public void Show(bool cleared, string message, int reachedWave, float playTime)
    {
        if (!resultShown)
        {
            resultShown = true;
            AdRunState.RecordCompletedRun();

            FirebaseAdService service = FirebaseAdService.Instance;

            if (service != null)
            {
                service.SaveBestScore(reachedWave);
            }
            else
            {
                Debug.LogWarning(
                    "점수를 저장하려면 Login 씬부터 실행해주세요.",
                    this
                );
            }
        }

        int totalSeconds = Mathf.FloorToInt(playTime);
        if (resultTitle != null)
            resultTitle.text = cleared ? "클리어!" : "패배";

        if (resultInfo != null)
        {
            resultInfo.text = $"{message}\n도달 웨이브: {reachedWave}\n" +
                $"플레이 시간: {totalSeconds / 60:00}:{totalSeconds % 60:00}";
        }

        if (resultPanel != null) resultPanel.SetActive(true);
        RefreshButtons();
    }

    public void WatchAdForStartingGold()
    {
        if (!resultShown || restarting || adBusy || rewardClaimed) return;

        DummyAds ads = DummyAds.Instance;
        if (ads == null || !ads.IsRewardedReady())
        {
            SetRewardStatus("광고 준비 중입니다. 잠시 후 다시 시도해주세요.");
            RefreshButtons();
            return;
        }

        adBusy = true;
        SetRewardStatus("광고를 끝까지 보면 다음 판 시작 골드 +50");
        RefreshButtons();
        ads.ShowRewarded(OnRewardClosed);
    }

    private void OnRewardClosed(bool earned)
    {
        adBusy = false;

        if (earned && !rewardClaimed)
        {
            // Guard first, then grant. Closing twice cannot grant twice.
            rewardClaimed = true;
            AdRunState.QueueReward();
            SetRewardStatus("보상 획득! 다음 판 시작 골드 +50");
        }
        else if (!rewardClaimed)
        {
            SetRewardStatus("보상을 받지 못했습니다. 광고가 준비되면 다시 시도할 수 있습니다.");
        }

        RefreshButtons();
    }

    private void SetRewardStatus(string message)
    {
        if (rewardStatusText != null) rewardStatusText.text = message;
        else Debug.Log(message, this);
    }

    public void Retry()
    {
        if (!resultShown || restarting || adBusy) return;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.buildIndex < 0)
        {
            Debug.LogError("현재 씬을 Build Profiles의 Scene List에 추가해주세요.", this);
            return;
        }

        restarting = true;
        RefreshButtons();

        DummyAds ads = DummyAds.Instance;
        bool enoughPlays = AdRunState.CompletedRuns >= 2;
        bool enoughTime = Time.realtimeSinceStartup -
            AdRunState.LastInterstitialTime >= adCooldown;

        if (enoughPlays && enoughTime && ads != null && ads.IsInterstitialReady())
        {
            AdRunState.RecordInterstitial();
            ads.ShowInterstitial(Reload);
        }
        else Reload();
    }

    private void Reload()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
