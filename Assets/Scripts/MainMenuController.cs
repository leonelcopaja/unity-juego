using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Controls the Spanish main menu and its simple settings panels.</summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Menu panels")]
    public GameObject optionsPanel;
    public GameObject creditsPanel;

    [Header("Main buttons")]
    public Button newGameButton;
    public Button optionsButton;
    public Button creditsButton;
    public Button quitButton;

    [Header("Panel controls")]
    public Button optionsBackButton;
    public Button creditsBackButton;
    public Slider volumeSlider;
    public Toggle fullscreenToggle;

    [Header("Game scene")]
    public string gameplaySceneName = "SampleScene";

    private void Start()
    {
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);

        if (newGameButton != null) newGameButton.onClick.AddListener(StartNewGame);
        if (optionsButton != null) optionsButton.onClick.AddListener(OpenOptions);
        if (creditsButton != null) creditsButton.onClick.AddListener(OpenCredits);
        if (quitButton != null) quitButton.onClick.AddListener(QuitGame);
        if (optionsBackButton != null) optionsBackButton.onClick.AddListener(ClosePanels);
        if (creditsBackButton != null) creditsBackButton.onClick.AddListener(ClosePanels);

        if (volumeSlider != null)
        {
            volumeSlider.value = PlayerPrefs.GetFloat("MenuVolume", 0.75f);
            AudioListener.volume = volumeSlider.value;
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.isOn = PlayerPrefs.GetInt("MenuFullscreen", Screen.fullScreen ? 1 : 0) == 1;
            fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
        }
    }

    public void StartNewGame()
    {
        if (Application.CanStreamedLevelBeLoaded(gameplaySceneName))
            SceneManager.LoadScene(gameplaySceneName);
        else
            Debug.LogWarning("No se encontró la escena de juego: " + gameplaySceneName);
    }

    public void OpenOptions()
    {
        if (optionsPanel != null) optionsPanel.SetActive(true);
        if (creditsPanel != null) creditsPanel.SetActive(false);
    }

    public void OpenCredits()
    {
        if (creditsPanel != null) creditsPanel.SetActive(true);
        if (optionsPanel != null) optionsPanel.SetActive(false);
    }

    public void ClosePanels()
    {
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);
    }

    public void SetVolume(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat("MenuVolume", value);
    }

    public void SetFullscreen(bool enabled)
    {
        Screen.fullScreen = enabled;
        PlayerPrefs.SetInt("MenuFullscreen", enabled ? 1 : 0);
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}
