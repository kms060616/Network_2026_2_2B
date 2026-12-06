using UnityEngine;
using UnityEngine.UI;

public class DispatchPanelUI : MonoBehaviour
{
    [SerializeField] private DispatchManager dispatchManager;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private GameObject panel;
    [SerializeField] private Slider bossHealthSlider;
    public bool IsOpen => panel != null && panel.activeInHierarchy;
    private void Awake() { if (panel != null) panel.SetActive(false); }
    public void Open()
    {
        if (TutorialManager.IsRunning && !TutorialManager.Instance.CanOpenDispatch) return;
        if (PauseManager.IsPaused || dispatchManager == null ||
            waveManager == null || waveManager.IsGameEnded || panel == null) return;
        panel.SetActive(true);
        Refresh();
    }
    public void Close() { if (panel != null) panel.SetActive(false); }
    private void LateUpdate()
    {
        if (panel == null || !panel.activeInHierarchy) return;
        if (waveManager == null || waveManager.IsGameEnded) { Close(); return; }
        Refresh();
    }
    private void Refresh()
    {
        if (dispatchManager == null || bossHealthSlider == null) return;
        bossHealthSlider.gameObject.SetActive(dispatchManager.IsBossActive);
        bossHealthSlider.SetValueWithoutNotify(dispatchManager.BossHealth /
            Mathf.Max(1f, dispatchManager.BossMaxHealth));
    }
}
