using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class BossFirstButtonUI : MonoBehaviour
{
    [SerializeField] private TMP_Text buttonText;
    [SerializeField] private Color enabledColor = new Color(1f, 0.8f, 0.3f, 1f);
    private Button button;
    private ColorBlock originalColors;
    private bool CanChange => Time.timeScale > 0f && !PauseManager.IsPaused && !TutorialManager.IsRunning;
    private void Awake()
    {
        button = GetComponent<Button>();
        originalColors = button.colors;
        if (buttonText == null) buttonText = GetComponentInChildren<TMP_Text>(true);
    }
    private void OnEnable()
    {
        button.onClick.AddListener(ToggleBossFirst);
        AttackTargeting.Changed += Refresh;
        Refresh(AttackTargeting.BossFirst);
        button.interactable = CanChange;
    }
    private void OnDisable()
    {
        button.onClick.RemoveListener(ToggleBossFirst);
        AttackTargeting.Changed -= Refresh;
        button.colors = originalColors;
    }
    private void Update() { button.interactable = CanChange; }
    public void ToggleBossFirst()
    {
        if (CanChange) AttackTargeting.SetBossFirst(!AttackTargeting.BossFirst);
    }
    private void Refresh(bool enabled)
    {
        if (buttonText != null) buttonText.text = enabled ? "보스 먼저: 켜짐" : "보스 먼저: 꺼짐";
        var colors = originalColors;
        if (enabled)
        {
            colors.normalColor = enabledColor;
            colors.highlightedColor = enabledColor;
            colors.selectedColor = enabledColor;
        }
        button.colors = colors;
    }
}
