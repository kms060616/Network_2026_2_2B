using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class DispatchUnitIcon : MonoBehaviour
{
    [SerializeField] private Image portrait;
    [SerializeField] private TMP_Text nameText;


    public SlimeUnit Unit { get; private set; }

    public Vector3 AttackOrigin => portrait != null
        ? portrait.transform.position
        : transform.position;

    private Vector3 portraitBaseScale;
    private Coroutine attackRoutine;

    private void Awake()
    {
        portraitBaseScale = portrait != null
            ? portrait.transform.localScale
            : Vector3.one;
    }

    public void PlayAttack()
    {
        if (!isActiveAndEnabled || portrait == null)
            return;

        if (attackRoutine != null)
            StopCoroutine(attackRoutine);

        attackRoutine = StartCoroutine(AttackMotion());
    }

    private IEnumerator AttackMotion()
    {
        float elapsed = 0f;
        const float duration = 0.16f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / duration);
            float stretch = Mathf.Sin(progress * Mathf.PI) * 0.15f;

            portrait.transform.localScale = new Vector3(
                portraitBaseScale.x * (1f - stretch),
                portraitBaseScale.y * (1f + stretch),
                portraitBaseScale.z
            );

            yield return null;
        }

        portrait.transform.localScale = portraitBaseScale;
        attackRoutine = null;
    }

    private void OnDisable()
    {
        if (attackRoutine != null)
            StopCoroutine(attackRoutine);

        attackRoutine = null;

        if (portrait != null)
            portrait.transform.localScale = portraitBaseScale;
    }

    public void Bind(SlimeUnit unit)
    {
        Unit = unit;
        if (unit == null || unit.Data == null)
            return;

        SlimeData data = unit.Data;

        if (portrait != null)
        {
            Sprite sprite = data.sprite;

            // 데이터에 이미지가 없으면 기존 유닛의 Sprite 사용
            if (sprite == null && unit.VisualRenderer != null)
            {
                sprite = unit.VisualRenderer.sprite;
            }

            portrait.sprite = sprite;
            portrait.color = data.color;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
        }

        if (nameText != null)
        {
            string upgrade = unit.UpgradeLevel > 0
                ? $" +{unit.UpgradeLevel}"
                : "";

            nameText.text = data.unitName + upgrade;
            nameText.raycastTarget = false;
        }
    }
}
