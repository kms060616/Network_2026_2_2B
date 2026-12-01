using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class DispatchPanelUI : MonoBehaviour
{
    [Header("공격 연출")]
    [SerializeField] private RectTransform projectileLayer;
    [SerializeField] private Image projectilePrefab;

    [SerializeField, Min(0.01f)]
    private float projectileDuration = 0.18f;

    private readonly List<Image> activeProjectiles = new();

    private Color bossBaseColor;
    private int hitVersion;

    [SerializeField] private DispatchManager dispatchManager;
    [SerializeField] private WaveManager waveManager;

    [Header("패널")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Image bossPortrait;
    [SerializeField] private Slider bossHealthSlider;

    [Header("파견 유닛")]
    [SerializeField] private Transform unitContainer;
    [SerializeField] private DispatchUnitIcon unitIconPrefab;

    private readonly List<SlimeUnit> displayedUnits = new();
    private readonly List<DispatchUnitIcon> icons = new();

    private void Awake()
    {
        if (panel != null)
            panel.SetActive(false);
        if (bossPortrait != null)
            bossBaseColor = bossPortrait.color;
    }

    public void Open()
    {
        if (PauseManager.IsPaused)
            return;
        if (dispatchManager == null ||
            waveManager == null ||
            waveManager.IsGameEnded ||
            panel == null)
        {
            return;
        }

        panel.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        ClearAttackVisuals();
        if (panel != null)
            panel.SetActive(false);
    }

    private void LateUpdate()
    {
        if (panel == null || !panel.activeInHierarchy)
            return;

        if (waveManager == null || waveManager.IsGameEnded)
        {
            Close();
            return;
        }

        Refresh();
    }

    private void Refresh()
    {
        if (dispatchManager == null)
            return;

        bool bossActive = dispatchManager.IsBossActive;

        if (bossPortrait != null)
            bossPortrait.gameObject.SetActive(bossActive);

        if (bossHealthSlider != null)
        {
            bossHealthSlider.gameObject.SetActive(bossActive);

            bossHealthSlider.SetValueWithoutNotify(
                dispatchManager.BossHealth /
                Mathf.Max(1f, dispatchManager.BossMaxHealth)
            );
        }

        RefreshUnits();
    }

    private void RefreshUnits()
    {
        if (unitContainer == null || unitIconPrefab == null)
            return;

        IReadOnlyList<SlimeUnit> units =
            dispatchManager.DispatchedUnits;

        bool changed = displayedUnits.Count != units.Count;

        if (!changed)
        {
            for (int i = 0; i < units.Count; i++)
            {
                if (displayedUnits[i] != units[i])
                {
                    changed = true;
                    break;
                }
            }
        }

        if (!changed)
            return;

        foreach (DispatchUnitIcon icon in icons)
        {
            if (icon != null)
            {
                icon.gameObject.SetActive(false);
                Destroy(icon.gameObject);
            }
        }

        icons.Clear();
        displayedUnits.Clear();

        foreach (SlimeUnit unit in units)
        {
            DispatchUnitIcon icon = Instantiate(
                unitIconPrefab,
                unitContainer
            );

            icon.Bind(unit);

            icons.Add(icon);
            displayedUnits.Add(unit);
        }
    }

    private void OnEnable()
    {
        if (dispatchManager != null)
        {
            dispatchManager.AttackPerformed += OnUnitAttack;
            dispatchManager.SkillPerformed += OnSkillPerformed;
            dispatchManager.SkillHit += OnSkillHit;
        }
    }

    private void OnDisable()
    {
        if (dispatchManager != null)
        {
            dispatchManager.AttackPerformed -= OnUnitAttack;
            dispatchManager.SkillPerformed -= OnSkillPerformed;
            dispatchManager.SkillHit -= OnSkillHit;
        }

        ClearAttackVisuals();
    }

    private void OnSkillPerformed(SlimeUnit unit, SlimeSkillData skill)
    {
        if (panel == null || !panel.activeInHierarchy) return;
        RefreshUnits();
        var icon = icons.Find(item => item != null && item.Unit == unit);
        if (icon != null) icon.PlayAttack();
    }

    private void OnSkillHit(Color color)
    {
        if (panel == null || !panel.activeInHierarchy ||
            bossPortrait == null || projectilePrefab == null ||
            projectileLayer == null) return;
        StartCoroutine(FlashBoss());
        Image pulse = Instantiate(projectilePrefab, projectileLayer);
        pulse.raycastTarget = false;
        pulse.transform.localScale = Vector3.one;
        pulse.transform.position = bossPortrait.transform.position;
        pulse.color = color;
        activeProjectiles.Add(pulse);
        StartCoroutine(SkillPulse(pulse, color));
    }

    private IEnumerator SkillPulse(Image pulse, Color color)
    {
        float elapsed = 0f;
        const float duration = 0.45f;
        while (pulse != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float size = Mathf.Lerp(40f, 160f, t);
            pulse.rectTransform.sizeDelta = new Vector2(size, size);
            pulse.color = new Color(color.r, color.g, color.b,
                color.a * (1f - t));
            yield return null;
        }
        activeProjectiles.Remove(pulse);
        if (pulse != null) Destroy(pulse.gameObject);
    }

    private void OnUnitAttack(SlimeUnit unit)
    {
        if (panel == null ||
            !panel.activeInHierarchy ||
            bossPortrait == null ||
            unit == null)
        {
            return;
        }

        // 파견 직후 첫 공격에도 아이콘을 찾을 수 있게 갱신합니다.
        RefreshUnits();
        Canvas.ForceUpdateCanvases();

        DispatchUnitIcon icon = icons.Find(
            item => item != null && item.Unit == unit
        );

        if (icon == null)
            return;

        icon.PlayAttack();
        StartCoroutine(FlashBoss());

        if (projectilePrefab == null || projectileLayer == null)
            return;

        Image projectile = Instantiate(
            projectilePrefab,
            projectileLayer
        );

        projectile.raycastTarget = false;
        projectile.transform.localScale = Vector3.one;
        projectile.color = ElementColor(unit.Data.element);

        activeProjectiles.Add(projectile);

        StartCoroutine(MoveProjectile(
            projectile,
            icon.AttackOrigin,
            bossPortrait.transform.position
        ));
    }

    private IEnumerator MoveProjectile(
        Image projectile,
        Vector3 start,
        Vector3 destination)
    {
        float elapsed = 0f;

        while (projectile != null && elapsed < projectileDuration)
        {
            elapsed += Time.deltaTime;

            projectile.transform.position = Vector3.Lerp(
                start,
                destination,
                Mathf.Clamp01(elapsed / projectileDuration)
            );

            yield return null;
        }

        activeProjectiles.Remove(projectile);

        if (projectile != null)
            Destroy(projectile.gameObject);
    }

    private IEnumerator FlashBoss()
    {
        int version = ++hitVersion;
        float elapsed = 0f;
        const float duration = 0.1f;

        while (elapsed < duration && version == hitVersion)
        {
            if (bossPortrait == null)
                yield break;

            elapsed += Time.deltaTime;

            Color flash = new Color(
                1f, 0.35f, 0.35f, bossBaseColor.a
            );

            bossPortrait.color = Color.Lerp(
                flash,
                bossBaseColor,
                Mathf.Clamp01(elapsed / duration)
            );

            yield return null;
        }

        if (version == hitVersion && bossPortrait != null)
            bossPortrait.color = bossBaseColor;
    }

    private void ClearAttackVisuals()
    {
        foreach (Image projectile in activeProjectiles)
        {
            if (projectile == null)
                continue;

            projectile.gameObject.SetActive(false);
            Destroy(projectile.gameObject);
        }

        activeProjectiles.Clear();
        hitVersion++;

        if (bossPortrait != null)
            bossPortrait.color = bossBaseColor;
    }

    private static Color ElementColor(SlimeElement element)
    {
        return element switch
        {
            SlimeElement.Water => new Color(0.3f, 0.7f, 1f),
            SlimeElement.Fire => new Color(1f, 0.45f, 0.15f),
            SlimeElement.Grass => new Color(0.3f, 1f, 0.4f),
            SlimeElement.Electric => new Color(1f, 0.9f, 0.2f),
            _ => Color.white
        };
    }
}
