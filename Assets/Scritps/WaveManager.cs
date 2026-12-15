using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class WaveManager : MonoBehaviour
{
    [Header("난이도")]
    [SerializeField] private DifficultyTable difficultyTable;

    [Header("적 생성")]
    [SerializeField] private EnemyMovement enemyPrefab;
    [SerializeField] private Transform[] points;

    [Header("웨이브")]
    [SerializeField, Min(1)] private int totalWaves = 10;
    [SerializeField, Min(0f)] private float preparationTime = 10f;
    [SerializeField, Min(0.1f)] private float waveInterval = 25f;
    [SerializeField, Min(0.1f)] private float spawnInterval = 1f;

    [Header("적 능력치")]
  
    [SerializeField, Min(0)] private int goldReward = 1;

    [Header("패배 조건")]
    [SerializeField, Min(1)] private int enemyLimit = 70;

    [Header("화면 표시")]
    [SerializeField] private TMP_Text waveText;
    [SerializeField] private TMP_Text enemyCountText;
    [SerializeField] private TMP_Text statusText;

    [Header("보스")]
    [SerializeField] private EnemyMovement bossPrefab;
    [SerializeField, Min(1)] private int bossEveryWaves = 10;
    [SerializeField, Min(0.1f)] private float bossTimeLimit = 180f;
    [SerializeField, Min(1f)] private float firstBossHealth = 300f;
    [SerializeField, Min(0f)] private float bossHealthGrowth = 200f;
    [SerializeField, Min(0)] private int bossGoldReward = 100;
    [SerializeField] private TMP_Text bossText;

    [Header("결과 화면")]
    [SerializeField] private ResultUI resultUI;

    [SerializeField] private WaveManager waveManager;
    [Header("일반 적 웨이브 데이터")]
    [SerializeField] private WaveTable waveTable;


    public bool IsGameEnded => gameEnded;

    private float sessionStartTime;

    private readonly List<BossTimer> bosses = new();

    private int currentWave;
    private int pendingSpawns;
    private float nextWaveTime;
    private bool ready;
    private bool gameEnded;

    private IEnumerator Start()
    {
        Time.timeScale = 1f;
        GameDifficulty.BeginRun(difficultyTable);

        if (!ValidateSetup())
        {
            if (statusText != null)
                statusText.text = "웨이브 설정을 확인해주세요.";

            yield break;
        }

        // 시간을 멈추지 않으므로 튜토리얼의 입력·애니메이션은 계속됩니다.
        while (TutorialManager.IsRunning)
        {
            if (waveText != null) waveText.text = "튜토리얼 진행 중";
            yield return null;
        }

        ready = true;
        SlimeAnalyticsService.Track("game_start", "difficulty", GameDifficulty.RunType.ToString().ToLowerInvariant());
        StartCoroutine(RunWaves());

        Time.timeScale = 1f;
        sessionStartTime = Time.time;
    }

    private bool ValidateSetup()
    {
        if (enemyPrefab == null ||
            points == null || points.Length < 2)
        {
            Debug.LogError("적 프리팹과 경로를 연결해주세요.", this);
            return false;
        }

        if (enemyPrefab.GetComponent<EnemyHealth>() == null)
        {
            Debug.LogError("적 프리팹에 EnemyHealth가 필요합니다.", this);
            return false;
        }

        foreach (Transform point in points)
        {
            if (point == null)
            {
                Debug.LogError("비어 있는 경로 지점이 있습니다.", this);
                return false;
            }
        }

        if (bossPrefab == null ||
    bossPrefab.GetComponent<EnemyHealth>() == null ||
    bossPrefab.GetComponent<BossTimer>() == null)
        {
            Debug.LogError(
                "Boss 프리팹에 EnemyHealth와 BossTimer를 연결해주세요.",
                this
            );
            return false;
        }
        if (waveTable == null)
        {
            Debug.LogError("WaveTable을 연결해주세요.", this);
            return false;
        }

        if (enemyPrefab.GetComponent<SpriteRenderer>() == null)
        {
            Debug.LogError(
                "Enemy 프리팹의 루트에 SpriteRenderer가 필요합니다.",
                this
            );
            return false;
        }

        for (int number = 1; number <= Mathf.Max(1, totalWaves); number++)
        {
            WaveRow row = waveTable.GetWave(number);

            if (row == null)
            {
                Debug.LogError(
                    $"{number}웨이브 데이터가 없습니다.",
                    this
                );
                return false;
            }

            if (row.health <= 0f ||
                float.IsNaN(row.health) ||
                float.IsInfinity(row.health) ||
                row.goldMultiplier < 0f ||
                float.IsNaN(row.goldMultiplier) ||
                float.IsInfinity(row.goldMultiplier))
            {
                Debug.LogError(
                    $"{number}웨이브 배율을 확인해주세요.",
                    this
                );
                return false;
            }

            if (waveTable.GetAppearance(row.appearanceId) == null)
            {
                Debug.LogError(
                    $"{number}웨이브 외형을 찾을 수 없습니다: " +
                    row.appearanceId,
                    this
                );
                return false;
            }
        }

        return true;
    }

    private void Update()
    {
        if (!ready)
            return;

        if (enemyCountText != null)
        {
            enemyCountText.text =
                $"남은 적: {EnemyHealth.AliveCount} / {enemyLimit}";
        }

        if (gameEnded)
            return;

        // 70마리는 허용, 71마리부터 패배합니다.
        if (EnemyHealth.AliveCount > enemyLimit)
        {
            EndGame(false);
            return;
        }

        if (waveText != null)
        {
            if (currentWave == 0)
            {
                waveText.text =
                    $"[{GameDifficulty.RunName}] 준비: {RemainingSeconds()}초";
            }
            else if (currentWave < totalWaves)
            {
                waveText.text =
                    $"[{GameDifficulty.RunName}] 웨이브 {currentWave}/{totalWaves}" +
                    $" · 다음: {RemainingSeconds()}초";
            }
            else
            {
                waveText.text =
                    $"[{GameDifficulty.RunName}] 웨이브 {currentWave}/{totalWaves}";
            }
        }
        if (!ready)
            return;
        UpdateBossText();
    }



    private int RemainingSeconds()
    {
        return Mathf.CeilToInt(
            Mathf.Max(0f, nextWaveTime - Time.time)
        );
    }

    private IEnumerator RunWaves()
    {
        nextWaveTime = Time.time + Mathf.Max(0f, preparationTime);

        yield return new WaitForSeconds(
            Mathf.Max(0f, preparationTime)
        );

        int waveCount = Mathf.Max(1, totalWaves);
        int bossInterval = Mathf.Max(1, bossEveryWaves);

        for (int wave = 1; wave <= waveCount; wave++)
        {
            currentWave = wave;

            // 보스 웨이브에도 일반 적은 등장합니다.
            if (wave % bossInterval == 0)
            {
                int bossNumber = wave / bossInterval;
                SpawnBoss(bossNumber);

                if (gameEnded)
                    yield break;
            }

            WaveRow row = waveTable.GetWave(wave);

            const int count = 10;
            pendingSpawns += count;

            StartCoroutine(SpawnWave(row, count));

            if (gameEnded)
                yield break;

            if (wave < waveCount)
            {
                nextWaveTime = Time.time +
                    Mathf.Max(0.1f, waveInterval);

                yield return new WaitForSeconds(
                    Mathf.Max(0.1f, waveInterval)
                );
            }
        }

        if (statusText != null)
            statusText.text = "보스와 남은 적을 모두 처치하세요.";

        while (pendingSpawns > 0 || EnemyHealth.AliveCount > 0)
            yield return null;

        EndGame(true);
    }

    private void SpawnBoss(int bossNumber)
    {
        EnemyMovement boss = Instantiate(
            bossPrefab,
            points[0].position,
            Quaternion.identity
        );

        boss.name = $"Boss_{currentWave}";
        boss.SetPath(points);

        float health = GameDifficulty.ScaleHealth(
            firstBossHealth + (bossNumber - 1) * bossHealthGrowth
        );

        boss.GetComponent<EnemyHealth>().Configure(
            health,
            bossGoldReward
        );

        BossTimer timer = boss.GetComponent<BossTimer>();

        int appearedWave = currentWave;

        timer.Initialize(
            bossTimeLimit,
            () => EndGame(
                false,
                $"{appearedWave}웨이브 보스 제한 시간 초과!"
            )
        );

        bosses.Add(timer);

        if (EnemyHealth.AliveCount > enemyLimit)
            EndGame(false);
    }

    private void UpdateBossText()
    {
        bosses.RemoveAll(boss => boss == null || !boss.IsAlive);

        if (bossText == null)
            return;

        string text = "";

        foreach (BossTimer boss in bosses)
        {
            int seconds = Mathf.CeilToInt(boss.RemainingTime);
            int minutes = seconds / 60;
            int remainingSeconds = seconds % 60;

            if (text.Length > 0)
                text += "\n";

            text += $"{boss.name}: {minutes}:{remainingSeconds:00}";
        }

        bossText.text = text;
    }

    private IEnumerator SpawnWave(WaveRow row, int count)
    {
        WaveAppearance appearance =
            waveTable.GetAppearance(row.appearanceId);

        float health = GameDifficulty.ScaleHealth(row.health);

        int reward = Mathf.FloorToInt(
            goldReward * row.goldMultiplier
        );

        for (int i = 0; i < count; i++)
        {
            EnemyMovement enemy = Instantiate(
                enemyPrefab,
                points[0].position,
                Quaternion.identity
            );

            enemy.name = $"Enemy_Wave{row.wave}_{i + 1}";
            enemy.SetPath(points);

            SpriteRenderer renderer =
                enemy.GetComponent<SpriteRenderer>();

            // 비어 있으면 Enemy 프리팹의 기존 Sprite를 사용합니다.
            if (appearance.sprite != null)
                renderer.sprite = appearance.sprite;

            renderer.color = appearance.color;

            if (enemy.TryGetComponent(out EnemyWalkAnimator walkAnimator))
            {
                walkAnimator.Configure(appearance.walkAnimation);
            }

            EnemyHealth enemyHealth =
                enemy.GetComponent<EnemyHealth>();

            enemyHealth.Configure(health, reward);

            pendingSpawns--;

            if (EnemyHealth.AliveCount > enemyLimit)
            {
                EndGame(false);
                yield break;
            }

            if (i < count - 1)
            {
                yield return new WaitForSeconds(
                    Mathf.Max(0.1f, spawnInterval)
                );
            }
        }
    }

    private void EndGame(bool cleared, string reason = null)
    {
        if (gameEnded)
            return;

        gameEnded = true;
        SlimeAnalyticsService.Track("game_over", "score", currentWave,
            "difficulty", GameDifficulty.RunType.ToString().ToLowerInvariant());
        StopAllCoroutines();

        string message = cleared
            ? "모든 웨이브를 완료했습니다."
            : reason ?? $"적이 {enemyLimit}마리를 넘었습니다.";

        if (statusText != null)
            statusText.text = message;

        // 선택 표시를 정리하고 배치 입력을 중지합니다.
        if (BoardInput.Instance != null)
            BoardInput.Instance.enabled = false;

        if (resultUI != null)
        {
            resultUI.Show(
                cleared,
                message,
                currentWave,
                Time.time - sessionStartTime
            );
        }

        Debug.Log(message, this);

        Time.timeScale = 0f;
    }
}
