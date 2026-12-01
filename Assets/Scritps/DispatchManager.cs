using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class DispatchManager : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private BoardInput boardInput;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private SlimeSummoner summoner;
    [SerializeField] private TMP_Text dispatchText;

    [Header("미니보스")]
    [SerializeField, Min(1f)] private float firstBossHealth = 300f;
    [SerializeField, Min(1f)] private float healthGrowth = 1.5f;
    [SerializeField, Min(0)] private int rewardGold = 100;
    [SerializeField, Min(0.1f)] private float respawnDelay = 15f;

    private readonly List<SlimeUnit> dispatchedUnits = new();

    // 중도 복귀 후 다시 파견해도 공격 대기시간을 유지합니다.
    private readonly Dictionary<SlimeUnit, float> nextAttackTimes = new();

    private int bossGeneration;
    private float bossStunnedUntil;
    public float BossStunRemaining => bossActive
        ? Mathf.Max(0f, bossStunnedUntil - Time.time) : 0f;
    public event System.Action<SlimeUnit, SlimeSkillData> SkillPerformed;
    public event System.Action<Color> SkillHit;

    private float bossMaxHealth;
    private float bossHealth;
    private float respawnRemaining;

    private int defeatedCount;
    private bool bossActive;

    public bool IsBossActive => bossActive;
    public float BossHealth => bossHealth;
    public float BossMaxHealth => bossMaxHealth;

    public event System.Action<SlimeUnit> AttackPerformed;

    public IReadOnlyList<SlimeUnit> DispatchedUnits =>
        dispatchedUnits;

    private void Awake()
    {
        bossMaxHealth = Mathf.Max(1f, firstBossHealth);
        SpawnMiniBoss();
    }

    private bool CanOperate()
    {
        if (PauseManager.IsPaused)
            return false;
        return boardInput != null &&
               boardInput.isActiveAndEnabled &&
               waveManager != null &&
               !waveManager.IsGameEnded &&
               summoner != null;
    }

    public void DispatchSelected()
    {
        if (!CanOperate())
            return;

        if (!bossActive)
        {
            Debug.Log("미니보스가 재등장하면 파견할 수 있습니다.", this);
            return;
        }

        SlimeUnit unit = boardInput.SelectedUnit;

        if (unit == null || !unit.TryDispatch())
            return;

        dispatchedUnits.Add(unit);
        unit.GetComponent<SlimeSkillRunner>()?.SetDispatchCombat(this);

        if (!nextAttackTimes.ContainsKey(unit))
            nextAttackTimes.Add(unit, Time.time);

        boardInput.ClearSelection();
        UpdateText();
    }

    public void ReturnAll()
    {
        if (!CanOperate())
            return;

        ReturnAllInternal();
        UpdateText();
    }

    private void ReturnAllInternal()
    {
        for (int i = dispatchedUnits.Count - 1; i >= 0; i--)
        {
            SlimeUnit unit = dispatchedUnits[i];

            if (unit == null || unit.TryReturnFromDispatch())
            {
                if (unit != null)
                    unit.GetComponent<SlimeSkillRunner>()?.SetDispatchCombat(null);
                dispatchedUnits.RemoveAt(i);
            }
        }
    }

    private void Update()
    {
        if (waveManager == null ||
            waveManager.IsGameEnded ||
            Time.timeScale == 0f)
        {
            return;
        }

        dispatchedUnits.RemoveAll(
            unit => unit == null || !unit.IsDispatched
        );

        if (!bossActive)
        {
            respawnRemaining = Mathf.Max(
                0f,
                respawnRemaining - Time.deltaTime
            );

            if (respawnRemaining <= 0f)
                SpawnMiniBoss();

            return;
        }

        for (int i = 0; i < dispatchedUnits.Count; i++)
        {
            SlimeUnit unit = dispatchedUnits[i];

            if (!unit.isActiveAndEnabled || unit.Data == null)
                continue;

            if (!nextAttackTimes.TryGetValue(unit, out float nextTime))
                nextTime = Time.time;

            if (Time.time < nextTime)
                continue;

            nextAttackTimes[unit] = Time.time + unit.AttackInterval;

            float damage = unit.AttackDamage;
            SynergyManager synergy = SynergyManager.Instance;

            if (synergy != null)
            {
                float chance = synergy.GetCriticalChance(
                    unit.Data.element
                );

                if (chance > 0f && Random.value < chance)
                    damage *= synergy.GetCriticalMultiplier();
            }

            bossHealth = Mathf.Max(0f, bossHealth - damage);
            AttackPerformed?.Invoke(unit);

            if (bossHealth <= 0f)
            {
                DefeatMiniBoss();
                break;
            }

            unit.GetComponent<SlimeSkillRunner>()?.NotifyDispatchAttack(this);
            if (!bossActive)
                break;
        }
    }

    public bool CanUseDispatchSkill(SlimeUnit unit)
    {
        return isActiveAndEnabled && bossActive &&
            waveManager != null && !waveManager.IsGameEnded &&
            Time.timeScale > 0f && unit != null &&
            unit.isActiveAndEnabled && unit.IsDispatched &&
            dispatchedUnits.Contains(unit);
    }

    public bool TryUseSkill(SlimeUnit unit, SlimeSkillData skill)
    {
        if (skill == null || !CanUseDispatchSkill(unit))
            return false;

        int generation = bossGeneration;
        float attack = unit.AttackDamage;
        // 발동 시 피해를 고정합니다. 복귀해도 발동한 효과는 유지됩니다.
        float damage = Mathf.Max(0f, attack * skill.damageMultiplier);
        SkillPerformed?.Invoke(unit, skill);

        switch (skill.effectType)
        {
            case SkillEffectType.Meteor:
                StartCoroutine(DelayedSkillHit(generation, damage,
                    skill.stunDuration, skill.meteorFallTime, skill.effectColor));
                break;
            case SkillEffectType.GroundArea:
                StartCoroutine(GroundHits(generation, damage,
                    skill.stunDuration, skill.groundDuration,
                    skill.groundTickInterval, skill.effectColor));
                break;
            case SkillEffectType.ChainLightning:
                // 대상이 한 마리이므로 연쇄 피해는 한 번만 적용합니다.
                ApplySkillHit(generation, damage,
                    skill.chainStunDuration, skill.effectColor);
                break;
            case SkillEffectType.WaterBomb:
                ApplySkillHit(generation, damage, 0f, skill.effectColor);
                if (skill.waterDropletCount > 0 &&
                    skill.waterDropletSearchRadius > 0f)
                {
                    // 본진과 동일하게 적 한 마리당 추가 물방울은 한 발입니다.
                    StartCoroutine(DelayedSkillHit(generation,
                        attack * skill.waterDropletDamageMultiplier, 0f,
                        skill.waterFollowUpDelay, skill.effectColor));
                }
                break;
            default:
                ApplySkillHit(generation, damage, 0f, skill.effectColor);
                break;
        }
        return true;
    }

    private bool IsSameBoss(int generation)
    {
        return isActiveAndEnabled && bossActive &&
            bossGeneration == generation && waveManager != null &&
            !waveManager.IsGameEnded;
    }

    private IEnumerator DelayedSkillHit(int generation, float damage,
        float stun, float delay, Color color)
    {
        float remaining = Mathf.Max(0f, delay);
        while (remaining > 0f)
        {
            if (!IsSameBoss(generation)) yield break;
            yield return null;
            remaining -= Time.deltaTime;
        }
        if (Time.timeScale <= 0f)
        {
            while (Time.timeScale <= 0f)
            {
                if (!IsSameBoss(generation)) yield break;
                yield return null;
            }
        }
        ApplySkillHit(generation, damage, stun, color);
    }

    private IEnumerator GroundHits(int generation, float damage,
        float stun, float duration, float interval, Color color)
    {
        float lifetime = Mathf.Max(0.1f, duration);
        float step = Mathf.Max(0.1f, interval);
        float elapsed = 0f;
        float nextTick = 0f;
        while (elapsed < lifetime && IsSameBoss(generation))
        {
            if (Time.timeScale > 0f)
            {
                while (nextTick < lifetime && elapsed >= nextTick)
                {
                    ApplySkillHit(generation, damage, stun, color);
                    nextTick += step;
                    if (!IsSameBoss(generation)) yield break;
                }
            }
            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    private void ApplySkillHit(int generation, float damage,
        float stun, Color color)
    {
        if (!IsSameBoss(generation)) return;
        bossStunnedUntil = Mathf.Max(bossStunnedUntil,
            Time.time + Mathf.Max(0f, stun));
        bossHealth = Mathf.Max(0f, bossHealth - Mathf.Max(0f, damage));
        SkillHit?.Invoke(color);
        if (bossHealth <= 0f) DefeatMiniBoss();
    }

    private void SpawnMiniBoss()
    {
        bossGeneration++;
        bossStunnedUntil = 0f;
        bossHealth = bossMaxHealth;
        bossActive = true;
        respawnRemaining = 0f;
        UpdateText();
    }

    private void DefeatMiniBoss()
    {
        // 보상을 중복 지급하지 않도록 먼저 비활성 상태로 변경합니다.
        if (!bossActive)
            return;

        bossActive = false;
        defeatedCount++;

        summoner.GrantGold(rewardGold);
        ReturnAllInternal();

        bossMaxHealth = Mathf.Min(
            100000000f,
            bossMaxHealth * Mathf.Max(1f, healthGrowth)
        );

        respawnRemaining = Mathf.Max(0.1f, respawnDelay);

        Debug.Log(
            $"미니보스 처치! 보상 {rewardGold}G, 자동 복귀",
            this
        );

        UpdateText();
    }

    private void LateUpdate()
    {
        UpdateText();
    }

    private void UpdateText()
    {
        if (dispatchText == null)
            return;

        string text = bossActive
    ? $"미니보스 체력: <color=#FF4040>{bossHealth:0.#}/{bossMaxHealth:0.#}</color>"
    : $"재등장: {Mathf.CeilToInt(respawnRemaining)}초";

        text += $"\n처치 보상: {rewardGold}G";
        text += $"\n누적 처치: {defeatedCount}";



        dispatchText.text = text;
    }
}
