using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SlimeShopUI : MonoBehaviour
{
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button coinButton, noAdsButton, supportButton;
    [SerializeField] private TMP_Text coinButtonText, noAdsButtonText, supportButtonText;
    [Tooltip("기존 게임 시작 버튼. 구매 복원이 끝나기 전에 시작하지 않게 합니다.")]
    [SerializeField] private Button startButton;
    private bool buying;
    private void Awake() { if (startButton != null) startButton.interactable = false; }
    private void OnEnable() { DummyIAP.OnChanged += OnChanged; Refresh(); }
    private void OnDisable() { DummyIAP.OnChanged -= OnChanged; }
    private void Update() { Refresh(); }
    public void Open() { if (shopPanel != null) shopPanel.SetActive(true); Refresh(); }
    public void Close() { if (!buying && shopPanel != null) shopPanel.SetActive(false); }
    public void BuyCoins() { Buy("coin_100"); }
    public void BuyNoAds() { Buy("no_ads"); }
    public void BuySupport() { Buy("start_support"); }
    private void Buy(string id)
    {
        if (!SlimeIAPService.Ready || buying || DummyIAP.IsBusy || DummyIAP.HasPending(id)) return;
        buying = true;
        SetStatus("구매 처리 중...");
        DummyIAP.Buy(id, result =>
        {
            if (this == null) return;
            buying = false;
            switch (result.state)
            {
                case PurchaseState.Success: SetStatus("구매 완료! 혜택이 적용되었습니다."); break;
                case PurchaseState.Cancelled: SetStatus("구매를 취소했습니다. 지급되지 않았습니다."); break;
                case PurchaseState.Failed: SetStatus("구매 실패: " + result.message); break;
                case PurchaseState.AlreadyOwned: SetStatus("이미 보유한 상품입니다."); break;
                case PurchaseState.Pending: SetStatus("결제 승인 대기 중입니다. 완료되면 자동 적용됩니다."); break;
            }
            Refresh();
        });
    }
    private void OnChanged()
    {
        SetStatus(string.IsNullOrEmpty(DummyIAP.LastError)
            ? "서버 구매 정보가 갱신되었습니다." : DummyIAP.LastError);
        Refresh();
    }
    private void SetStatus(string text) { if (statusText != null) statusText.text = text; }
    private void Refresh()
    {
        bool ready = SlimeIAPService.Ready;
        if (startButton != null) startButton.interactable = ready && !buying && !DummyIAP.IsBusy;
        if (coinText != null) coinText.text = ready ? $"지원 코인: {DummyIAP.Coins}" : "상점 정보 불러오는 중...";
        UpdateProduct("coin_100", coinButton, coinButtonText);
        UpdateProduct("no_ads", noAdsButton, noAdsButtonText);
        UpdateProduct("start_support", supportButton, supportButtonText);
        if (!ready && statusText != null)
            statusText.text = string.IsNullOrEmpty(DummyIAP.LastError)
                ? "로그인 후 구매 정보를 불러옵니다." : DummyIAP.LastError;
    }
    private void UpdateProduct(string id, Button button, TMP_Text label)
    {
        if (!SlimeIAPService.Ready) { if (button != null) button.interactable = false; return; }
        var product = DummyIAP.GetProduct(id);
        bool owned = product != null && product.type == ProductType.NonConsumable && DummyIAP.IsOwned(id);
        bool pending = DummyIAP.HasPending(id);
        if (button != null) button.interactable = product != null && !owned && !pending && !buying && !DummyIAP.IsBusy;
        if (label != null) label.text = product == null ? "상품 설정 확인" :
            product.title + "\n" + (owned ? "구매 완료" : pending ? "승인 대기" : product.price);
    }
}
