using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class DispatchManager : MonoBehaviour
{
    [Header("기존 연결")]
    [SerializeField] private BoardInput boardInput;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private SlimeSummoner summoner;
    [SerializeField] private TMP_Text dispatchText;
    [Header("실제 미니보스 프리팹")]
    [SerializeField] private EnemyHealth miniBossPrefab;
    [Header("미니보스")]
    [SerializeField, Min(1f)] private float firstBossHealth = 300f;
    [SerializeField, Min(1f)] private float healthGrowth = 1.5f;
    [SerializeField, Min(0)] private int rewardGold = 100;
    [SerializeField, Min(0.1f)] private float respawnDelay = 15f;
    private readonly List<SlimeUnit> dispatchedUnits = new();
    private EnemyHealth boss;
    private float bossMaxHealth;
    private float respawnRemaining;
    private int defeatedCount;
    private bool bossActive;
    private bool tutorialBattle;
    public bool IsTutorialBattle => tutorialBattle;
    public bool IsBossActive => bossActive;
    public float BossHealth => boss != null ? boss.CurrentHealth : 0f;
    public float BossMaxHealth => boss != null ? boss.MaxHealth : bossMaxHealth;
    public IReadOnlyList<SlimeUnit> DispatchedUnits => dispatchedUnits;

    private void Start()
    {
        bossMaxHealth = Mathf.Max(1f, firstBossHealth);
        if (miniBossPrefab == null)
        {
            Debug.LogError("DispatchManager의 Mini Boss Prefab을 연결해주세요.", this);
            enabled = false;
            return;
        }
        if (!TutorialManager.IsRunning) SpawnMiniBoss();
    }
    public bool BeginTutorialBattle(float health)
    {
        if (!TutorialManager.IsRunning || !isActiveAndEnabled || miniBossPrefab == null ||
            tutorialBattle || boss != null || dispatchedUnits.Count > 0) return false;
        tutorialBattle = true;
        SpawnMiniBoss();
        boss.Configure(Mathf.Max(1f, health), 0);
        return true;
    }
    public void EndTutorialBattle()
    {
        if (!tutorialBattle) return;
        ReturnAllInternal();
        if (boss != null)
        {
            boss.Died -= DefeatMiniBoss;
            boss.gameObject.SetActive(false);
            Destroy(boss.gameObject);
            boss = null;
        }
        tutorialBattle = false;
        bossActive = false;
        respawnRemaining = 0f;
        // 연습 중 발동한 스킬이 다음 보스에 명중하지 않도록 합니다.
        CombatSpace.NextDispatch();
    }
    private bool CanOperate()
    {
        return !PauseManager.IsPaused && Time.timeScale > 0f &&
            boardInput != null && boardInput.isActiveAndEnabled &&
            waveManager != null && !waveManager.IsGameEnded && summoner != null;
    }
    public void DispatchSelected()
    {
        if (TutorialManager.IsRunning &&
            (!tutorialBattle || !TutorialManager.Instance.CanDispatchSelected(boardInput != null ? boardInput.SelectedUnit : null))) return;
        if (!CanOperate() || !bossActive) return;
        var unit = boardInput.SelectedUnit;
        if (unit == null || !unit.TryDispatch()) return;
        dispatchedUnits.Add(unit);
        ArrangeUnits();
        boardInput.ClearSelection();
    }
    private void ArrangeUnits()
    {
        const int columns = 6;
        const float spacingX = 0.65f;
        const float spacingY = 0.7f;
        const float bossGap = 1.8f;

        for (int i = 0; i < dispatchedUnits.Count; i++)
        {
            SlimeUnit unit = dispatchedUnits[i];

            if (unit == null || unit.Data == null)
                continue;

            int row = i / columns;
            int column = i % columns;

            int rowCount = Mathf.Min(
                columns,
                dispatchedUnits.Count - row * columns
            );

            float x = (column - (rowCount - 1) * 0.5f) * spacingX;
            float y = -bossGap - row * spacingY;

            unit.transform.position =
                CombatSpace.DispatchCenter + new Vector3(x, y, 0f);

            if (unit.VisualRenderer != null)
                unit.VisualRenderer.enabled = true;
        }
    }
    public void ReturnAll()
    {
        if (TutorialManager.IsRunning && !TutorialManager.Instance.CanReturnDispatch) return;
        if (CanOperate()) ReturnAllInternal();
    }
    private void ReturnAllInternal()
    {
        for (int i = dispatchedUnits.Count - 1; i >= 0; i--)
        {
            var unit = dispatchedUnits[i];
            if (unit == null || unit.TryReturnFromDispatch()) dispatchedUnits.RemoveAt(i);
        }
    }
    private void Update()
    {
        if (waveManager == null || waveManager.IsGameEnded || Time.timeScale == 0f) return;
        if (TutorialManager.IsRunning && !tutorialBattle) return;
        dispatchedUnits.RemoveAll(unit => unit == null || !unit.IsDispatched);
        if (!bossActive && !tutorialBattle)
        {
            respawnRemaining = Mathf.Max(0f, respawnRemaining - Time.deltaTime);
            if (respawnRemaining <= 0f) SpawnMiniBoss();
        }
    }
    private void SpawnMiniBoss()
    {
        // 이전 장판·메테오는 다음 보스를 공격하지 못하게 전투 번호를 갱신합니다.
        CombatSpace.NextDispatch();
        boss = Instantiate(miniBossPrefab, CombatSpace.DispatchCenter, Quaternion.identity);
        // 본진 보스 프리팹을 사용해도 이동·시간제한은 파견에 적용하지 않습니다.
        if (boss.TryGetComponent(out EnemyMovement movement)) movement.enabled = false;
        if (boss.TryGetComponent(out BossTimer timer)) timer.enabled = false;
        if (boss.TryGetComponent(out EnemySynergyEffect synergy)) synergy.enabled = false;
        boss.Configure(bossMaxHealth, 0);
        boss.Died += DefeatMiniBoss;
        bossActive = true;
        respawnRemaining = 0f;
    }
    private void DefeatMiniBoss()
    {
        if (!bossActive) return;
        bossActive = false;
        if (boss != null) boss.Died -= DefeatMiniBoss;
        if (tutorialBattle)
        {
            ReturnAllInternal();
            // 연습 처치는 골드·누적 처치·보스 강화에 반영하지 않습니다.
            return;
        }
        defeatedCount++;
        summoner.GrantGold(rewardGold);
        ReturnAllInternal();
        bossMaxHealth = Mathf.Min(100000000f, bossMaxHealth * Mathf.Max(1f, healthGrowth));
        respawnRemaining = Mathf.Max(0.1f, respawnDelay);
    }
    private void LateUpdate()
    {
        if (dispatchText == null) return;
        string text = bossActive
            ? $"미니보스 체력: <color=#FF4040>{BossHealth:0.#}/{BossMaxHealth:0.#}</color>"
            : $"재등장: {Mathf.CeilToInt(respawnRemaining)}초";
        dispatchText.text = text + $"\n처치 보상: {rewardGold}G\n누적 처치: {defeatedCount}";
    }
    private void OnDestroy()
    {
        if (boss != null) boss.Died -= DefeatMiniBoss;
    }
}
