using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DifficultySelectUI : MonoBehaviour
{
    [SerializeField] private DifficultyTable difficultyTable;
    [SerializeField] private Button easyButton;
    [SerializeField] private Button normalButton;
    [SerializeField] private Button hardButton;
    [SerializeField] private TMP_Text selectedText;
    [SerializeField] private Color selectedColor = new Color(1f, 0.8f, 0.3f, 1f);
    private ColorBlock easyColors, normalColors, hardColors;

    private void Awake()
    {
        if (easyButton != null) easyColors = easyButton.colors;
        if (normalButton != null) normalColors = normalButton.colors;
        if (hardButton != null) hardColors = hardButton.colors;
    }
    private void OnEnable()
    {
        if (easyButton != null) easyButton.onClick.AddListener(SelectEasy);
        if (normalButton != null) normalButton.onClick.AddListener(SelectNormal);
        if (hardButton != null) hardButton.onClick.AddListener(SelectHard);
        Refresh();
    }
    private void OnDisable()
    {
        if (easyButton != null) { easyButton.onClick.RemoveListener(SelectEasy); easyButton.colors = easyColors; }
        if (normalButton != null) { normalButton.onClick.RemoveListener(SelectNormal); normalButton.colors = normalColors; }
        if (hardButton != null) { hardButton.onClick.RemoveListener(SelectHard); hardButton.colors = hardColors; }
    }
    public void SelectEasy() { Select(DifficultyType.Easy); }
    public void SelectNormal() { Select(DifficultyType.Normal); }
    public void SelectHard() { Select(DifficultyType.Hard); }
    private void Select(DifficultyType type) { GameDifficulty.Select(type); Refresh(); }
    private void Refresh()
    {
        var selected = GameDifficulty.Selected;
        Highlight(easyButton, easyColors, selected == DifficultyType.Easy);
        Highlight(normalButton, normalColors, selected == DifficultyType.Normal);
        Highlight(hardButton, hardColors, selected == DifficultyType.Hard);
        if (selectedText != null)
        {
            float percent = GameDifficulty.HealthMultiplier(difficultyTable, selected) * 100f;
            selectedText.text = $"선택: {GameDifficulty.DisplayName(selected)}\n일반 적·본진 보스 체력 {percent:0.#}%";
        }
    }
    private void Highlight(Button button, ColorBlock original, bool selected)
    {
        if (button == null) return;
        if (selected)
        {
            original.normalColor = selectedColor;
            original.highlightedColor = selectedColor;
            original.selectedColor = selectedColor;
        }
        button.colors = original;
    }
}
