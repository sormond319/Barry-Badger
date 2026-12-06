using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class EndGameScreensUI : MonoBehaviour
{
    public GameObject hudRoot;
    public GameObject failScreenPanel;
    public GameObject winScreenPanel;

    public TMP_Text failTitleText;

    public Image winImage;
    public Sprite winSprite;

    public bool reloadFullSceneOnRestart = true;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        HideAllScreens();

        if (winImage != null && winSprite != null) 
        {
            winImage.sprite = winSprite;
        }
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void HideAllScreens()
    {
        if(hudRoot != null) hudRoot.SetActive(true);
        if (failScreenPanel != null) failScreenPanel.SetActive(false);
        if (winScreenPanel != null) winScreenPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    // call this if the player hits 0 hp or some other fail condition
    [ContextMenu("Test Fail Screen")]
    public void ShowFailScreen()
    {
        if (hudRoot != null) hudRoot.SetActive(false);
        if (winScreenPanel != null) winScreenPanel.SetActive(false);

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
        Time.timeScale += 1f;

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
