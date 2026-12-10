using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class PauseManager : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [Tooltip("Column of pause menu buttons. Left empty, the pause panel's \"Button Container\" child is used.")]
    [SerializeField] private Transform buttonContainer;
    [Tooltip("Pause menu title. Left empty, the pause panel's \"Title\" child is used.")]
    [SerializeField] private RectTransform titleRect;
    [Tooltip("Label showing the open world's name. Left empty, the pause panel's \"currentWorldName\" child is used.")]
    [SerializeField] private RectTransform worldNameRect;
    private MainMenuStyler menuStyler;
    private TMP_Text currentWorldNameLabel;

    // The pause menu's column of buttons. Code that adds its own buttons or rows
    // to the menu (Backups, tick speed) goes through this instead of looking the
    // objects up by name itself.
    public Transform ButtonContainer => buttonContainer != null ? buttonContainer : buttonContainer = FindPanelChild("Button Container");

    // The Resume button: the one whose click calls ResumeGame.
    public Button ResumeButton => FindButtonCalling(nameof(ResumeGame));

    private RectTransform TitleRect => titleRect != null ? titleRect : titleRect = FindPanelChild("Title") as RectTransform;

    private RectTransform WorldNameRect => worldNameRect != null ? worldNameRect : worldNameRect = FindPanelChild("currentWorldName") as RectTransform;

    private Transform FindPanelChild(string childName) => pausePanel != null ? pausePanel.transform.Find(childName) : null;

    // The first pause menu button whose click (set in the scene) calls methodName.
    private Button FindButtonCalling(string methodName)
    {
        if (pausePanel == null) return null;
        foreach (Button candidate in pausePanel.GetComponentsInChildren<Button>(true))
        {
            for (int index = 0; index < candidate.onClick.GetPersistentEventCount(); index++)
            {
                if (candidate.onClick.GetPersistentMethodName(index) == methodName) return candidate;
            }
        }
        return null;
    }

    public static bool IsPaused { get; private set; }

    private void Start()
    {
        IsPaused = false;
        pausePanel.SetActive(false);

        EnsureBackupsButton();
        EnsureMenuStyler();
        menuStyler.ApplyTo(pausePanel.transform);

        Time.timeScale = 1f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (InventoryGrid.ClosedThisFrame || Player.ConsumeWireCancelThisFrame() || PackagingWandController.IsConfirmationOpen ||
            PackagingWandController.ClosedThisFrame) return;
        if (Player.IsTypingSignalLabel) return;
        if (KeybindSettings.WasPressedThisFrame(KeybindSettings.Pause))
        {
            TogglePause();
        }
    }

    public void TogglePause()
    {
        if (IsPaused)
        {
            ResumeGame();
        }
        else
        {
            PauseGame();
        }
    }

    public void PauseGame()
    {
        InventoryGrid.Close();
        //Debug.Log("Pause");
        IsPaused = true;

        if (menuStyler == null) EnsureMenuStyler();
        menuStyler.ApplyTo(pausePanel.transform);
        UpdateCurrentWorldNameLabel();
        pausePanel.SetActive(true);
        LayOutPausePanel();

        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void EnsureMenuStyler()
    {
        if (menuStyler != null) return;

        menuStyler = FindFirstObjectByType<MainMenuStyler>();
        if (menuStyler != null) return;

        if (pausePanel != null)
        {
            menuStyler = pausePanel.GetComponent<MainMenuStyler>();
            if (menuStyler == null) menuStyler = pausePanel.AddComponent<MainMenuStyler>();
            return;
        }

        menuStyler = gameObject.AddComponent<MainMenuStyler>();
    }

    private void UpdateCurrentWorldNameLabel()
    {
        if (currentWorldNameLabel == null && WorldNameRect != null)
            currentWorldNameLabel = WorldNameRect.GetComponent<TMP_Text>();

        if (currentWorldNameLabel == null) return;

        WorldSaveSystem saveSystem = WorldSaveSystem.Instance;
        string worldName = saveSystem != null ? saveSystem.WorldName : WorldSaveSystem.PendingWorldName;
        currentWorldNameLabel.text = string.IsNullOrWhiteSpace(worldName) ? "World" : worldName;
    }

    public void ResumeGame()
    {
        //Debug.Log("Resume");
        IsPaused = false;

        pausePanel.SetActive(false);

        Time.timeScale = 1f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Pause panel, top down: the title (MainMenuStyler places it), the world
    // name right under it, then the button column hanging below that. The pause
    // canvas uses constant pixel size, so in a small window the column can reach
    // the hotbar at the bottom of the screen; it is then scaled down until its
    // last button clears the hotbar.
    private const float WorldNameHeight = 44f;
    private const float ButtonsGap = 16f;
    private const float HotbarClearance = 16f;
    private const float MinimumButtonScale = 0.4f;

    private void LayOutPausePanel()
    {
        if (pausePanel == null) return;
        RectTransform buttons = ButtonContainer as RectTransform;
        if (buttons == null) return;
        RectTransform title = TitleRect;
        RectTransform worldName = WorldNameRect;

        // Distance down from the panel's top edge where the next element starts.
        float y = title != null ? title.anchoredPosition.y - title.pivot.y * title.rect.height : -212f;

        if (worldName != null)
        {
            AnchorToTop(worldName);
            worldName.sizeDelta = new Vector2(Mathf.Max(worldName.sizeDelta.x, 750f), WorldNameHeight);
            worldName.anchoredPosition = new Vector2(0f, y);
            y -= WorldNameHeight;
        }

        AnchorToTop(buttons);
        buttons.anchoredPosition = new Vector2(0f, y - ButtonsGap);
        buttons.localScale = Vector3.one;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(buttons);

        // Overlay canvas: world corners are screen pixels (y up from the bottom).
        var corners = new Vector3[4];
        buttons.GetWorldCorners(corners);
        float top = corners[1].y;
        float bottom = corners[0].y;
        float floor = HotbarTopOnScreen() + HotbarClearance;
        if (bottom < floor && top > floor && top > bottom)
        {
            float scale = Mathf.Max(MinimumButtonScale, (top - floor) / (top - bottom));
            buttons.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private static void AnchorToTop(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
    }

    // Screen y of the top of the hotbar (0 when there is none).
    private static float HotbarTopOnScreen()
    {
        float top = 0f;
        var corners = new Vector3[4];
        foreach (HotbarSlot slot in FindObjectsByType<HotbarSlot>(FindObjectsSortMode.None))
        {
            if (!slot.isActiveAndEnabled || !(slot.transform is RectTransform slotRect)) continue;
            slotRect.GetWorldCorners(corners);
            top = Mathf.Max(top, corners[1].y);
        }
        return top;
    }

    // Pause menu Backups button: save, go to the main menu and open this
    // world's Backups panel there. Backups are managed from the main menu so a
    // restore never happens while the world is open (WorldBackups.Restore).
    public void OpenBackups()
    {
        WorldSaveSystem saveSystem = WorldSaveSystem.Instance;
        string worldName = saveSystem != null ? saveSystem.WorldName : null;
        if (saveSystem != null) saveSystem.SaveNow();
        WorldBackupsPanel.PendingWorldName = worldName;
        ReturnToMainMenu();
    }

    // Adds a Backups button above Return to Main Menu, copied from that button
    // so it matches. Done in code so the scene file doesn't need editing.
    private void EnsureBackupsButton()
    {
        if (pausePanel == null || (ButtonContainer != null && ButtonContainer.Find("BackupsButton") != null)) return;

        Button template = FindButtonCalling(nameof(ReturnToMainMenu));
        if (template == null)
        {
            Debug.LogWarning("PauseManager: no Return to Main Menu button was found to copy, so the Backups button was not added.");
            return;
        }

        Button backups = Instantiate(template, template.transform.parent);
        backups.name = "BackupsButton";
        backups.onClick = new Button.ButtonClickedEvent();
        backups.onClick.AddListener(OpenBackups);
        backups.transform.SetSiblingIndex(template.transform.GetSiblingIndex());
        TMP_Text label = backups.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "Backups";
    }

    public void ReturnToMainMenu()
    {
        //Debug.Log("Main Menu");
        IsPaused = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene("MainMenu");
    }
}
