using UnityEngine;
using UnityEngine.UI;

// 파견 패널 밖의 항상 활성화된 오브젝트에 붙입니다.
public class DispatchBattleView : MonoBehaviour
{
    [SerializeField] private RawImage battleImage;
    [SerializeField, Min(128)] private int resolution = 768;
    [SerializeField, Min(1f)] private float cameraSize = 5.5f;
    [SerializeField] private Color background = new Color(0.12f, 0.18f, 0.14f, 1f);
    private Camera battleCamera;
    private RenderTexture texture;
    private void Start()
    {
        if (battleImage == null)
        {
            Debug.LogError("DispatchBattleView에 Battle Image를 연결해주세요.", this);
            enabled = false;
            return;
        }
        texture = new RenderTexture(
    resolution,
    resolution,
    24,
    RenderTextureFormat.ARGB32
);
        texture.name = "DispatchBattleTexture";
        texture.Create();
        var cameraObject = new GameObject("DispatchCamera");
        cameraObject.transform.SetParent(transform);
        cameraObject.transform.position =
    CombatSpace.DispatchCenter + new Vector3(0f, -1f, -10f);
        battleCamera = cameraObject.AddComponent<Camera>();
        battleCamera.orthographic = true;
        battleCamera.orthographicSize = cameraSize;
        battleCamera.clearFlags = CameraClearFlags.SolidColor;
        Color clearColor = background;
        clearColor.a = 0f;
        battleCamera.backgroundColor = clearColor;
        battleCamera.nearClipPlane = 0.1f;
        battleCamera.farClipPlane = 30f;
        battleCamera.targetTexture = texture;
        battleCamera.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
        battleImage.texture = texture;
        battleImage.color = Color.white;
        battleImage.raycastTarget = false;
    }
    private void LateUpdate()
    {
        if (battleCamera == null || battleImage == null) return;
        Rect rect = battleImage.rectTransform.rect;
        battleCamera.aspect = Mathf.Max(0.1f, rect.width / Mathf.Max(1f, rect.height));
        battleCamera.orthographicSize = cameraSize;
        // 화면을 닫아도 전투는 유지하고 카메라 렌더링만 쉽니다.
        battleCamera.enabled = battleImage.isActiveAndEnabled;
    }
    private void OnDestroy()
    {
        if (battleCamera != null) battleCamera.targetTexture = null;
        if (battleImage != null) battleImage.texture = null;
        if (texture != null) { texture.Release(); Destroy(texture); }
    }
}
