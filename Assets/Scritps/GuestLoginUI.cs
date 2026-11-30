using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GuestLoginUI : MonoBehaviour
{
    [SerializeField] private Button guestLoginButton;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private string nextScene = "Lobby";

    private bool waiting;
    private bool moving;
    private bool sceneError;

    private void Start()
    {
        if (statusText != null)
            statusText.text = "게스트로 시작할 수 있습니다.";
    }

    public void OnGuestLogin()
    {
        if (moving) return;

        FirebaseAdService service = FirebaseAdService.Instance;
        if (service == null)
        {
            if (statusText != null)
                statusText.text = "씬에 FirebaseServices 오브젝트를 추가해주세요.";
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextScene))
        {
            sceneError = true;
            if (statusText != null)
                statusText.text = "Next Scene과 Build Profiles의 Scene List를 확인해주세요.";
            return;
        }

        sceneError = false;
        service.GuestLogin();
        waiting = service.LoginStarted;

        if (statusText != null) statusText.text = service.StatusMessage;
        if (guestLoginButton != null) guestLoginButton.interactable = !waiting;
    }

    private void Update()
    {
        if (moving || sceneError || !waiting) return;

        FirebaseAdService service = FirebaseAdService.Instance;
        if (service == null)
        {
            waiting = false;
            if (guestLoginButton != null) guestLoginButton.interactable = true;
            if (statusText != null) statusText.text = "FirebaseServices를 찾을 수 없습니다.";
            return;
        }

        if (statusText != null) statusText.text = service.StatusMessage;
        if (!service.IsReady) return;

        moving = true;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(nextScene);
    }
}
