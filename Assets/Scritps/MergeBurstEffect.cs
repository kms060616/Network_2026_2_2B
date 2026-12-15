using UnityEngine;
using UnityEngine.Rendering;

public class MergeBurstEffect : MonoBehaviour
{
    private const int RingSegments = 48;
    private LineRenderer outerRing;
    private LineRenderer innerRing;
    private LineRenderer[] stars;
    private Vector3[] directions;
    private readonly Vector3[] ringPoints = new Vector3[RingSegments];
    private Color color;
    private float radius;
    private float duration;
    private float elapsed;
    private bool initialized;

    public void Initialize(Material material, Color tint, float burstRadius, float lifetime,
        int sortingLayerId, int sortingOrder, bool legendary)
    {
        color = tint;
        radius = Mathf.Max(0.1f, burstRadius);
        duration = Mathf.Max(0.1f, lifetime);
        outerRing = CreateLine("OuterRing", material, sortingLayerId, sortingOrder, 0.035f);
        innerRing = CreateLine("InnerRing", material, sortingLayerId, sortingOrder, 0.025f);
        outerRing.positionCount = innerRing.positionCount = RingSegments;
        int count = legendary ? 16 : 10;
        stars = new LineRenderer[count];
        directions = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)count * Mathf.PI * 2f) + 0.2f;
            directions[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            stars[i] = CreateLine("Sparkle_" + i, material, sortingLayerId, sortingOrder, 0.012f);
            stars[i].positionCount = 8;
            for (int point = 0; point < 8; point++)
            {
                float theta = point * Mathf.PI / 4f;
                float size = point % 2 == 0 ? 1f : 0.25f;
                stars[i].SetPosition(point, new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), 0f) * size);
            }
        }
        initialized = true;
        Draw(0f);
    }
    private LineRenderer CreateLine(string objectName, Material material, int layer, int order, float width)
    {
        var lineObject = new GameObject(objectName);
        lineObject.transform.SetParent(transform, false);
        var line = lineObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = width;
        line.numCornerVertices = 2;
        line.numCapVertices = 2;
        line.sortingLayerID = layer;
        line.sortingOrder = order;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }
    private void Update()
    {
        if (!initialized || Time.timeScale <= 0f) return;
        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        Draw(progress);
        if (progress >= 1f)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
    private void Draw(float progress)
    {
        float ease = 1f - Mathf.Pow(1f - progress, 3f);
        float alpha = (1f - progress) * (1f - progress);
        Color tint = Color.Lerp(Color.white, color, Mathf.Clamp01(progress * 4f));
        tint.a = alpha;
        DrawRing(outerRing, radius * Mathf.Lerp(0.12f, 1f, ease), tint);
        Color inner = Color.Lerp(color, Color.white, 0.65f);
        inner.a = alpha * 0.8f;
        DrawRing(innerRing, radius * Mathf.Lerp(0.06f, 0.68f, ease), inner);
        for (int i = 0; i < stars.Length; i++)
        {
            float distance = radius * (0.15f + ease * (0.9f + (i % 3) * 0.1f));
            stars[i].transform.localPosition = directions[i] * distance;
            float size = radius * (0.09f + (i % 2) * 0.035f) * Mathf.Sin((0.15f + progress * 0.85f) * Mathf.PI);
            stars[i].transform.localScale = Vector3.one * Mathf.Max(0.001f, size);
            stars[i].startColor = stars[i].endColor = tint;
        }
    }
    private void DrawRing(LineRenderer ring, float ringRadius, Color tint)
    {
        for (int i = 0; i < RingSegments; i++)
        {
            float angle = i / (float)RingSegments * Mathf.PI * 2f;
            ringPoints[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * ringRadius;
        }
        ring.SetPositions(ringPoints);
        ring.startColor = ring.endColor = tint;
    }
}
