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

    [Header("지원 코인 사용")]
    [SerializeField] private Button coinRewardButton;
    [SerializeField, Min(1)] private int coinRewardCost = 30;
    private bool coinBusy;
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
        bool purchaseBusy = DummyIAP.IsBusy;
        if (coinRewardButton != null)
        {
            coinRewardButton.gameObject.SetActive(!rewardClaimed);
            coinRewardButton.interactable = SlimeIAPService.Ready &&
                DummyIAP.Coins >= coinRewardCost && !coinBusy && !purchaseBusy && !adBusy && !restarting;
        }

        if (rewardedButton != null)
        {
            rewardedButton.gameObject.SetActive(!rewardClaimed && ready);
            rewardedButton.interactable = !adBusy && !restarting && !coinBusy && !purchaseBusy;
        }

        if (retryButton != null)
            retryButton.interactable = !adBusy && !restarting && !coinBusy && !purchaseBusy;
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
            resultInfo.text = $"난이도: {GameDifficulty.RunName}\n{message}\n도달 웨이브: {reachedWave}\n" +
                $"플레이 시간: {totalSeconds / 60:00}:{totalSeconds % 60:00}";
        }

        if (resultPanel != null) resultPanel.SetActive(true);
        RefreshButtons();
    }

    public void WatchAdForStartingGold()
    {
        if (!resultShown || restarting || adBusy || coinBusy || DummyIAP.IsBusy || rewardClaimed) return;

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
            SlimeAnalyticsService.Track("ad_reward", "reward", "starting_gold_50");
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

    public void SpendCoinsForStartingGold()
    {
        if (!resultShown || restarting || adBusy || coinBusy || rewardClaimed ||
            !SlimeIAPService.Ready || DummyIAP.IsBusy) return;
        coinBusy = true;
        SetRewardStatus("지원 코인 사용 중...");
        RefreshButtons();
        DummyIAP.Spend(coinRewardCost, ok =>
        {
            if (ok)
            {
                AdRunState.QueuePurchasedReward();
                SlimeAnalyticsService.Track("coin_spend", "amount", coinRewardCost, "where", "starting_gold_50");
            }
            if (this == null) return;
            coinBusy = false;
            if (ok)
            {
                rewardClaimed = true;
                SetRewardStatus("코인 사용 완료! 다음 판 시작 골드 +50");
            }
            else SetRewardStatus("코인 부족 또는 저장 실패. 지급되지 않았습니다.");
            RefreshButtons();
        });
    }

    public void Retry()
    {
        if (!resultShown || restarting || adBusy || coinBusy || DummyIAP.IsBusy) return;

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

        if (!SlimeIAPService.NoAds && enoughPlays && enoughTime && ads != null && ads.IsInterstitialReady())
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
