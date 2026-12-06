using UnityEngine;
using UnityEngine.SceneManagement;

public class TutorialMenu : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "Game";
    public void ReplayTutorial()
    {
        if (!SlimeIAPService.Ready) return;
        if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            Debug.LogError("튜토리얼의 Game Scene Name과 Build Profiles의 씬 목록을 확인해주세요.", this);
            return;
        }
        TutorialManager.RequestReplay();
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameSceneName);
    }
}
