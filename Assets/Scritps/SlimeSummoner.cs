using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class SlimeSummoner : MonoBehaviour
{
    [SerializeField] private Transform board;
    [SerializeField] private SlimeUnit slimePrefab;
    [SerializeField] private SlimeData[] summonData;
    [SerializeField] private TMP_Text goldText;

    [SerializeField, Min(0)] private int startingGold = 100;
    [SerializeField, Min(1)] private int summonCost = 20;

    [SerializeField] private WaveManager waveManager;
    private int gold;

    private void Awake()
    {
        gold = startingGold + SlimeIAPService.PermanentStartingGold + AdRunState.ConsumeStartingBonus();
        UpdateGoldText();
    }

    private void OnEnable()
    {
        EnemyHealth.EnemyDefeated += AddGold;
    }

    private void OnDisable()
    {
        EnemyHealth.EnemyDefeated -= AddGold;
    }

    private void AddGold(int amount)
    {
        gold += amount;
        UpdateGoldText();
    }

    private void UpdateGoldText()
    {
        if (goldText != null)
            goldText.text = $"골드: {gold}";
    }

    public void Summon()
    {
        if (TutorialManager.IsRunning)
        {
            if (!PauseManager.IsPaused && Time.timeScale > 0f)
                TutorialManager.Instance.HandleSummon();
            return;
        }
        if (PauseManager.IsPaused)
            return;
        if (waveManager != null && waveManager.IsGameEnded)
            return;
        if (board == null || slimePrefab == null)
        {
            Debug.LogError("Board와 Slime 프리팹을 연결해주세요.", this);
            return;
        }

        if (gold < summonCost)
        {
            Debug.Log("골드가 부족합니다.", this);
            return;
        }

        List<BoardCell> emptyCells = new();

        foreach (Transform child in board)
        {
            if (child.TryGetComponent(out BoardCell cell) &&
                cell.IsEmpty)
            {
                emptyCells.Add(cell);
            }
        }

        if (emptyCells.Count == 0)
        {
            Debug.Log("소환할 빈칸이 없습니다.", this);
            return;
        }

        SlimeGrade grade = Random.value < 0.8f
            ? SlimeGrade.Common
            : SlimeGrade.Rare;

        List<SlimeData> candidates = new();

        if (summonData != null)
        {
            foreach (SlimeData data in summonData)
            {
                if (data != null && data.grade == grade)
                    candidates.Add(data);
            }
        }

        if (candidates.Count == 0)
        {
            Debug.LogWarning(
                $"{grade} 등급의 소환 데이터를 등록해주세요.",
                this
            );
            return;
        }

        SlimeData selectedData =
            candidates[Random.Range(0, candidates.Count)];

        BoardCell selectedCell =
            emptyCells[Random.Range(0, emptyCells.Count)];

        SlimeUnit unit = Instantiate(
            slimePrefab,
            selectedCell.transform.position,
            Quaternion.identity,
            board
        );

        unit.Initialize(selectedData);

        if (!unit.TryMoveTo(selectedCell))
        {
            Destroy(unit.gameObject);
            return;
        }

        gold -= summonCost;
        UpdateGoldText();
    }

    public int GetSellPrice(SlimeUnit unit)
    {
        if (unit == null || unit.Data == null)
            return 0;

        int multiplier = unit.Data.grade switch
        {
            SlimeGrade.Common => 1,
            SlimeGrade.Rare => 2,
            SlimeGrade.Hero => 4,
            SlimeGrade.Legendary => 8,
            _ => 0
        };

        return Mathf.FloorToInt(summonCost * 0.5f * multiplier);
    }

    public bool TrySell(SlimeUnit unit)
    {
        if (TutorialManager.IsRunning) return false;
        if (PauseManager.IsPaused)
            return false;
        if (waveManager != null && waveManager.IsGameEnded)
            return false;

        if (board == null ||
            unit == null ||
            unit.Data == null ||
            !unit.isActiveAndEnabled ||
            !unit.transform.IsChildOf(board))
        {
            return false;
        }

        int price = GetSellPrice(unit);

        if (!unit.TryRemoveFromBoard())
            return false;

        AddGold(price);
        return true;
    }

    public int CurrentGold => gold;

    public bool TryUpgrade(SlimeUnit unit)
    {
        if (TutorialManager.IsRunning) return false;
        if (PauseManager.IsPaused)
            return false;
        if (waveManager != null && waveManager.IsGameEnded)
            return false;

        if (board == null ||
            unit == null ||
            !unit.isActiveAndEnabled ||
            !unit.transform.IsChildOf(board) ||
            unit.CurrentCell == null ||
            unit.CurrentCell.Occupant != unit.gameObject ||
            !unit.CanUpgrade)
        {
            return false;
        }

        int cost = unit.UpgradeCost;

        if (gold < cost)
        {
            Debug.Log("강화할 골드가 부족합니다.", this);
            return false;
        }

        if (!unit.TryUpgrade())
            return false;

        gold -= cost;
        UpdateGoldText();

        return true;
    }

    public void GrantGold(int amount)
    {
        if (amount <= 0)
            return;

        if (waveManager != null && waveManager.IsGameEnded)
            return;

        AddGold(amount);
    }
}
