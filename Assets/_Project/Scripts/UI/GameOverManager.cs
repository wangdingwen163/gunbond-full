using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class GameOverManager : MonoBehaviour
{
    public static GameOverManager instance;

    public GameObject gameOverPanel;
    public Text gameOverScoreText;

    private void Awake()
    {
        instance = this;
        gameOverPanel.SetActive(false);
    }

    public void ShowGameOver()
    {
        gameOverPanel.SetActive(true);

        // �� ��ȷ��ȡ��ķ����ű�
        int scores= ScoreBoard.scroes;
        gameOverScoreText.text = $"score : {scores}";
    }

    public void RestartGame()
    {
        Debug.Log("[RUN] again src=gameover");
        ScoreBoard.scroes = 0;    // �� ���÷���
        BuffRuntime.Reset();
        SceneManager.LoadScene(0);
    }
}
