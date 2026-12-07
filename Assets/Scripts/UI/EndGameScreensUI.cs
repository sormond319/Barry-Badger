using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;

public class EndGameScreensUI : MonoBehaviour
{
    public GameObject hudRoot;
    public GameObject startScreenPanel;
    public GameObject failScreenPanel;
    public GameObject winScreenPanel;

    //Breif period after clicking start that keeps from accidentally firing a dart as soon as the game starts
    public float startClickGracePeriod = 0.15f;

    public TMP_Text failTitleText;

    public Image winImage;
    public Sprite winSprite;

    public bool reloadFullSceneOnRestart = true;

    private static float ignoreAttack = -1f;

    public static bool IsIgnoringAttackInput()
    {
        return Time.unscaledDeltaTime < ignoreAttack;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (winImage != null && winSprite != null) 
        {
            winImage.sprite = winSprite;
        }

        if (startScreenPanel != null)
        {
            ShowStartScreen();
        }
        else
        {
            HideAllScreens();
        }
    }

    public void ShowStartScreen()
    {
        if (hudRoot != null) hudRoot.SetActive(false);
        if(failScreenPanel != null) failScreenPanel.SetActive(false);
        if(winScreenPanel != null) winScreenPanel.SetActive(false);
        if (startScreenPanel != null) startScreenPanel.SetActive(true);

        Time.timeScale = 0f;
    }

    public void StartGame()
    {
        ignoreAttack = Time.unscaledTime + Mathf.Max(0f, startClickGracePeriod);
        HideAllScreens();
    }

    public void HideAllScreens()
    {
        if(hudRoot != null) hudRoot.SetActive(true);
        if (failScreenPanel != null) failScreenPanel.SetActive(false);
        if (winScreenPanel != null) winScreenPanel.SetActive(false);
        if (startScreenPanel != null) startScreenPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    // call this if the player hits 0 hp or some other fail condition
    [ContextMenu("Test Fail Screen")]
    public void ShowFailScreen()
    {
        if (hudRoot != null) hudRoot.SetActive(false);
        if (winScreenPanel != null) winScreenPanel.SetActive(false);
        if (startScreenPanel != null) startScreenPanel.SetActive(false);

        if (failScreenPanel != null)
        {
            failScreenPanel.SetActive(true);
        }

        if (failTitleText != null)
        {
            failTitleText.text = "You Failed!";
        }

        Time.timeScale = 0f;
    }

    // call this if the player wins/completes the objective
    [ContextMenu("Test Win Screen")]
    public void ShowWinScreen()
    {
        if (hudRoot != null) hudRoot.SetActive(false);
        if (failScreenPanel != null) failScreenPanel.SetActive(false);
        if (startScreenPanel != null) startScreenPanel.SetActive(false);

        if (winScreenPanel != null)
        {
            winScreenPanel.SetActive(true);
        }

        if (winImage != null)
        {
            if (winSprite != null)
            {
                winImage.sprite = winSprite;
            }

            winImage.enabled = winImage.sprite != null;
        }

        Time.timeScale = 0f;
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;

        if (reloadFullSceneOnRestart)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        else if (GameManager.sharedInstance != null)
        {
            HideAllScreens();
            GameManager.sharedInstance.RespawnPlayer();
        }
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
        HideAllScreens();
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
