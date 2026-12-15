using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class SlimeBgmPlayer : MonoBehaviour
{
    private const string VolumeKey = "slime_bgm_volume_v1";
    public static SlimeBgmPlayer Instance { get; private set; }
    public static event System.Action<float> VolumeChanged;
    public static float Volume => PlayerPrefs.GetFloat(VolumeKey, 0.2f);

    [SerializeField] private AudioClip bgmClip;
    [SerializeField, Range(0f, 1f)] private float defaultVolume = 0.2f;
    [SerializeField] private bool pauseWithGame = true;
    [SerializeField, Min(0.01f)] private float fadeSpeed = 0.5f;
    private AudioSource audioSource;
    private bool started;
    private bool pausedByGame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; VolumeChanged = null; }
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (!PlayerPrefs.HasKey(VolumeKey)) SetVolume(defaultVolume);
        DontDestroyOnLoad(gameObject);
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerPause = false;
        audioSource.volume = 0f;
    }
    private IEnumerator Start()
    {
        if (Instance != this) yield break;
        if (bgmClip == null)
        {
            Debug.LogWarning("SlimeBgmPlayer의 Bgm Clip에 BGM 음원을 연결해주세요.", this);
            yield break;
        }
        if (bgmClip.loadState == AudioDataLoadState.Unloaded) bgmClip.LoadAudioData();
        while (bgmClip.loadState == AudioDataLoadState.Loading) yield return null;
        if (bgmClip.loadState == AudioDataLoadState.Failed)
        {
            Debug.LogWarning("BGM 음원을 불러오지 못했습니다. AudioClip 임포트 설정을 확인해주세요.", this);
            yield break;
        }
        audioSource.clip = bgmClip;
        audioSource.Play();
        started = true;
        if (ShouldPause()) { audioSource.Pause(); pausedByGame = true; }
    }
    private bool ShouldPause()
    {
        return pauseWithGame && (PauseManager.IsPaused || Time.timeScale <= 0f);
    }
    private void Update()
    {
        if (Instance != this || !started || audioSource == null) return;
        bool pause = ShouldPause();
        if (pause != pausedByGame)
        {
            pausedByGame = pause;
            if (pause) audioSource.Pause();
            else audioSource.UnPause();
        }
        audioSource.volume = Mathf.MoveTowards(audioSource.volume, Mathf.Clamp01(Volume),
            Mathf.Max(0.01f, fadeSpeed) * Time.unscaledDeltaTime);
    }
    public static void SetVolume(float value)
    {
        value = float.IsNaN(value) || float.IsInfinity(value) ? 0.2f : Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(VolumeKey, value);
        PlayerPrefs.Save();
        VolumeChanged?.Invoke(value);
    }
    [ContextMenu("BGM 초기 음량으로 복원")]
    public void RestoreDefaultVolume() { SetVolume(defaultVolume); }
    private void OnDisable()
    {
        if (Instance != this || !started || audioSource == null) return;
        audioSource.Pause();
        pausedByGame = true;
    }
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
