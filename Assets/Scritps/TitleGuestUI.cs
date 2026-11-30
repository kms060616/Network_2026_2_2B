using TMPro;
using UnityEngine;

public class TitleGuestUI : MonoBehaviour
{
    [SerializeField] private TMP_Text guestText;

    private void Update()
    {
        if (guestText == null)
            return;

        FirebaseAdService service = FirebaseAdService.Instance;

        if (service == null)
        {
            guestText.text = "로그인이 필요합니다.";
            return;
        }

        if (!service.IsReady)
        {
            guestText.text = service.StatusMessage;
            return;
        }

        string uid = service.Uid;
        string shortUid = uid.Substring(
            0,
            Mathf.Min(6, uid.Length)
        );

        guestText.text = $"손님 {shortUid}";
    }
}
