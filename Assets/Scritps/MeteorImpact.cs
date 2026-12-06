using UnityEngine;

public class MeteorImpact : MonoBehaviour
{
    public event System.Action<int> Impacted;
    public Transform EffectParent { get; set; }

    [Header("추가 충돌 이펙트")]
    [SerializeField, Range(0, 12)]
    private int extraEffectCount = 4;

    [SerializeField, Range(0f, 1f)]
    private float extraSpreadRatio = 0.6f;

    [SerializeField, Range(0.1f, 1f)]
    private float extraEffectScale = 0.45f;
    private int combatId;
    [SerializeField]
    private Vector3 fallOffset =
        new Vector3(2f, 5f, 0f);

    private Vector3 startPosition;
    private Vector3 impactPosition;

    private float damage;
    private float radius;
    private float stunDuration;
    private float fallDuration;
    private float elapsed;

    private SlimeSkillEffect impactEffect;
    private Color effectColor;
    private bool initialized;

    public void Initialize(
        Vector3 center,
        float hitDamage,
        float hitRadius,
        float stunTime,
        float fallTime,
        SlimeSkillEffect effect,
        Color color)
    {
        combatId = CombatSpace.At(center);
        impactPosition = center;
        startPosition = center + fallOffset;

        damage = hitDamage;
        radius = Mathf.Max(0f, hitRadius);
        stunDuration = Mathf.Max(0f, stunTime);
        fallDuration = Mathf.Max(0.01f, fallTime);

        impactEffect = effect;
        effectColor = color;

        transform.position = startPosition;
        initialized = true;
    }

    private void Update()
    {
        if (!initialized || Time.timeScale == 0f)
            return;

        elapsed += Time.deltaTime;

        float progress = Mathf.Clamp01(elapsed / fallDuration);

        // 처음에는 느리고, 지면에 가까워질수록 빨라집니다.
        transform.position = Vector3.Lerp(
            startPosition,
            impactPosition,
            progress * progress
        );

        if (progress >= 1f)
            Impact();
    }

    private void Impact()
    {
        initialized = false;

        if (impactEffect != null)
        {
            // 중앙의 큰 충돌 이펙트
            SlimeSkillEffect mainEffect = Instantiate(
                impactEffect,
                impactPosition,
                Quaternion.identity,
                EffectParent
            );

            mainEffect.Initialize(radius, effectColor);

            // 주변에 퍼지는 작은 충돌 이펙트
            for (int i = 0; i < extraEffectCount; i++)
            {
                Vector2 offset =
                    Random.insideUnitCircle * radius * extraSpreadRatio;

                Vector3 position = impactPosition +
                    new Vector3(offset.x, offset.y, 0f);

                SlimeSkillEffect extraEffect = Instantiate(
                    impactEffect,
                    position,
                    Quaternion.identity,
                    EffectParent
                );

                extraEffect.Initialize(
                    radius * extraEffectScale,
                    effectColor
                );
            }
        }

        EnemyHealth[] enemies = CombatSpace.FindEnemies(combatId);

        float radiusSquared = radius * radius;
        int hitCount = 0;

        foreach (EnemyHealth enemy in enemies)
        {
            if (enemy.IsDead || !enemy.isActiveAndEnabled)
                continue;

            Vector2 offset =
                enemy.transform.position - impactPosition;

            if (offset.sqrMagnitude > radiusSquared)
                continue;

            enemy.TakeDamage(damage);
            hitCount++;

            // 피해를 받고 살아남은 적에게만 스턴을 적용합니다.
            if (!enemy.IsDead &&
                enemy.TryGetComponent(out EnemyStun stun))
            {
                stun.ApplyStun(stunDuration);
            }
        }

        Impacted?.Invoke(hitCount);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
