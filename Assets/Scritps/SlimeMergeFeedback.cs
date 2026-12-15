using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class SlimeMergeFeedback : MonoBehaviour
{
    private static SlimeMergeFeedback instance;
    [Header("합성 이펙트")]
    [Tooltip("기존 스킬 LineRenderer에서 사용하는 Unlit 머티리얼을 연결하세요.")]
    [SerializeField] private Material effectMaterial;
    [SerializeField, Min(0.1f)] private float effectRadius = 0.65f;
    [SerializeField, Min(0.1f)] private float effectDuration = 0.55f;
    [Header("합성 효과음 — 비워두면 기본 소리를 자동 생성")]
    [SerializeField] private AudioClip normalMergeClip;
    [SerializeField] private AudioClip legendaryMergeClip;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 0.45f;
    private AudioSource audioSource;
    private AudioClip generatedNormal;
    private AudioClip generatedLegendary;
    private Material generatedMaterial;
    private bool pausedByGame;
    private bool ownsService;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance() { instance = null; }
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning("SlimeMergeFeedback는 Game 씬에 하나만 두세요.", this);
            enabled = false;
            return;
        }
        instance = this;
        ownsService = true;
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerPause = false;
        if (normalMergeClip == null) generatedNormal = CreateChime(false);
        if (legendaryMergeClip == null) generatedLegendary = CreateChime(true);
        if (effectMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) generatedMaterial = new Material(shader);
            else Debug.LogWarning("합성 이펙트용 Unlit 머티리얼을 연결해주세요.", this);
        }
    }
    private void OnEnable() { if (ownsService) SlimeUnit.MergeCompleted += OnMergeCompleted; }
    private void OnDisable()
    {
        if (!ownsService) return;
        SlimeUnit.MergeCompleted -= OnMergeCompleted;
        if (audioSource != null) audioSource.Stop();
        pausedByGame = false;
    }
    private void Update()
    {
        if (!ownsService || audioSource == null) return;
        bool paused = PauseManager.IsPaused || Time.timeScale <= 0f;
        if (paused == pausedByGame) return;
        pausedByGame = paused;
        if (paused) audioSource.Pause();
        else audioSource.UnPause();
    }
    private void OnMergeCompleted(SlimeUnit result)
    {
        if (result == null || result.Data == null || Time.timeScale <= 0f) return;
        bool legendary = result.Data.grade == SlimeGrade.Legendary;
        Color color = legendary ? new Color(1f, 0.8f, 0.25f) : ElementColor(result.Data.element);
        Material material = effectMaterial != null ? effectMaterial : generatedMaterial;
        if (material != null)
        {
            var effectObject = new GameObject("MergeBurst_" + result.Data.grade);
            effectObject.transform.SetParent(transform, false);
            effectObject.transform.position = result.transform.position;
            var visual = result.VisualRenderer;
            int layer = visual != null ? visual.sortingLayerID : 0;
            int order = visual != null ? Mathf.Clamp(visual.sortingOrder + 40, -32768, 32767) : 40;
            effectObject.AddComponent<MergeBurstEffect>().Initialize(
                material, color, effectRadius * (legendary ? 1.3f : 1f),
                effectDuration * (legendary ? 1.15f : 1f), layer, order, legendary);
        }
        var animation = result.GetComponentInChildren<SlimeIdleAnimation>(true);
        if (animation != null) animation.PlayAttack(0.35f);
        AudioClip clip = legendary
            ? (legendaryMergeClip != null ? legendaryMergeClip : generatedLegendary)
            : (normalMergeClip != null ? normalMergeClip : generatedNormal);
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, soundVolume);
    }
    [ContextMenu("테스트: 선택 유닛 합성 연출")]
    private void PreviewSelected()
    {
        if (!Application.isPlaying || !ownsService) return;
        var selected = BoardInput.Instance != null ? BoardInput.Instance.SelectedUnit : null;
        if (selected == null)
        {
            Debug.Log("Play 중 슬라임을 선택한 뒤 테스트해주세요.", this);
            return;
        }
        OnMergeCompleted(selected);
    }
    private static Color ElementColor(SlimeElement element)
    {
        return element switch
        {
            SlimeElement.Fire => new Color(1f, 0.5f, 0.2f),
            SlimeElement.Water => new Color(0.3f, 0.8f, 1f),
            SlimeElement.Grass => new Color(0.4f, 1f, 0.5f),
            SlimeElement.Electric => new Color(1f, 0.95f, 0.3f),
            _ => Color.white
        };
    }
    private static AudioClip CreateChime(bool legendary)
    {
        const int rate = 22050;
        float duration = legendary ? 0.58f : 0.38f;
        float[] notes = legendary ? new[] { 783.99f, 987.77f, 1174.66f, 1567.98f }
            : new[] { 659.25f, 783.99f, 987.77f };
        float[] samples = new float[Mathf.CeilToInt(rate * duration)];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)rate;
            float value = 0f;
            // 짧은 말랑한 팝 소리 뒤에 올라가는 차임을 겹칩니다.
            if (time < 0.09f)
            {
                float envelope = Mathf.Sin(Mathf.PI * time / 0.09f);
                value += 0.24f * envelope * Mathf.Sin(2f * Mathf.PI * (240f * time + 1300f * time * time));
            }
            for (int note = 0; note < notes.Length; note++)
            {
                float local = time - note * 0.045f;
                if (local < 0f) continue;
                float attack = Mathf.Clamp01(local / 0.008f);
                float envelope = attack * Mathf.Exp(-local * 15f);
                value += 0.14f * envelope * Mathf.Sin(2f * Mathf.PI * notes[note] * local);
                value += 0.025f * envelope * Mathf.Sin(4f * Mathf.PI * notes[note] * local);
            }
            float fade = Mathf.Clamp01((duration - time) / 0.06f);
            samples[i] = Mathf.Clamp(value * fade, -0.9f, 0.9f);
        }
        var clip = AudioClip.Create(legendary ? "GeneratedLegendaryMerge" : "GeneratedMerge", samples.Length, 1, rate, false);
        if (!clip.SetData(samples, 0))
        {
            Destroy(clip);
            return null;
        }
        return clip;
    }
    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (generatedNormal != null) Destroy(generatedNormal);
        if (generatedLegendary != null) Destroy(generatedLegendary);
        if (generatedMaterial != null) Destroy(generatedMaterial);
    }
}
