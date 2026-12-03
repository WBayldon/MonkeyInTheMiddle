using System.Collections.Generic;
using Invector.vCharacterController;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class MainMenuView : MonoBehaviour
{
    // Remains after scene change, so they don't bring the title screen back
    private static bool shownThisSession;
    private const int FadeMs = 250;
    private const int SlideMs = 500;
    private GameStateMachine machine;
    private VisualElement docRoot, container;
    private VisualElement leftControls, rightControls;
    private VisualElement levelSelectPanel, creditsPanel, settingsPanel;
    private Button strafeToggleButton;
    private IVisualElementScheduledItem slideTick;

    // sliding blocks all input while any panel is moving, so one tick is enough
    private bool closing, sliding;

    // Left slot: Level Select. Right slot: Credits OR Settings (never both)
    private bool leftOpen;
    private VisualElement rightOpen;

    private readonly List<(Button button, System.Action handler)> bindings = new();
    [SerializeField] private bool onlyOncePerSession = true;
    [SerializeField] private string containerName = "MainMenu";
    [SerializeField] private LevelList levels;

    private void OnEnable()
    {
        machine = GameStateMachine.Instance;
        if (machine == null)
        {
            Debug.LogError("MainMenu needs a GameStateMachine in the scene.", this);
            enabled = false;
            return;
        }

        if (levels == null)
        {
            Debug.LogError("MainMenu needs a LevelList assigned.", this);
            enabled = false;
            return;
        }

        docRoot = GetComponent<UIDocument>().rootVisualElement;
        docRoot.style.position = Position.Absolute;
        docRoot.style.left = 0;
        docRoot.style.right = 0;
        docRoot.style.top = 0;
        docRoot.style.bottom = 0;

        container = docRoot.Q<VisualElement>(containerName);
        if (container == null)
        {
            Debug.LogError($"No element named '{containerName}' in the main menu UXML.", this);
            enabled = false;
            return;
        }

        leftControls = container.Q<VisualElement>("LeftControls");
        rightControls = container.Q<VisualElement>("RightControls");
        levelSelectPanel = container.Q<VisualElement>("LevelSelect");

        // The "panel" class filter skips any non-panel element that shares these names
        creditsPanel = container.Q<VisualElement>("Credits", "panel");
        settingsPanel = container.Q<VisualElement>("Settings", "panel");

        if (leftControls == null || rightControls == null || levelSelectPanel == null ||
            creditsPanel == null || settingsPanel == null)
        {
            Debug.LogError("MainMenu UXML is missing LeftControls, RightControls, LevelSelect, Credits or Settings.", this);
            enabled = false;
            return;
        }

        Bind(leftControls.Q<Button>("NewGameButton"), OnNewGameClicked);
        Bind(leftControls.Q<Button>("LevelSelectButton"), OnLevelSelectClicked);
        Bind(rightControls.Q<Button>("CreditsButton"), () => OnRightPanelClicked(creditsPanel));
        Bind(rightControls.Q<Button>("SettingsButton"), () => OnRightPanelClicked(settingsPanel));
        Bind(rightControls.Q<Button>("QuitGameButton"), OnQuitClicked);

        Bind(levelSelectPanel.Q<Button>("BackButton"), OnLevelSelectBackClicked);
        Bind(creditsPanel.Q<Button>("BackButton"), () => OnRightBackClicked(creditsPanel));
        Bind(settingsPanel.Q<Button>("BackButton"), () => OnRightBackClicked(settingsPanel));

        // Strafe Movement toggle (On = always strafe, Off = never strafe)
        strafeToggleButton = settingsPanel.Q<VisualElement>("StrafeMoveSetting")?.Q<Button>("SettingToggleButton");
        Bind(strafeToggleButton, OnStrafeToggleClicked);
        RefreshStrafeButton();

        for (int i = 0; ; i++)
        {
            var button = levelSelectPanel.Q<Button>($"Level{i + 1}Button");
            if (button == null) break;

            string scene = levels.Get(i);

            if (string.IsNullOrEmpty(scene))
            {
                button.SetEnabled(false);
                button.AddToClassList("locked");
                continue;
            }

            Bind(button, () => { if (!sliding && !closing) SceneManager.LoadScene(scene); });
        }

        container.style.transitionProperty = new List<StylePropertyName> { "opacity" };
        container.style.transitionDuration = new List<TimeValue> { new TimeValue(FadeMs, TimeUnit.Millisecond) };

        if (onlyOncePerSession && shownThisSession)
        {
            docRoot.style.display = DisplayStyle.None;
            return;
        }

        shownThisSession = true;
        Show();
    }

    private void OnDisable()
    {
        slideTick?.Pause();

        foreach (var (button, handler) in bindings)
            button.clicked -= handler;
        bindings.Clear();
    }

    private void Bind(Button button, System.Action handler)
    {
        if (button == null)
        {
            Debug.LogWarning("MainMenuView: a button the script looks for was not found in the UXML.", this);
            return;
        }

        button.clicked += handler;
        bindings.Add((button, handler));
    }

    /// <summary>
    /// Shows the main menu (call from the pause menu's Main Menu button)
    /// </summary>
    public void Show()
    {
        slideTick?.Pause();

        closing = false;
        sliding = false;
        leftOpen = false;
        rightOpen = null;

        ResetPanel(levelSelectPanel);
        ResetPanel(creditsPanel);
        ResetPanel(settingsPanel);
        container.RemoveFromClassList("locked");
        leftControls.RemoveFromClassList("locked");
        rightControls.RemoveFromClassList("locked");

        container.style.opacity = 1f;
        docRoot.style.display = DisplayStyle.Flex;
        machine.SetState(GameState.MainMenu);
    }

    private static void ResetPanel(VisualElement panel)
    {
        panel.style.display = DisplayStyle.None;
        panel.style.translate = StyleKeyword.Null;
        panel.RemoveFromClassList("driven");
    }

    // Buttons
    private void OnNewGameClicked()
    {
        if (closing || sliding || leftOpen) return;

#if UNITY_EDITOR
        CloseMenu();
#else
        SceneManager.LoadScene(levels.GetFirst());
#endif
    }

    private void OnLevelSelectClicked()
    {
        if (closing || sliding || leftOpen) return;

        leftOpen = true;
        SlideIn(levelSelectPanel, leftControls);
    }

    // Shared by Credits and Settings: only one can occupy the right slot
    private void OnRightPanelClicked(VisualElement panel)
    {
        if (closing || sliding || rightOpen != null) return;

        rightOpen = panel;
        SlideIn(panel, rightControls);
    }

    private void OnStrafeToggleClicked()
    {
        if (closing) return;

        GameSettings.StrafeMovement = !GameSettings.StrafeMovement;
        RefreshStrafeButton();

        var player = FindFirstObjectByType<vThirdPersonInput>();
        if (player != null) player.ApplyStrafeSetting();
    }

    private void RefreshStrafeButton()
    {
        if (strafeToggleButton != null)
            strafeToggleButton.text = GameSettings.StrafeMovement ? "On" : "Off";
    }

    private void OnQuitClicked()
    {
        if (closing || sliding) return;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnLevelSelectBackClicked()
    {
        if (closing || sliding || !leftOpen) return;

        SlideOut(levelSelectPanel, leftControls, () => leftOpen = false);
    }

    private void OnRightBackClicked(VisualElement panel)
    {
        if (closing || sliding || rightOpen != panel) return;

        SlideOut(panel, rightControls, () => rightOpen = null);
    }

    private void CloseMenu()
    {
        closing = true;
        container.style.opacity = 0f;

        container.schedule.Execute(() =>
        {
            docRoot.style.display = DisplayStyle.None;
            closing = false;

            // The player already exists in this scene, so apply the settings directly
            var player = FindFirstObjectByType<vThirdPersonInput>();
            if (player != null) player.ApplyStrafeSetting();

            machine.SetState(GameState.Playing);
        }).ExecuteLater(FadeMs);
    }

    private void SlideIn(VisualElement panel, VisualElement lockedControls)
    {
        sliding = true;

        lockedControls.AddToClassList("locked");
        container.AddToClassList("locked");
        panel.AddToClassList("driven");
        panel.style.translate = new Translate(new Length(0), Length.Percent(100));
        panel.style.display = DisplayStyle.Flex;

        float startTime = Time.unscaledTime;

        slideTick = panel.schedule.Execute(() =>
        {
            float t = Mathf.Clamp01((Time.unscaledTime - startTime) * 1000f / SlideMs);
            float e = 1f - Mathf.Pow(1f - t, 3f);   // ease out

            panel.style.translate = new Translate(new Length(0), Length.Percent(100f * (1f - e)));

            if (t < 1f) return;

            slideTick.Pause();
            panel.style.translate = StyleKeyword.Null;
            panel.RemoveFromClassList("driven");
            container.RemoveFromClassList("locked");
            sliding = false;
        }).Every(10);
    }

    private void SlideOut(VisualElement panel, VisualElement lockedControls, System.Action onDone)
    {
        sliding = true;
        container.AddToClassList("locked");
        panel.AddToClassList("driven");

        float startTime = Time.unscaledTime;

        slideTick = panel.schedule.Execute(() =>
        {
            float t = Mathf.Clamp01((Time.unscaledTime - startTime) * 1000f / SlideMs);
            float e = t * t;   // ease in

            panel.style.translate = new Translate(new Length(0), Length.Percent(100f * e));

            if (t < 1f) return;

            slideTick.Pause();
            ResetPanel(panel);
            lockedControls.RemoveFromClassList("locked");
            container.RemoveFromClassList("locked");
            onDone?.Invoke();
            sliding = false;
        }).Every(10);
    }
}