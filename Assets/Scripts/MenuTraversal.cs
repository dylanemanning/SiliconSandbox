using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
// using System.Drawing;

public class MenuTraversal : MonoBehaviour
{
    public const int MaxWorldNameCharacters = 20;

    [Header("Panels")]
    public GameObject mainMenuPanel;
    public GameObject LoadPanel;
    public GameObject CreatePanel;
    public GameObject settingsPanel;
    public GameObject settingsControlsPanel;
    public GameObject settingsVideoPanel;
    // public GameObject settingsAudioPanel;
    public GameObject settingsAccessibilityPanel;
    public GameObject settingsTabButtons;

    [Header("Styling")]
    public MainMenuStyler menuStyler;

    [Header("Scene")]
    public string gameplaySceneName = "SampleScene";
    public TMP_InputField worldNameInput;
    public GameObject duplicateWorldNameMessage; 
    public Transform savedWorldContainer;
    public Button savedWorldButtonPrefab;
    public GameObject noSavedWorldMessage;
    private readonly List<GameObject> generatedWorldRows = new List<GameObject>();
    private ScrollRect loadScrollRect;
    private RectTransform loadViewport;
    private GameObject deleteConfirmationPanel;
    private string pendingDeleteWorldName;

    private void Start()
    {
        EnsureStyler();
        ResolveSettingsControlsPanel();
        InitializeVideoSettingsMenu();
        InitializeAccessibilitySettingsMenu();

        mainMenuPanel.SetActive(true);
        LoadPanel.SetActive(false);
        CreatePanel.SetActive(false);
        settingsPanel.SetActive(false);

        if (duplicateWorldNameMessage != null) duplicateWorldNameMessage.SetActive(false);
        if (worldNameInput != null) worldNameInput.onValueChanged.AddListener(ValidateWorldNameLength);

        if (settingsControlsPanel != null && settingsControlsPanel.GetComponent<ControlsKeybindsMenu>() == null)
        {
            settingsControlsPanel.AddComponent<ControlsKeybindsMenu>();
        }

        if (menuStyler != null)
        {
            menuStyler.Apply();
        }

        string loadError = WorldSaveSystem.ConsumePendingLoadError();
        if (!string.IsNullOrWhiteSpace(loadError)) ShowWorldNameError(loadError);

        // The pause menu's Backups button comes back here with the world to show.
        string backupsWorld = WorldBackupsPanel.ConsumePendingWorldName();
        if (!string.IsNullOrWhiteSpace(backupsWorld))
        {
            openLoad();
            OpenBackups(backupsWorld);
        }
    }

    // Shows the Backups panel (WorldBackupsPanel) for one saved world.
    public void OpenBackups(string worldName)
    {
        if (string.IsNullOrWhiteSpace(worldName) || LoadPanel == null) return;
        CloseDeleteConfirmation();
        WorldBackupsPanel.Show(
            LoadPanel.transform,
            worldName,
            savedWorldButtonPrefab,
            worldNameInput,
            menuStyler,
            () =>
            {
                PopulateSavedWorlds();
                if (menuStyler != null) menuStyler.Apply();
            });
    }

    private void EnsureStyler()
    {
        if (menuStyler == null)
        {
            menuStyler = GetComponentInChildren<MainMenuStyler>(true);
        }

        if (menuStyler == null)
        {
            menuStyler = FindFirstObjectByType<MainMenuStyler>();
        }
    }

    private void ResolveSettingsControlsPanel()
    {
        if (settingsControlsPanel != null) return;

        GameObject controlsPage = GameObject.Find("ControlsPage");
        if (controlsPage != null)
        {
            settingsControlsPanel = controlsPage;
        }
    }

    public void startGame()
    {
        WorldSaveSystem.PendingWorldName = "World";
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void createWorld()
    {
        string[] savedWorldNames = WorldSaveSystem.GetSavedWorldNames();
        
        string worldName = worldNameInput == null ? "World" : worldNameInput.text.Trim();
        worldName = string.IsNullOrWhiteSpace(worldName) ? "World" : worldName;
        if (worldName.Length > MaxWorldNameCharacters)
        {
            ShowWorldNameError($"Limit: {MaxWorldNameCharacters} characters");
            return;
        }
        if (string.Equals(worldName, WorldSaveSystem.TutorialWorldName, System.StringComparison.OrdinalIgnoreCase))
        {
            ShowWorldNameError("This world name is reserved");
            return;
        }
        if (savedWorldNames.Contains(worldName)) {
            if (worldNameInput != null) worldNameInput.text = "";
            ShowWorldNameError("World Name Already Exists");
            return;
        }
        if (duplicateWorldNameMessage != null) duplicateWorldNameMessage.SetActive(false);
        WorldSaveSystem.PendingWorldName = worldName;
        SceneManager.LoadScene(gameplaySceneName);
    }

    private void ShowWorldNameError(string message)
    {
        if (duplicateWorldNameMessage == null) return;
        TMP_Text errorLabel = duplicateWorldNameMessage.GetComponent<TMP_Text>();
        if (errorLabel != null) errorLabel.text = message;
        duplicateWorldNameMessage.SetActive(true);
    }

    private void ValidateWorldNameLength(string value)
    {
        if (value.Length > MaxWorldNameCharacters)
        {
            ShowWorldNameError($"Limit: {MaxWorldNameCharacters} characters");
        }
        else if (duplicateWorldNameMessage != null)
        {
            duplicateWorldNameMessage.SetActive(false);
        }
    }

    public void loadWorld(string worldName)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return;
        WorldSaveSystem.PendingWorldName = worldName;
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void openLoad()
    {
        EnsureStyler();
        mainMenuPanel.SetActive(false);
        LoadPanel.SetActive(true);
        ConfigureLoadScroll();
        PopulateSavedWorlds();

        if (menuStyler != null)
        {
            menuStyler.Apply();
        }
    }

    private void PopulateSavedWorlds()
    {
        // Color deleteColor = new Color(0.72f, 0.24f, 0.22f, 1f);

        foreach (GameObject row in generatedWorldRows)
        {
            if (row != null) Destroy(row);
        }
        generatedWorldRows.Clear();

        string[] savedWorldNames = WorldSaveSystem.GetSavedWorldNames();
        GameObject emptyMessage = noSavedWorldMessage;
        if (emptyMessage == null && LoadPanel != null)
        {
            Transform messageTransform = LoadPanel.transform.Find("NoProjectError");
            if (messageTransform != null) emptyMessage = messageTransform.gameObject;
        }

        if (emptyMessage != null) emptyMessage.SetActive(savedWorldNames.Length == 0);
        if (savedWorldContainer == null || savedWorldButtonPrefab == null) return;

        foreach (string worldName in savedWorldNames)
        {
            GameObject row = new GameObject(
                $"SavedWorldRow_{worldName}",
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup),
                typeof(LayoutElement)
            );
            row.transform.SetParent(savedWorldContainer, false);

            HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 8f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            float rowHeight = Mathf.Max(
                75f,
                LayoutUtility.GetPreferredHeight(savedWorldButtonPrefab.GetComponent<RectTransform>())
            );
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.sizeDelta = new Vector2(0f, rowHeight);
            LayoutElement rowLayoutElement = row.GetComponent<LayoutElement>();
            rowLayoutElement.minHeight = rowHeight;
            rowLayoutElement.preferredHeight = rowHeight;
            rowLayoutElement.flexibleHeight = 0f;

            Button loadButton = Instantiate(savedWorldButtonPrefab, row.transform);
            loadButton.name = "LoadWorldButton";
            LayoutElement loadLayout = loadButton.GetComponent<LayoutElement>();
            if (loadLayout == null) loadLayout = loadButton.gameObject.AddComponent<LayoutElement>();
            loadLayout.minHeight = rowHeight;
            loadLayout.flexibleWidth = 1f;
            loadLayout.preferredHeight = rowHeight;
            loadLayout.flexibleHeight = 0f;

            TMP_Text label = loadButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = worldName;
            loadButton.onClick.AddListener(() => loadWorld(worldName));

            Button backupsButton = Instantiate(savedWorldButtonPrefab, row.transform);
            backupsButton.name = "BackupsWorldButton";
            LayoutElement backupsLayout = backupsButton.GetComponent<LayoutElement>();
            if (backupsLayout == null) backupsLayout = backupsButton.gameObject.AddComponent<LayoutElement>();
            backupsLayout.minHeight = rowHeight;
            backupsLayout.minWidth = 150f;
            backupsLayout.preferredWidth = 250f;
            backupsLayout.flexibleWidth = 0f;
            backupsLayout.preferredHeight = rowHeight;
            backupsLayout.flexibleHeight = 0f;
            TMP_Text backupsLabel = backupsButton.GetComponentInChildren<TMP_Text>(true);
            if (backupsLabel != null) backupsLabel.text = "Backups";
            backupsButton.onClick.AddListener(() => OpenBackups(worldName));

            Button copyButton = Instantiate(savedWorldButtonPrefab, row.transform);
            copyButton.name = "CopyWorldButton";
            LayoutElement copyLayout = copyButton.GetComponent<LayoutElement>();
            if (copyLayout == null) copyLayout = copyButton.gameObject.AddComponent<LayoutElement>();
            copyLayout.minHeight = rowHeight;
            copyLayout.minWidth = 52f;
            copyLayout.preferredWidth = 52f;
            copyLayout.flexibleWidth = 0f;
            copyLayout.preferredHeight = rowHeight;
            copyLayout.flexibleHeight = 0f;

            ColorBlock copyColors = copyButton.colors;
            copyColors.normalColor = new Color(0.25f, 0.43f, 0.58f, 1f);
            copyColors.highlightedColor = new Color(0.34f, 0.55f, 0.72f, 1f);
            copyColors.selectedColor = copyColors.highlightedColor;
            copyButton.colors = copyColors;

            TMP_Text copyLabel = copyButton.GetComponentInChildren<TMP_Text>(true);
            if (copyLabel != null)
            {
                copyLabel.text = string.Empty;
                copyLabel.raycastTarget = false;
            }
            Image copyBackground = copyButton.GetComponent<Image>();
            if (copyBackground != null) copyBackground.color = copyColors.normalColor;
            CreateCopyIconOutline(copyButton.transform, new Vector2(-3f, 3f));
            CreateCopyIconOutline(copyButton.transform, new Vector2(3f, -3f));
            copyButton.onClick.AddListener(() => CopySavedWorld(worldName));

            Button deleteButton = Instantiate(savedWorldButtonPrefab, row.transform);
            ColorBlock deleteColors = deleteButton.colors;
            deleteButton.name = "DeleteWorldButton";
            deleteColors.normalColor = Color.red;
            deleteColors.highlightedColor = new Color(1f, 0.45f, 0.4f, 1f);
            deleteColors.selectedColor = deleteColors.highlightedColor;
            deleteButton.colors = deleteColors;
            LayoutElement deleteLayout = deleteButton.GetComponent<LayoutElement>();
            if (deleteLayout == null) deleteLayout = deleteButton.gameObject.AddComponent<LayoutElement>();
            deleteLayout.minHeight = rowHeight;
            deleteLayout.minWidth = 52f;
            deleteLayout.preferredWidth = 52f;
            deleteLayout.flexibleWidth = 0f;
            deleteLayout.preferredHeight = rowHeight;
            deleteLayout.flexibleHeight = 0f;

            TMP_Text deleteLabel = deleteButton.GetComponentInChildren<TMP_Text>(true);
            if (deleteLabel != null) deleteLabel.text = "X";
            Image deleteBackground = deleteButton.GetComponent<Image>();
            if (deleteBackground != null) deleteBackground.color = new Color(0.72f, 0.24f, 0.22f, 1f);
            deleteButton.onClick.AddListener(() => ShowDeleteConfirmation(worldName));

            generatedWorldRows.Add(row);
        }

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)savedWorldContainer);
        if (loadScrollRect != null) loadScrollRect.verticalNormalizedPosition = 1f;
    }
    /**/

    private void CreateCopyIconOutline(Transform parent, Vector2 center)
    {
        Color iconColor = Color.white;
        const float width = 15f;
        const float height = 19f;
        const float thickness = 2f;
        CreateCopyIconBar(parent, iconColor, center + new Vector2(0f, height * 0.5f), new Vector2(width, thickness));
        CreateCopyIconBar(parent, iconColor, center + new Vector2(0f, -height * 0.5f), new Vector2(width, thickness));
        CreateCopyIconBar(parent, iconColor, center + new Vector2(-width * 0.5f, 0f), new Vector2(thickness, height));
        CreateCopyIconBar(parent, iconColor, center + new Vector2(width * 0.5f, 0f), new Vector2(thickness, height));
    }

    private void CreateCopyIconBar(Transform parent, Color color, Vector2 position, Vector2 size)
    {
        GameObject bar = new GameObject(
            "CopyIconBar",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        bar.transform.SetParent(parent, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0.5f, 0.5f);
        barRect.anchorMax = new Vector2(0.5f, 0.5f);
        barRect.anchoredPosition = position;
        barRect.sizeDelta = size;
        Image barImage = bar.GetComponent<Image>();
        barImage.color = color;
        barImage.raycastTarget = false;
    }

    private void CopySavedWorld(string sourceWorldName)
    {
        if (!TryGetNextCopyWorldName(sourceWorldName, WorldSaveSystem.GetSavedWorldNames(), out string copyWorldName, out string error))
        {
            Debug.LogError($"Could not copy world '{sourceWorldName}': {error}");
            ShowCopyError(error);
            return;
        }

        if (!WorldSaveSystem.TryCopySavedWorld(sourceWorldName, copyWorldName, out error))
        {
            Debug.LogError($"Could not copy world '{sourceWorldName}': {error}");
            ShowCopyError(error);
            return;
        }

        PopulateSavedWorlds();
        if (menuStyler != null) menuStyler.Apply();
    }

    private static bool TryGetNextCopyWorldName(
        string sourceWorldName,
        IEnumerable<string> savedWorldNames,
        out string copyWorldName,
        out string error)
    {
        copyWorldName = null;
        error = null;
        if (string.IsNullOrWhiteSpace(sourceWorldName))
        {
            error = "The source world name is invalid.";
            return false;
        }

        string baseName = sourceWorldName;
        string suffixSeparator = "_";
        int highestNumber = 1;

        int underscoreIndex = sourceWorldName.LastIndexOf('_');
        if (underscoreIndex >= 0 &&
            TryParsePositiveSuffix(sourceWorldName.Substring(underscoreIndex + 1), out int underscoredNumber))
        {
            baseName = sourceWorldName.Substring(0, underscoreIndex);
            highestNumber = underscoredNumber;
        }
        else
        {
            int digitStart = sourceWorldName.Length;
            while (digitStart > 0 && char.IsDigit(sourceWorldName[digitStart - 1])) digitStart--;
            if (digitStart < sourceWorldName.Length)
            {
                string trailingNumber = sourceWorldName.Substring(digitStart);
                if (!TryParsePositiveSuffix(trailingNumber, out highestNumber))
                {
                    error = "The world name's numeric suffix is too large to increment.";
                    return false;
                }

                baseName = sourceWorldName.Substring(0, digitStart);
                suffixSeparator = string.Empty;
            }
        }

        foreach (string savedWorldName in savedWorldNames)
        {
            if (string.IsNullOrEmpty(savedWorldName) ||
                !savedWorldName.StartsWith(baseName + suffixSeparator, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string suffix = savedWorldName.Substring((baseName + suffixSeparator).Length);
            if (TryParsePositiveSuffix(suffix, out int existingNumber) && existingNumber > highestNumber)
            {
                highestNumber = existingNumber;
            }
        }

        if (highestNumber == int.MaxValue)
        {
            error = "No higher copy number is available for this world.";
            return false;
        }

        copyWorldName = baseName + suffixSeparator + (highestNumber + 1).ToString(CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryParsePositiveSuffix(string value, out int number)
    {
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
            number > 0;
    }

    private void ShowCopyError(string message)
    {
        if (LoadPanel == null || savedWorldButtonPrefab == null) return;
        CloseDeleteConfirmation();

        deleteConfirmationPanel = new GameObject(
            "CopyWorldError",
            typeof(RectTransform),
            typeof(Image)
        );
        deleteConfirmationPanel.transform.SetParent(LoadPanel.transform, false);
        deleteConfirmationPanel.transform.SetAsLastSibling();

        RectTransform overlayRect = deleteConfirmationPanel.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image overlayImage = deleteConfirmationPanel.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.68f);
        overlayImage.raycastTarget = true;

        GameObject dialog = new GameObject("ErrorDialog", typeof(RectTransform), typeof(Image));
        dialog.transform.SetParent(deleteConfirmationPanel.transform, false);
        RectTransform dialogRect = dialog.GetComponent<RectTransform>();
        dialogRect.anchorMin = new Vector2(0.5f, 0.5f);
        dialogRect.anchorMax = new Vector2(0.5f, 0.5f);
        dialogRect.pivot = new Vector2(0.5f, 0.5f);
        dialogRect.sizeDelta = new Vector2(460f, 190f);
        dialog.GetComponent<Image>().color = menuStyler != null
            ? menuStyler.panelBackground
            : new Color(0.2f, 0.2f, 0.2f, 1f);

        TMP_Text textTemplate = savedWorldButtonPrefab.GetComponentInChildren<TMP_Text>(true);
        if (textTemplate != null)
        {
            TMP_Text errorLabel = Instantiate(textTemplate.gameObject, dialog.transform).GetComponent<TMP_Text>();
            errorLabel.gameObject.name = "CopyErrorMessage";
            errorLabel.text = message;
            errorLabel.alignment = TextAlignmentOptions.Center;
            errorLabel.verticalAlignment = VerticalAlignmentOptions.Middle;
            errorLabel.enableAutoSizing = true;
            errorLabel.fontSizeMin = 14f;
            errorLabel.fontSizeMax = 22f;
            RectTransform errorRect = errorLabel.rectTransform;
            errorRect.anchorMin = new Vector2(0.05f, 0.3f);
            errorRect.anchorMax = new Vector2(0.95f, 0.95f);
            errorRect.offsetMin = Vector2.zero;
            errorRect.offsetMax = Vector2.zero;
        }

        Button closeButton = CreateConfirmationButton(dialog.transform, "OK", "CloseCopyErrorButton");
        RectTransform closeRect = closeButton.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(0.3f, 0.05f);
        closeRect.anchorMax = new Vector2(0.7f, 0.28f);
        closeRect.offsetMin = Vector2.zero;
        closeRect.offsetMax = Vector2.zero;
        closeButton.onClick.AddListener(CloseDeleteConfirmation);
    }
    /**/
    private void ShowDeleteConfirmation(string worldName)
    {
        if (deleteConfirmationPanel != null) Destroy(deleteConfirmationPanel);
        pendingDeleteWorldName = worldName;

        deleteConfirmationPanel = new GameObject(
            "DeleteWorldConfirmation",
            typeof(RectTransform),
            typeof(Image)
        );
        deleteConfirmationPanel.transform.SetParent(LoadPanel.transform, false);
        deleteConfirmationPanel.transform.SetAsLastSibling();

        RectTransform overlayRect = deleteConfirmationPanel.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image overlayImage = deleteConfirmationPanel.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.68f);
        overlayImage.raycastTarget = true;

        GameObject dialog = new GameObject("ConfirmationDialog", typeof(RectTransform), typeof(Image));
        dialog.transform.SetParent(deleteConfirmationPanel.transform, false);
        RectTransform dialogRect = dialog.GetComponent<RectTransform>();
        dialogRect.anchorMin = new Vector2(0.5f, 0.5f);
        dialogRect.anchorMax = new Vector2(0.5f, 0.5f);
        dialogRect.pivot = new Vector2(0.5f, 0.5f);
        dialogRect.sizeDelta = new Vector2(420f, 210f);
        dialog.GetComponent<Image>().color = menuStyler != null
            ? menuStyler.panelBackground
            : new Color(0.2f, 0.2f, 0.2f, 1f);

        TMP_Text textTemplate = savedWorldButtonPrefab.GetComponentInChildren<TMP_Text>(true);
        if (textTemplate != null)
        {
            TMP_Text message = Instantiate(textTemplate.gameObject, dialog.transform).GetComponent<TMP_Text>();
            message.gameObject.name = "ConfirmationMessage";
            int backupCount = WorldBackups.Count(worldName);
            message.text = backupCount == 0
                ? $"Delete '{worldName}'?\nThis save cannot be restored."
                : $"Delete '{worldName}' and its {backupCount} backup{(backupCount == 1 ? "" : "s")}?\nThis cannot be undone.";
            message.alignment = TextAlignmentOptions.Center;
            message.verticalAlignment = VerticalAlignmentOptions.Middle;
            message.textWrappingMode = TextWrappingModes.Normal;
            message.overflowMode = TextOverflowModes.Ellipsis;
            message.enableAutoSizing = true;
            message.fontSize = 24f;
            message.fontSizeMin = 14f;
            message.fontSizeMax = 24f;
            message.color = new Color(146, 146, 146, 255);
            RectTransform messageRect = message.rectTransform;
            messageRect.anchorMin = new Vector2(0.05f, 0.42f);
            messageRect.anchorMax = new Vector2(0.95f, 0.95f);
            messageRect.offsetMin = Vector2.zero;
            messageRect.offsetMax = Vector2.zero;
        }

        GameObject buttonRow = new GameObject(
            "ConfirmationButtons",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup)
        );
        buttonRow.transform.SetParent(dialog.transform, false);
        RectTransform buttonRowRect = buttonRow.GetComponent<RectTransform>();
        buttonRowRect.anchorMin = new Vector2(0.12f, 0.08f);
        buttonRowRect.anchorMax = new Vector2(0.88f, 0.4f);
        buttonRowRect.offsetMin = Vector2.zero;
        buttonRowRect.offsetMax = Vector2.zero;

        HorizontalLayoutGroup buttonRowLayout = buttonRow.GetComponent<HorizontalLayoutGroup>();
        buttonRowLayout.spacing = 12f;
        buttonRowLayout.childAlignment = TextAnchor.MiddleCenter;
        buttonRowLayout.childControlWidth = true;
        buttonRowLayout.childControlHeight = true;
        buttonRowLayout.childForceExpandWidth = true;
        buttonRowLayout.childForceExpandHeight = true;

        Button cancelButton = CreateConfirmationButton(buttonRow.transform, "Cancel", "CancelDeleteButton");
        cancelButton.onClick.AddListener(CancelDeleteConfirmation);

        Button confirmButton = CreateConfirmationButton(buttonRow.transform, "Delete", "ConfirmDeleteButton");
        Image confirmBackground = confirmButton.GetComponent<Image>();
        if (confirmBackground != null) confirmBackground.color = new Color(0.72f, 0.24f, 0.22f, 1f);
        confirmButton.onClick.AddListener(ConfirmDeleteWorld);
    }

    private Button CreateConfirmationButton(Transform parent, string labelText, string objectName)
    {
        Button button = Instantiate(savedWorldButtonPrefab, parent);
        button.name = objectName;
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = labelText;
        return button;
    }

    private void ConfirmDeleteWorld()
    {
        if (WorldSaveSystem.DeleteSavedWorld(pendingDeleteWorldName))
        {
            CloseDeleteConfirmation();
            PopulateSavedWorlds();
            if (menuStyler != null)
            {
                menuStyler.Apply();
            }
        }
    }

    private void CancelDeleteConfirmation()
    {
        CloseDeleteConfirmation();
    }

    private void CloseDeleteConfirmation()
    {
        if (deleteConfirmationPanel != null) Destroy(deleteConfirmationPanel);
        deleteConfirmationPanel = null;
        pendingDeleteWorldName = null;
    }

    private void ConfigureLoadScroll()
    {
        if (LoadPanel == null || savedWorldContainer == null) return;

        RectTransform panelTransform = LoadPanel.GetComponent<RectTransform>();
        RectTransform contentTransform = savedWorldContainer as RectTransform;
        if (panelTransform == null || contentTransform == null) return;

        loadScrollRect = LoadPanel.GetComponent<ScrollRect>();
        if (loadScrollRect == null) loadScrollRect = LoadPanel.AddComponent<ScrollRect>();

        loadScrollRect.horizontal = false;
        loadScrollRect.vertical = true;
        loadScrollRect.movementType = ScrollRect.MovementType.Clamped;
        loadScrollRect.scrollSensitivity = 30f;
        loadViewport = EnsureLoadViewport(panelTransform, contentTransform);
        loadScrollRect.viewport = loadViewport;
        loadScrollRect.content = contentTransform;

        ContentSizeFitter fitter = savedWorldContainer.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = savedWorldContainer.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        VerticalLayoutGroup layout = savedWorldContainer.GetComponent<VerticalLayoutGroup>();
        if (layout != null)
        {
            layout.childForceExpandHeight = false;
            layout.childControlHeight = false;
        }

        CreateLoadScrollbar(loadViewport);
    }

    private RectTransform EnsureLoadViewport(RectTransform panelTransform, RectTransform contentTransform)
    {
        if (loadViewport != null) return loadViewport;

        GameObject viewportObject = new GameObject("LoadViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewportObject.transform.SetParent(panelTransform, false);
        loadViewport = viewportObject.GetComponent<RectTransform>();

        loadViewport.anchorMin = new Vector2(0.5f, 0.5f);
        loadViewport.anchorMax = new Vector2(0.5f, 0.5f);
        loadViewport.pivot = new Vector2(0.5f, 0.5f);
        loadViewport.anchoredPosition = new Vector2(0f, 70f);
        loadViewport.sizeDelta = new Vector2(1000f, 340f);

        Image viewportImage = viewportObject.GetComponent<Image>();
        viewportImage.color = Color.clear;
        viewportImage.raycastTarget = true;

        contentTransform.SetParent(loadViewport, false);
        contentTransform.anchorMin = new Vector2(0f, 1f);
        contentTransform.anchorMax = new Vector2(1f, 1f);
        contentTransform.pivot = new Vector2(0.5f, 1f);
        contentTransform.anchoredPosition = Vector2.zero;
        contentTransform.sizeDelta = new Vector2(0f, 0f);

        return loadViewport;
    }

    private void CreateLoadScrollbar(RectTransform viewportTransform)
    {
        Scrollbar scrollbar = LoadPanel.GetComponentInChildren<Scrollbar>(true);
        if (scrollbar == null)
        {
            GameObject scrollbarObject = new GameObject("LoadScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            scrollbarObject.transform.SetParent(viewportTransform, false);
            RectTransform scrollbarTransform = (RectTransform)scrollbarObject.transform;
            scrollbarTransform.anchorMin = new Vector2(1f, 0f);
            scrollbarTransform.anchorMax = new Vector2(1f, 1f);
            scrollbarTransform.pivot = new Vector2(1f, 0.5f);
            scrollbarTransform.anchoredPosition = new Vector2(-12f, 0f);
            scrollbarTransform.sizeDelta = new Vector2(18f, -180f);

            Image track = scrollbarObject.GetComponent<Image>();
            track.color = new Color(0f, 0f, 0f, 0.35f);

            GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObject.transform.SetParent(scrollbarObject.transform, false);
            RectTransform handleTransform = (RectTransform)handleObject.transform;
            handleTransform.anchorMin = Vector2.zero;
            handleTransform.anchorMax = Vector2.one;
            handleTransform.offsetMin = new Vector2(2f, 2f);
            handleTransform.offsetMax = new Vector2(-2f, -2f);
            handleObject.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.75f);

            scrollbar = scrollbarObject.GetComponent<Scrollbar>();
            scrollbar.targetGraphic = handleObject.GetComponent<Image>();
            scrollbar.handleRect = handleTransform;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
        }

        loadScrollRect.verticalScrollbar = scrollbar;
        loadScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        loadScrollRect.verticalScrollbarSpacing = -3f;
    }

    public void closeLoad()
    {
        CloseDeleteConfirmation();
        if (WorldBackupsPanel.Current != null) WorldBackupsPanel.Current.Close();
        LoadPanel.SetActive(false);
        mainMenuPanel.SetActive(true);
        if (menuStyler != null)
        {
            menuStyler.Apply();
        }
        
    }

    public void openNew()
    {
        EnsureStyler();
        CloseDeleteConfirmation();
        LoadPanel.SetActive(false);
        CreatePanel.SetActive(true);
        if (duplicateWorldNameMessage != null) duplicateWorldNameMessage.SetActive(false);

        if (menuStyler != null)
        {
            menuStyler.Apply();
        }
    }

    public void closeNew()
    {
        CreatePanel.SetActive(false);
        LoadPanel.SetActive(true);
        if (menuStyler != null)
        {
            menuStyler.Apply();
        }
    }

    public void openSettings()
    {
        EnsureStyler();
        mainMenuPanel.SetActive(false);
        settingsPanel.SetActive(true);

        ResolveSettingsControlsPanel();
        InitializeVideoSettingsMenu();
        InitializeAccessibilitySettingsMenu();
        if (settingsControlsPanel != null)
        {
            ControlsKeybindsMenu controlsMenu = settingsControlsPanel.GetComponent<ControlsKeybindsMenu>();
            if (controlsMenu == null) controlsMenu = settingsControlsPanel.AddComponent<ControlsKeybindsMenu>();
            controlsMenu.Initialize();
        }

        OpenSettingsTab("Controls");

        if (menuStyler != null)
        {
            menuStyler.Apply();
        }
    }

    public void closeSettings()
    {
        settingsPanel.SetActive(false);
        mainMenuPanel.SetActive(true);
        if (menuStyler != null)
        {
            menuStyler.Apply();
        }
    }

    public void OpenSettingsTab(string tabName)
    {
        settingsControlsPanel.SetActive(tabName == "Controls");
        settingsVideoPanel.SetActive(tabName == "Video");
        // settingsAudioPanel.SetActive(tabName == "Audio");
        settingsAccessibilityPanel.SetActive(tabName == "Accessibility");
        if (menuStyler != null)
        {
            menuStyler.Apply();
        }
    }

    private void InitializeVideoSettingsMenu()
    {
        if (settingsVideoPanel == null) return;

        VideoSettingsMenu videoSettingsMenu = settingsVideoPanel.GetComponent<VideoSettingsMenu>();
        if (videoSettingsMenu == null)
        {
            videoSettingsMenu = settingsVideoPanel.AddComponent<VideoSettingsMenu>();
        }

        videoSettingsMenu.Initialize();
    }

    private void InitializeAccessibilitySettingsMenu()
    {
        if (settingsAccessibilityPanel == null) return;

        AccessibilitySettingsMenu accessibilitySettingsMenu =
            settingsAccessibilityPanel.GetComponent<AccessibilitySettingsMenu>();
        if (accessibilitySettingsMenu == null)
        {
            accessibilitySettingsMenu = settingsAccessibilityPanel.AddComponent<AccessibilitySettingsMenu>();
        }

        accessibilitySettingsMenu.Initialize();
    }

    public void openControlsTab()
    {
        OpenSettingsTab("Controls");
    }

    public void openVideoTab()
    {
        OpenSettingsTab("Video");
    }

    // public void openAudioTab()
    // {
    //     OpenSettingsTab("Audio");
    // }

    public void openAccessibilityTab()
    {
        OpenSettingsTab("Accessibility");
    }

    public void openTutorial()
    {
        WorldSaveSystem.PendingWorldName = WorldSaveSystem.TutorialWorldName;
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void loadFromFile()
    {
        string worldName = worldNameInput == null ? "World" : worldNameInput.text.Trim();
        worldName = string.IsNullOrWhiteSpace(worldName) ? "World" : worldName;
        if (worldName.Length > MaxWorldNameCharacters)
        {
            ShowWorldNameError($"Limit: {MaxWorldNameCharacters} characters");
            return;
        }
        if (string.Equals(worldName, WorldSaveSystem.TutorialWorldName, System.StringComparison.OrdinalIgnoreCase))
        {
            ShowWorldNameError("This world name is reserved");
            return;
        }
        if (WorldSaveSystem.GetSavedWorldNames().Contains(worldName))
        {
            ShowWorldNameError("World Name Already Exists");
            return;
        }

        string sourcePath;
        try
        {
            sourcePath = WorldFileDialog.OpenWorldFile();
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"Could not open the world file dialog: {exception.Message}");
            ShowWorldNameError("Could not open the world file dialog");
            return;
        }

        if (string.IsNullOrWhiteSpace(sourcePath)) return;
        if (!WorldSaveSystem.TryImportWorld(sourcePath, worldName, out string error))
        {
            Debug.LogError($"Could not import world '{worldName}': {error}");
            ShowWorldNameError(error);
            return;
        }

        if (duplicateWorldNameMessage != null) duplicateWorldNameMessage.SetActive(false);
        WorldSaveSystem.MarkImportedWorldPending(worldName);
        WorldSaveSystem.PendingWorldName = worldName;
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void quitGame()
    {
        Application.Quit();
        Debug.Log("Quit requested"); // shows in editor; quit works in build
    }
}
