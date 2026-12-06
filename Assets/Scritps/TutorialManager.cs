using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-500)]
public class TutorialManager : MonoBehaviour
{
    private const string CompletedKey = "slime_tutorial_dispatch_v4";
    public static TutorialManager Instance { get; private set; }
    public static bool IsRunning => Instance != null && Instance.running;
    private static bool replayRequested;

    [Header("보드와 연습 유닛")]
    [SerializeField] private Transform board;
    [SerializeField] private BoardInput boardInput;
    [SerializeField] private SlimeUnit slimePrefab;
    [SerializeField] private SlimeData fireHeroData;

    [Header("메테오 시연")]
    [SerializeField] private EnemyHealth demoEnemyPrefab;
    private SlimeUnit demoUnit;
    private SlimeSkillRunner demoRunner;
    private MeteorImpact demoMeteor;
    private Transform demoRoot;
    private readonly List<EnemyHealth> demoEnemies = new();
    private float demoElapsed;

    [Header("불 속성 시너지 연습")]
    [SerializeField] private SlimeData fireCommonData;
    [SerializeField] private SlimeData fireRareData;
    [SerializeField] private Button synergyButton;
    [SerializeField] private GameObject synergyPanel;
    private bool synergyButtonWasInteractable;
    private bool synergyPanelWasActive;
    private ColorBlock synergyButtonColors;
    private bool synergyOpenRequested;
    private float synergyElapsed;

    [Header("파견 연습")]
    [SerializeField] private DispatchManager dispatchManager;
    [SerializeField] private DispatchPanelUI dispatchPanelUI;
    [SerializeField] private Button dispatchSelectedButton;
    [SerializeField] private Button openDispatchButton;
    [SerializeField] private Button returnDispatchButton;
    [SerializeField] private TMP_Text dispatchGuideText;
    private Transform dispatchEffectRoot;
    private float observationTime;
    private float observedBossHealth;

    public bool CanOpenDispatch => running && (step == Step.DispatchOpen ||
        step == Step.DispatchObserve || step == Step.DispatchReturn);
    public bool CanReturnDispatch => running && step == Step.DispatchReturn;
    public bool CanDispatchSelected(SlimeUnit unit) => running && step == Step.DispatchSend &&
        unit != null && unit == demoUnit && !unit.IsDispatched;

    [Header("안내 UI")]
    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private TMP_Text guideText;
    [SerializeField] private Button finishButton;
    [SerializeField] private Button summonButton;
    [Tooltip("튜토리얼 중 잠글 모드/판매/강화/파견 버튼. 소환·건너뛰기·완료는 넣지 않습니다.")]
    [SerializeField] private Button[] lockedButtons;

    private enum Step { Preparing, Summon, Select, Move, Merge, SkillDemo, SynergyPreparing, Synergy, SynergyClose, DispatchSelect, DispatchSend, DispatchOpen, DispatchObserve, DispatchReturn, Completed }
    private Step step;
    private bool running;
    private bool previousMergeMode;
    private bool summonWasInteractable;
    private readonly Dictionary<Button, bool> buttonStates = new();
    private readonly List<SlimeUnit> practiceUnits = new();
    private BoardCell[] cells;
    private SlimeUnit firstUnit;
    private SlimeUnit secondUnit;
    private BoardCell initialCell;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; replayRequested = false; }
    public static void RequestReplay() { replayRequested = true; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        if (dispatchGuideText != null) dispatchGuideText.gameObject.SetActive(false);
        if (guideText != null)
            guideText.gameObject.SetActive(true);
        running = replayRequested || PlayerPrefs.GetInt(CompletedKey, 0) == 0;
        replayRequested = false;
        if (tutorialPanel != null) tutorialPanel.SetActive(running);
        if (finishButton != null) finishButton.gameObject.SetActive(false);
        if (!running) return;
        if (boardInput != null) previousMergeMode = boardInput.MergeMode;
        if (synergyButton != null)
        {
            synergyButtonWasInteractable = synergyButton.interactable;
            synergyButtonColors = synergyButton.colors;
            synergyButton.interactable = false;
            synergyButton.onClick.AddListener(OnSynergyButtonClicked);
        }
        if (synergyPanel != null)
        {
            synergyPanelWasActive = synergyPanel.activeSelf;
            synergyPanel.SetActive(false);
        }
        RememberAndLock(dispatchSelectedButton);
        RememberAndLock(openDispatchButton);
        RememberAndLock(returnDispatchButton);
        step = Step.Preparing;
        SetGuide("연습을 준비하고 있어요.");
        if (summonButton != null)
        {
            summonWasInteractable = summonButton.interactable;
            summonButton.interactable = false;
        }
        if (lockedButtons != null)
            foreach (var button in lockedButtons)
                if (button != null && button != summonButton && button != finishButton && !buttonStates.ContainsKey(button))
                {
                    buttonStates.Add(button, button.interactable);
                    button.interactable = false;
                }
    }

    private IEnumerator Start()
    {
        if (!running) yield break;
        // BoardGrid.Start가 칸을 생성할 때까지 기다립니다.
        yield return null;
        if (!running) yield break;
        if (board == null || boardInput == null || slimePrefab == null ||
            fireHeroData == null || fireHeroData.element != SlimeElement.Fire ||
            fireHeroData.grade != SlimeGrade.Hero || fireHeroData.mergeResult == null ||
            fireHeroData.mergeResult.element != SlimeElement.Fire ||
            fireHeroData.mergeResult.grade != SlimeGrade.Legendary)
        {
            Abort("튜토리얼 연결과 영웅 불슬라임의 Merge Result를 확인해주세요.");
            yield break;
        }
        cells = board.GetComponentsInChildren<BoardCell>();
        if (cells.Length < 3)
        {
            Abort("튜토리얼에는 비어 있는 보드 칸이 3개 이상 필요합니다.");
            yield break;
        }
        foreach (var cell in cells)
            if (!cell.IsEmpty)
            {
                Abort("튜토리얼은 유닛이 없는 보드에서 시작해주세요.");
                yield break;
            }
        previousMergeMode = boardInput.MergeMode;
        boardInput.SetMergeMode(true);
        step = Step.Summon;
        if (summonButton != null) summonButton.interactable = true;
        SetGuide("1/10  소환 버튼을 눌러보세요!\n연습용 영웅 불슬라임을 무료로 소환합니다.");
    }

    public void HandleSummon()
    {
        if (!running || step != Step.Summon || PauseManager.IsPaused) return;
        firstUnit = SpawnPracticeUnit();
        if (firstUnit == null) { Abort("연습용 슬라임 배치에 실패했습니다."); return; }
        initialCell = firstUnit.CurrentCell;
        step = Step.Select;
        if (summonButton != null) summonButton.interactable = false;
        SetGuide("2/10  불슬라임이 있는 칸을 눌러 선택하세요.");
    }

    private SlimeUnit SpawnPracticeUnit(SlimeData data = null)
    {
        foreach (var cell in cells)
        {
            if (!cell.IsEmpty) continue;
            var unit = Instantiate(slimePrefab, cell.transform.position, Quaternion.identity, board);
            unit.Initialize(data != null ? data : fireHeroData);
            if (!unit.TryMoveTo(cell)) { Destroy(unit.gameObject); return null; }
            practiceUnits.Add(unit);
            return unit;
        }
        return null;
    }

    private void Update()
    {
        if (running && guideText != null)
        {
            bool synergyOpen =
                synergyPanel != null &&
                synergyPanel.activeInHierarchy;

            bool dispatchOpen = dispatchPanelUI != null && dispatchPanelUI.IsOpen;
            guideText.gameObject.SetActive(!synergyOpen && !dispatchOpen);
        }
        if (!running || PauseManager.IsPaused || Time.timeScale == 0f || boardInput == null) return;
        if (step == Step.SkillDemo)
        {
            demoElapsed += Time.deltaTime;
            if (demoElapsed > 20f && demoMeteor == null)
                Abort("메테오 시연이 진행되지 않습니다. 전설 유닛의 스킬과 사거리 설정을 확인해주세요.");
        }
        if (step == Step.Synergy) UpdateSynergyStep();
        if (step == Step.SynergyClose && synergyPanel != null && !synergyPanel.activeInHierarchy)
            BeginDispatchPractice();
        UpdateDispatchPractice();
        if (!running) return;
        if (step == Step.Select && firstUnit != null && boardInput.SelectedUnit == firstUnit)
        {
            step = Step.Move;
            SetGuide("3/10  빈칸을 눌러 슬라임을 옮겨보세요.\n선택이 풀렸다면 슬라임을 다시 선택하면 됩니다.");
        }
        else if (step == Step.Move && firstUnit != null && firstUnit.CurrentCell != initialCell)
        {
            secondUnit = SpawnPracticeUnit();
            if (secondUnit == null) { Abort("두 번째 연습 유닛 배치에 실패했습니다."); return; }
            boardInput.SetMergeMode(true);
            step = Step.Merge;
            SetGuide("4/10  영웅 불슬라임 두 마리를 차례로 누르세요!\n같은 속성·등급을 합성하면 전설 불슬라임이 됩니다.");
        }
        else if (step == Step.Merge && (IsMergeResult(firstUnit) || IsMergeResult(secondUnit)))
        {
            boardInput.ClearSelection();
            BeginMeteorDemo(IsMergeResult(firstUnit) ? firstUnit : secondUnit);
        }
    }

    private void BeginMeteorDemo(SlimeUnit legendary)
    {
        var skill = legendary.Data.skill;
        if (demoEnemyPrefab == null || skill == null ||
            skill.effectType != SkillEffectType.Meteor || skill.meteorPrefab == null ||
            skill.effectRadius <= 0f || skill.damageMultiplier <= 0f || legendary.AttackDamage <= 0f ||
            !legendary.TryGetComponent(out demoRunner) || !demoRunner.isActiveAndEnabled)
        {
            Abort("메테오 시연: Demo Enemy Prefab, 전설 불슬라임의 메테오 Skill/Prefab과 활성 SlimeSkillRunner를 확인해주세요.");
            return;
        }
        if (legendary.Data.attackRange <= 0f)
        {
            Abort("메테오 시연 유닛의 Attack Range는 0보다 커야 합니다.");
            return;
        }
        step = Step.SkillDemo;
        demoUnit = legendary;
        demoElapsed = 0f;
        demoRoot = new GameObject("TutorialMeteorPractice").transform;
        float range = legendary.Data.attackRange;
        Vector3 center = legendary.transform.position + Vector3.right * Mathf.Min(1f, range * 0.6f);
        float spread = Mathf.Min(0.3f, skill.effectRadius * 0.25f, range * 0.1f);
        float health = Mathf.Max(100f, legendary.AttackDamage * (10f + skill.damageMultiplier));
        for (int i = 0; i < 3; i++)
        {
            Vector3 offset = new Vector3(0f, (i - 1) * spread, 0f);
            var enemy = Instantiate(demoEnemyPrefab, center + offset, Quaternion.identity, demoRoot);
            enemy.name = "TutorialTarget_" + i;
            if (enemy.TryGetComponent(out EnemyMovement movement)) movement.enabled = false;
            if (enemy.TryGetComponent(out BossTimer timer)) timer.enabled = false;
            if (enemy.TryGetComponent(out EnemySynergyEffect synergy)) synergy.enabled = false;
            if (enemy.TryGetComponent(out EnemyWalkAnimator walk)) walk.enabled = false;
            enemy.Configure(health, 0);
            demoEnemies.Add(enemy);
        }
        demoRunner.MeteorSpawned += OnDemoMeteorSpawned;
        demoRunner.PrepareTutorialMeteor();
        string condition = skill.triggerType == SkillTriggerType.Mana
            ? "마나가 차면 스킬이 자동 발동합니다. 연습에서는 빠르게 채워집니다."
            : "공격으로 발동 조건을 채우면 스킬이 자동 발동합니다. 연습에서는 다음 공격에 발동합니다.";
        SetGuide("5/10  전설 불슬라임의 메테오를 확인하세요!\n" + condition +
            "\n메테오는 주변 적에게 범위 피해와 스턴을 줍니다.");
    }

    public bool IsDemoUnit(SlimeUnit unit)
    {
        if (running && unit != null && unit == demoUnit && unit.IsDispatched &&
            dispatchManager != null && dispatchManager.IsTutorialBattle && CanOpenDispatch) return true;
        return running && step == Step.SkillDemo && unit != null && unit == demoUnit && demoMeteor == null;
    }
    public bool AllowsDemoAttack(SlimeUnit unit)
    {
        return IsDemoUnit(unit) && (unit.IsDispatched || unit.Data.skill.triggerType != SkillTriggerType.Mana);
    }
    private void OnDemoMeteorSpawned(SlimeSkillData skill, MeteorImpact meteor)
    {
        if (!running || step != Step.SkillDemo || demoMeteor != null) return;
        demoMeteor = meteor;
        meteor.transform.SetParent(demoRoot, true);
        meteor.EffectParent = demoRoot;
        meteor.Impacted += OnDemoMeteorImpacted;
    }
    private void OnDemoMeteorImpacted(int hitCount)
    {
        if (!running || step != Step.SkillDemo) return;
        if (hitCount <= 0)
        {
            Abort("연습 메테오가 적에게 닿지 않았습니다. 스킬의 Effect Radius와 Damage Multiplier를 확인해주세요.");
            return;
        }
        step = Step.SynergyPreparing;
        SetGuide("메테오 적중!\n이제 불 속성 시너지를 배워볼게요.");
        StartCoroutine(BeginSynergyPractice());
    }

    private IEnumerator BeginSynergyPractice()
    {
        // 메테오 충돌과 스턴을 잠시 보여준 뒤 연습 적을 정리합니다.
        yield return new WaitForSeconds(1f);
        if (!running || step != Step.SynergyPreparing) yield break;
        if (fireCommonData == null || fireCommonData.element != SlimeElement.Fire ||
            fireCommonData.grade != SlimeGrade.Common || fireRareData == null ||
            fireRareData.element != SlimeElement.Fire || fireRareData.grade != SlimeGrade.Rare ||
            synergyButton == null || synergyPanel == null || SynergyManager.Instance == null ||
            !SynergyManager.Instance.isActiveAndEnabled || demoUnit == null || !IsMergeResult(demoUnit))
        {
            Abort("시너지 연습: 일반/희귀 불슬라임 데이터, Synergy Button/Panel, 활성 SynergyManager 연결을 확인해주세요.");
            yield break;
        }
        ClearMeteorPractice();
        if (SpawnPracticeUnit(fireCommonData) == null || SpawnPracticeUnit(fireRareData) == null)
        {
            Abort("시너지 연습용 유닛을 놓을 빈칸이 부족합니다.");
            yield break;
        }
        synergyPanel.SetActive(false);
        synergyOpenRequested = false;
        synergyElapsed = 0f;
        step = Step.Synergy;
        // 실제 시너지 집계 결과가 발동한 뒤 버튼을 열어줍니다.
        synergyButton.interactable = false;
        SetGuide("6/10  일반·희귀·전설 불슬라임이 모였어요!\n같은 속성의 서로 다른 등급 3종을 모으면 시너지가 발동합니다.");
    }

    private void UpdateSynergyStep()
    {
        synergyElapsed += Time.deltaTime;
        var synergy = SynergyManager.Instance;
        bool active = synergy != null && synergy.IsSynergyActive(SlimeElement.Fire);
        if (!active)
        {
            if (synergyElapsed > 5f)
                Abort("불 시너지가 발동하지 않습니다. SynergyManager의 Board가 튜토리얼 Board와 같은지 확인해주세요.");
            return;
        }
        synergyButton.interactable = true;
        ColorBlock colors = synergyButtonColors;
        colors.normalColor = Color.Lerp(synergyButtonColors.normalColor,
            new Color(1f, 0.75f, 0.25f, synergyButtonColors.normalColor.a),
            0.5f + 0.5f * Mathf.Sin(synergyElapsed * 5f));
        synergyButton.colors = colors;
        SetGuide("6/10  불 시너지 발동!\n강조된 시너지 버튼을 눌러 '불: 3/3종 · 발동'을 확인하세요.\n같은 등급 3마리가 아니라 서로 다른 등급 3종이 필요합니다.");
        if (!synergyOpenRequested || !synergyPanel.activeInHierarchy) return;
        step = Step.SynergyClose;
        synergyButton.colors = synergyButtonColors;
        float attackPercent = (synergy.GetAttackMultiplier(SlimeElement.Fire) - 1f) * 100f;
        float speedPercent = (synergy.GetAttackSpeedMultiplier(SlimeElement.Fire) - 1f) * 100f;
        SetGuide($"불 시너지 확인 완료!\n불 유닛 공격력 {attackPercent:+0.#;-0.#;0}%, 공격속도 {speedPercent:+0.#;-0.#;0}%\n시너지 창을 닫으면 파견 연습으로 넘어갑니다.");
    }

    private void RememberAndLock(Button button)
    {
        if (button == null) return;
        if (!buttonStates.ContainsKey(button)) buttonStates.Add(button, button.interactable);
        button.interactable = false;
    }

    private void BeginDispatchPractice()
    {
        if (dispatchManager == null || dispatchPanelUI == null || dispatchSelectedButton == null ||
            openDispatchButton == null || returnDispatchButton == null || dispatchGuideText == null ||
            demoUnit == null || !dispatchManager.BeginTutorialBattle(Mathf.Max(100000f, demoUnit.AttackDamage * 10000f)))
        {
            Abort("파견 연습의 Manager, Panel UI, 파견/열기/복귀 버튼, Dispatch Guide Text와 미니보스 프리팹을 확인해주세요.");
            return;
        }
        dispatchPanelUI.Close();
        dispatchEffectRoot = new GameObject("TutorialDispatchEffects").transform;
        if (demoRunner != null) demoRunner.MeteorSpawned += OnDispatchMeteorSpawned;
        boardInput.ClearSelection();
        step = Step.DispatchSelect;
        SetGuide("7/10  전설 불슬라임을 선택하세요.\n파견한 유닛은 본진 대신 미니보스를 공격합니다.");
    }

    private void OnDispatchMeteorSpawned(SlimeSkillData skill, MeteorImpact meteor)
    {
        if (!running || dispatchEffectRoot == null) return;
        meteor.transform.SetParent(dispatchEffectRoot, true);
        meteor.EffectParent = dispatchEffectRoot;
    }

    private void UpdateDispatchPractice()
    {
        bool dispatchStep = step == Step.DispatchSelect || step == Step.DispatchSend || CanOpenDispatch;
        if (!running || !dispatchStep) return;
        if (demoUnit == null || dispatchManager == null || !dispatchManager.IsBossActive)
        {
            Abort("파견 연습 유닛 또는 미니보스가 없어졌습니다. 다시 보기를 실행해주세요.");
            return;
        }
        switch (step)
        {
            case Step.DispatchSelect:
                if (boardInput.SelectedUnit != demoUnit) return;
                step = Step.DispatchSend;
                dispatchSelectedButton.interactable = true;
                SetGuide("8/10  선택 유닛 파견 버튼을 누르세요.\n원래 칸은 잠기며, 복귀하면 같은 칸으로 돌아옵니다.");
                break;
            case Step.DispatchSend:
                if (demoUnit.IsDispatched)
                {
                    dispatchSelectedButton.interactable = false;
                    step = Step.DispatchOpen;
                    openDispatchButton.interactable = true;
                    if (demoRunner != null) demoRunner.PrepareTutorialMeteor();
                    SetGuide("9/10  미니보스/파견 구역 버튼으로 전투 화면을 열어보세요.");
                }
                else if (boardInput.SelectedUnit != demoUnit)
                {
                    dispatchSelectedButton.interactable = false;
                    step = Step.DispatchSelect;
                    SetGuide("7/10  전설 불슬라임을 다시 선택하세요.");
                }
                break;
            case Step.DispatchOpen:
                if (!dispatchPanelUI.IsOpen) return;
                step = Step.DispatchObserve;
                observationTime = 0f;
                observedBossHealth = dispatchManager.BossHealth;
                SetDispatchGuide("파견한 슬라임이 실제로 공격하고 스킬도 사용합니다.\n잠시 전투 모습을 확인해보세요.");
                break;
            case Step.DispatchObserve:
                if (!dispatchPanelUI.IsOpen) { step = Step.DispatchOpen; return; }
                observationTime += Time.deltaTime;
                if (observationTime < 2f || dispatchManager.BossHealth >= observedBossHealth) return;
                step = Step.DispatchReturn;
                returnDispatchButton.interactable = true;
                SetGuide("10/10  파견 창에서 전부 돌아오기를 눌러보세요.");
                SetDispatchGuide("공격으로 미니보스의 체력이 줄어드는 것을 확인했어요!\n이제 전부 돌아오기 버튼을 눌러 복귀시키세요.");
                break;
            case Step.DispatchReturn:
                if (demoUnit.IsDispatched) return;
                if (demoUnit.CurrentCell == null || demoUnit.CurrentCell.Occupant != demoUnit.gameObject)
                {
                    Abort("복귀한 연습 유닛의 원래 칸을 확인해주세요.");
                    return;
                }
                CleanupDispatchPractice();
                step = Step.Completed;
                SetGuide("복귀 완료! 소환·이동·합성·스킬·시너지·파견을 배웠어요.\n게임 시작을 누르면 연습 유닛을 정리하고 실전이 시작됩니다.");
                if (finishButton != null) finishButton.gameObject.SetActive(true);
                break;
        }
    }

    private void SetDispatchGuide(string text)
    {
        if (dispatchGuideText == null) return;
        dispatchGuideText.text = text;
        dispatchGuideText.gameObject.SetActive(true);
    }

    private void CleanupDispatchPractice()
    {
        if (demoRunner != null) demoRunner.MeteorSpawned -= OnDispatchMeteorSpawned;
        if (dispatchManager != null) dispatchManager.EndTutorialBattle();
        if (dispatchEffectRoot != null)
        {
            dispatchEffectRoot.gameObject.SetActive(false);
            Destroy(dispatchEffectRoot.gameObject);
            dispatchEffectRoot = null;
        }
        if (dispatchPanelUI != null) dispatchPanelUI.Close();
        if (dispatchGuideText != null) dispatchGuideText.gameObject.SetActive(false);
        if (dispatchSelectedButton != null) dispatchSelectedButton.interactable = false;
        if (openDispatchButton != null) openDispatchButton.interactable = false;
        if (returnDispatchButton != null) returnDispatchButton.interactable = false;
    }

    private void OnSynergyButtonClicked()
    {
        if (running && step == Step.Synergy && !PauseManager.IsPaused && Time.timeScale > 0f)
            synergyOpenRequested = true;
    }

    private void ClearMeteorPractice()
    {
        if (demoRunner != null) demoRunner.MeteorSpawned -= OnDemoMeteorSpawned;
        if (demoMeteor != null) demoMeteor.Impacted -= OnDemoMeteorImpacted;
        if (demoRoot != null)
        {
            demoRoot.gameObject.SetActive(false);
            Destroy(demoRoot.gameObject);
            demoRoot = null;
        }
        demoEnemies.Clear();
    }

    private bool IsMergeResult(SlimeUnit unit)
    {
        return unit != null && unit.Data == fireHeroData.mergeResult && unit.CurrentCell != null &&
            unit.CurrentCell.Occupant == unit.gameObject;
    }

    public bool AllowsCell(BoardCell cell)
    {
        if (!running) return true;
        if (cell == null || PauseManager.IsPaused) return false;
        switch (step)
        {
            case Step.Select: return firstUnit != null && cell == firstUnit.CurrentCell;
            case Step.Move: return cell.IsEmpty || (firstUnit != null && cell == firstUnit.CurrentCell);
            case Step.DispatchSelect:
            case Step.DispatchSend:
                return demoUnit != null && !demoUnit.IsDispatched && cell == demoUnit.CurrentCell;
            case Step.Merge:
                return (firstUnit != null && cell == firstUnit.CurrentCell) ||
                    (secondUnit != null && cell == secondUnit.CurrentCell);
            default: return false;
        }
    }

    public void FinishTutorial()
    {
        if (running && step == Step.Completed && !PauseManager.IsPaused && Time.timeScale > 0f) Finish(true);
    }
    public void SkipTutorial()
    {
        if (running && !PauseManager.IsPaused && Time.timeScale > 0f) Finish(true);
    }
    private void Abort(string message)
    {
        Debug.LogError(message, this);
        Finish(false);
    }
    private void Finish(bool saveCompleted)
    {
        running = false;
        CleanupDispatchPractice();
        ClearMeteorPractice();
        if (boardInput != null) boardInput.ClearSelection();
        foreach (var unit in practiceUnits)
            if (unit != null) unit.TryRemoveFromBoard();
        practiceUnits.Clear();
        if (boardInput != null && cells != null) boardInput.SetMergeMode(previousMergeMode);
        foreach (var pair in buttonStates)
            if (pair.Key != null) pair.Key.interactable = pair.Value;
        buttonStates.Clear();
        if (synergyButton != null)
        {
            synergyButton.onClick.RemoveListener(OnSynergyButtonClicked);
            synergyButton.colors = synergyButtonColors;
            synergyButton.interactable = synergyButtonWasInteractable;
        }
        if (synergyPanel != null) synergyPanel.SetActive(synergyPanelWasActive);
        if (summonButton != null) summonButton.interactable = summonWasInteractable;
        if (tutorialPanel != null) tutorialPanel.SetActive(false);
        if (saveCompleted) { PlayerPrefs.SetInt(CompletedKey, 1); PlayerPrefs.Save(); }
    }
    private void SetGuide(string text) { if (guideText != null) guideText.text = text; }
    private void OnDisable() { if (running) Finish(false); }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
