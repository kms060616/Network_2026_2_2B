using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class BgmVolumeUI : MonoBehaviour
{
    [SerializeField] private TMP_Text volumeText;
    private Slider slider;
    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
    }
    private void OnEnable()
    {
        SlimeBgmPlayer.VolumeChanged += Refresh;
        slider.onValueChanged.AddListener(OnValueChanged);
        Refresh(SlimeBgmPlayer.Volume);
    }
    private void OnDisable()
    {
        SlimeBgmPlayer.VolumeChanged -= Refresh;
        slider.onValueChanged.RemoveListener(OnValueChanged);
    }
    private void OnValueChanged(float value) { SlimeBgmPlayer.SetVolume(value); }
    private void Refresh(float value)
    {
        value = Mathf.Clamp01(value);
        slider.SetValueWithoutNotify(value);
        if (volumeText != null) volumeText.text = $"BGM {value * 100f:0}%";
    }
}
