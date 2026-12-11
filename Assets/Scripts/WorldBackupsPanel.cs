// WorldBackupsPanel.cs — the Backups screen for one world (PR-2 UI).
//
// Opened from a world's Backups button in the main menu's Load list, or from the
// pause menu (PauseManager.OpenBackups saves, returns to the main menu and sets
// PendingWorldName; MenuTraversal then opens this panel for that world).
//
// Lists the world's backups newest first and offers Create Backup, and per
// backup Restore, Branch and Delete. Restore and Delete ask for confirmation
// (TC-2.3.2); Branch asks for the new world's name (TC-2.4.1). Every result or
// error is shown in the status line (TC-2.2.3).
//
// The whole panel is built in code, like the Load menu's delete confirmation,
// so no scene changes are needed. Button and input-field look comes from the
// templates MenuTraversal passes in (its saved-world button and world-name
// field), so the panel matches the rest of the menu.
//
// The actions are public methods, so PlayMode tests can drive the panel the
// same way the buttons do.

using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WorldBackupsPanel : MonoBehaviour
{
    // The world whose backups the main menu should open once it has loaded.
    // Set by the pause menu's Backups button.
    public static string PendingWorldName { get; set; }

    public static WorldBackupsPanel Current { get; private set; }

    public string WorldName { get; private set; }
    public string StatusMessage { get; private set; }
    public bool StatusIsError { get; private set; }
    public bool IsDialogOpen => dialog != null;
    public string DialogMessage { get; private set; }
    public IReadOnlyList<BackupInfo> Backups => backups;

    private static readonly Color OverlayColor = new Color(0f, 0f, 0f, 0.72f);
    private static readonly Color DangerColor = new Color(0.72f, 0.24f, 0.22f, 1f);
    private static readonly Color ErrorTextColor = new Color(1f, 0.62f, 0.55f, 1f);
    private static readonly Color OkTextColor = new Color(0.62f, 0.92f, 0.72f, 1f);
    private static readonly Color MutedTextColor = new Color(0.78f, 0.82f, 0.84f, 1f);

    private Button buttonTemplate;
    private TMP_InputField inputTemplate;
    private TMP_FontAsset font;
    private Color panelColor = new Color(0.12f, 0.18f, 0.21f, 1f);
    private Action onClosed;

    private RectTransform listContent;
    private TMP_Text statusText;
    private TMP_Text historyText;
    private TMP_Text emptyText;
    private readonly List<GameObject> rows = new List<GameObject>();
    private List<BackupInfo> backups = new List<BackupInfo>();

    private GameObject dialog;
    private Action confirmAction;
    private TMP_InputField branchNameField;
    private TMP_Text dialogErrorText;
    private string pendingBranchBackupId;

    public static string ConsumePendingWorldName()
    {
        string worldName = PendingWorldName;
        PendingWorldName = null;
        return worldName;
    }

    // Builds and shows the panel over `parent` (the Load panel). onClosed runs
    // after Close, so the menu can refresh its world list (a branch adds a world).
    public static WorldBackupsPanel Show(
        Transform parent,
        string worldName,
        Button buttonTemplate,
        TMP_InputField inputTemplate,
        MainMenuStyler styler,
        Action onClosed)
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        if (Current != null) Current.Close(notify: false);

        GameObject root = new GameObject("WorldBackupsPanel", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(parent, false);
        root.transform.SetAsLastSibling();
        Stretch(root.GetComponent<RectTransform>());
        Image overlay = root.GetComponent<Image>();
        overlay.color = OverlayColor;
        overlay.raycastTarget = true;

        WorldBackupsPanel panel = root.AddComponent<WorldBackupsPanel>();
        panel.WorldName = worldName;
        panel.buttonTemplate = buttonTemplate;
        panel.inputTemplate = inputTemplate;
        panel.onClosed = onClosed;
        if (styler != null) panel.panelColor = styler.panelBackground;
        TMP_Text templateText = buttonTemplate != null ? buttonTemplate.GetComponentInChildren<TMP_Text>(true) : null;
        panel.font = templateText != null ? templateText.font : null;

        panel.Build();
        panel.Refresh();
        Current = panel;
        return panel;
    }

    // ---- Actions (the buttons call these) -------------------------------------

    public void CreateBackup()
    {
        BackupResult result = WorldBackups.Create(WorldName, BackupKind.Manual);
        if (result.Success) SetStatus($"Backup created ({Describe(result.Backup.CreatedLocal)}).", false);
        else SetStatus(result.Error, true);
        Refresh();
    }

    public void RequestRestore(string backupId)
    {
        BackupInfo backup = Find(backupId);
        string when = backup != null ? Describe(backup.CreatedLocal) : backupId;
        OpenDialog(
            "ConfirmRestoreDialog",
            $"Restore '{WorldName}' to the backup from {when}?\n" +
            "The world as it is now is backed up first, so you can undo this.",
            "Restore",
            false,
            () => Restore(backupId));
    }

    public void RequestDelete(string backupId)
    {
        BackupInfo backup = Find(backupId);
        string when = backup != null ? Describe(backup.CreatedLocal) : backupId;
        OpenDialog(
            "ConfirmDeleteBackupDialog",
            $"Delete the backup from {when}?\nThis cannot be undone.",
            "Delete",
            true,
            () => Delete(backupId));
    }

    public void RequestBranch(string backupId)
    {
        BackupInfo backup = Find(backupId);
        string when = backup != null ? Describe(backup.CreatedLocal) : backupId;
        pendingBranchBackupId = backupId;
        OpenDialog(
            "BranchDialog",
            $"Make a new world from the backup from {when}.\n'{WorldName}' and its backups stay as they are.",
            "Create World",
            false,
            () => SubmitBranch(branchNameField != null ? branchNameField.text : DefaultBranchName()));

        if (branchNameField != null) branchNameField.text = DefaultBranchName();
    }

    // Used by the Branch dialog's Create World button, and by tests.
    public void SubmitBranch(string newWorldName)
    {
        string backupId = pendingBranchBackupId;
        BackupInfo backup = Find(backupId);
        BackupResult result = WorldBackups.Branch(WorldName, backupId, newWorldName);
        if (!result.Success)
        {
            ShowDialogError(result.Error);
            if (!IsDialogOpen) SetStatus(result.Error, true);
            return;
        }

        CloseDialog();
        string when = backup != null ? Describe(backup.CreatedLocal) : backupId;
        SetStatus($"Created world '{newWorldName.Trim()}' from the backup from {when}. It is in the world list.", false);
        Refresh();
    }

    public void ConfirmDialog()
    {
        Action action = confirmAction;
        if (action == null) return;
        // Branch keeps the dialog open on a bad name; the others close it first.
        if (dialog != null && dialog.name == "BranchDialog")
        {
            action();
            return;
        }

        CloseDialog();
        action();
    }

    public void CancelDialog() => CloseDialog();

    public void Close() => Close(notify: true);

    // ---- Operations --------------------------------------------------------------

    private void Restore(string backupId)
    {
        BackupResult result = WorldBackups.Restore(WorldName, backupId);
        if (result.Success)
        {
            SetStatus(
                $"Restored the backup from {Describe(result.Backup.CreatedLocal)}. " +
                "The previous version was kept as a 'Before restore' backup.",
                false);
        }
        else
        {
            SetStatus(result.Error, true);
        }

        Refresh();
    }

    private void Delete(string backupId)
    {
        BackupResult result = WorldBackups.Delete(WorldName, backupId);
        if (result.Success) SetStatus($"Deleted the backup from {Describe(result.Backup.CreatedLocal)}.", false);
        else SetStatus(result.Error, true);
        Refresh();
    }

    private void Close(bool notify)
    {
        if (Current == this) Current = null;
        Destroy(gameObject);
        if (notify) onClosed?.Invoke();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    private BackupInfo Find(string backupId) => backups.Find(b => b.Id == backupId);

    private string DefaultBranchName()
    {
        const string suffix = " branch";
        int limit = WorldBackups.MaxWorldNameLength;
        for (int number = 1; number < 100; number++)
        {
            string ending = number == 1 ? suffix : suffix + " " + number;
            string stem = WorldName.Trim();
            if (stem.Length + ending.Length > limit) stem = stem.Substring(0, Math.Max(1, limit - ending.Length)).TrimEnd();
            string candidate = stem + ending;
            if (WorldBackups.CheckNewWorldName(candidate) == null) return candidate;
        }

        return string.Empty;
    }

    private static string Describe(DateTime localTime) =>
        localTime.ToString("MMM d, yyyy h:mm:ss tt", CultureInfo.CurrentCulture);

    private static string DescribeSize(long bytes) =>
        bytes < 1024 ? $"{bytes} B" : $"{(bytes / 1024f).ToString("0.#", CultureInfo.CurrentCulture)} KB";

    // ---- Building the panel --------------------------------------------------------

    private void Build()
    {
        GameObject box = new GameObject("BackupsBox", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(transform, false);
        RectTransform boxRect = box.GetComponent<RectTransform>();
        boxRect.anchorMin = new Vector2(0.06f, 0.05f);
        boxRect.anchorMax = new Vector2(0.94f, 0.95f);
        boxRect.offsetMin = Vector2.zero;
        boxRect.offsetMax = Vector2.zero;
        box.GetComponent<Image>().color = panelColor;

        TMP_Text caption = CreateText(box.transform, "BackupsCaption", $"Backups: {WorldName}", 40f, TextAlignmentOptions.Center);
        Place(caption.rectTransform, 0.03f, 0.88f, 0.97f, 0.98f);

        historyText = CreateText(box.transform, "BackupsHistory", string.Empty, 22f, TextAlignmentOptions.Center);
        historyText.color = MutedTextColor;
        Place(historyText.rectTransform, 0.03f, 0.83f, 0.97f, 0.88f);

        RectTransform actions = CreateRow(box.transform, "BackupsActions", 16f);
        Place(actions, 0.2f, 0.74f, 0.8f, 0.82f);
        Button create = CreateButton(actions, "CreateBackupButton", "Create Backup", 0f, CreateBackup);
        create.GetComponent<LayoutElement>().flexibleWidth = 1f;
        Button close = CreateButton(actions, "CloseBackupsButton", "Close", 0f, Close);
        close.GetComponent<LayoutElement>().flexibleWidth = 1f;

        statusText = CreateText(box.transform, "BackupsStatus", string.Empty, 22f, TextAlignmentOptions.Center);
        Place(statusText.rectTransform, 0.03f, 0.67f, 0.97f, 0.74f);

        // Scrolling list of backups.
        GameObject scroll = new GameObject("BackupsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        scroll.transform.SetParent(box.transform, false);
        RectTransform scrollRect = scroll.GetComponent<RectTransform>();
        Place(scrollRect, 0.03f, 0.03f, 0.97f, 0.66f);
        scroll.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.18f);

        GameObject viewport = new GameObject("BackupsViewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(scroll.transform, false);
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        Stretch(viewportRect);

        GameObject content = new GameObject(
            "BackupsContent",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        listContent = content.GetComponent<RectTransform>();
        listContent.anchorMin = new Vector2(0f, 1f);
        listContent.anchorMax = new Vector2(1f, 1f);
        listContent.pivot = new Vector2(0.5f, 1f);
        listContent.offsetMin = Vector2.zero;
        listContent.offsetMax = Vector2.zero;
        VerticalLayoutGroup listLayout = content.GetComponent<VerticalLayoutGroup>();
        listLayout.spacing = 8f;
        listLayout.padding = new RectOffset(10, 10, 10, 10);
        listLayout.childControlWidth = true;
        listLayout.childControlHeight = true;
        listLayout.childForceExpandWidth = true;
        listLayout.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scrollView = scroll.GetComponent<ScrollRect>();
        scrollView.viewport = viewportRect;
        scrollView.content = listContent;
        scrollView.horizontal = false;
        scrollView.vertical = true;
        scrollView.movementType = ScrollRect.MovementType.Clamped;
        scrollView.scrollSensitivity = 30f;

        emptyText = CreateText(
            box.transform,
            "BackupsEmpty",
            "No backups yet. A backup is made each time you open this world, every 5 minutes while you play, " +
            "and whenever you press Create Backup.",
            24f,
            TextAlignmentOptions.Center);
        emptyText.color = MutedTextColor;
        Place(emptyText.rectTransform, 0.08f, 0.2f, 0.92f, 0.5f);
    }

    // Rebuilds the list from disk.
    public void Refresh()
    {
        backups = WorldBackups.List(WorldName);

        BranchInfo branch = WorldBackups.GetBranchInfo(WorldName);
        historyText.text = branch == null
            ? string.Empty
            : $"Branched from '{branch.SourceWorld}' (backup from {Describe(branch.SourceBackupUtc.ToLocalTime())})";

        foreach (GameObject row in rows) Discard(row);
        rows.Clear();

        foreach (BackupInfo backup in backups) rows.Add(CreateBackupRow(backup));
        emptyText.gameObject.SetActive(backups.Count == 0);
        statusText.text = StatusMessage ?? string.Empty;
        statusText.color = StatusIsError ? ErrorTextColor : OkTextColor;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
    }

    private GameObject CreateBackupRow(BackupInfo backup)
    {
        RectTransform row = CreateRow(listContent, "BackupRow_" + backup.Id, 10f);
        LayoutElement rowLayout = row.gameObject.AddComponent<LayoutElement>();
        rowLayout.minHeight = 64f;
        rowLayout.preferredHeight = 64f;

        string details = backup.IsValid
            ? $"{Describe(backup.CreatedLocal)}   ·   {WorldBackups.DescribeKind(backup.Kind)}   ·   " +
              $"{backup.BlockCount} blocks   ·   {DescribeSize(backup.SizeBytes)}"
            : $"{Describe(backup.CreatedLocal)}   ·   Damaged: {backup.Error}";
        TMP_Text text = CreateText(row, "BackupDetails", details, 22f, TextAlignmentOptions.MidlineLeft);
        text.color = backup.IsValid ? Color.white : ErrorTextColor;
        LayoutElement textLayout = text.gameObject.AddComponent<LayoutElement>();
        textLayout.flexibleWidth = 1f;
        textLayout.minWidth = 200f;

        string id = backup.Id;
        Button restore = CreateButton(row, "RestoreBackupButton", "Restore", 150f, () => RequestRestore(id));
        restore.interactable = backup.IsValid;
        Button branch = CreateButton(row, "BranchBackupButton", "Branch", 150f, () => RequestBranch(id));
        branch.interactable = backup.IsValid;
        Button delete = CreateButton(row, "DeleteBackupButton", "Delete", 130f, () => RequestDelete(id));
        Tint(delete, DangerColor);

        return row.gameObject;
    }

    private void OpenDialog(string objectName, string message, string confirmLabel, bool dangerous, Action onConfirm)
    {
        CloseDialog();
        confirmAction = onConfirm;
        DialogMessage = message;

        dialog = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        dialog.transform.SetParent(transform, false);
        dialog.transform.SetAsLastSibling();
        Stretch(dialog.GetComponent<RectTransform>());
        Image shade = dialog.GetComponent<Image>();
        shade.color = OverlayColor;
        shade.raycastTarget = true;

        bool askName = objectName == "BranchDialog";
        GameObject box = new GameObject("DialogBox", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(dialog.transform, false);
        RectTransform boxRect = box.GetComponent<RectTransform>();
        boxRect.anchorMin = new Vector2(0.5f, 0.5f);
        boxRect.anchorMax = new Vector2(0.5f, 0.5f);
        boxRect.pivot = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(640f, askName ? 380f : 260f);
        box.GetComponent<Image>().color = panelColor;

        TMP_Text messageText = CreateText(box.transform, "DialogMessage", message, 24f, TextAlignmentOptions.Center);
        Place(messageText.rectTransform, 0.05f, askName ? 0.62f : 0.42f, 0.95f, 0.95f);

        branchNameField = null;
        if (askName && inputTemplate != null)
        {
            branchNameField = Instantiate(inputTemplate, box.transform);
            branchNameField.name = "BranchNameInput";
            branchNameField.onValueChanged = new TMP_InputField.OnChangeEvent();
            branchNameField.onEndEdit = new TMP_InputField.SubmitEvent();
            branchNameField.onSubmit = new TMP_InputField.SubmitEvent();
            branchNameField.onSelect = new TMP_InputField.SelectionEvent();
            branchNameField.onDeselect = new TMP_InputField.SelectionEvent();
            branchNameField.characterLimit = WorldBackups.MaxWorldNameLength;
            branchNameField.gameObject.SetActive(true);
            branchNameField.interactable = true;
            Place((RectTransform)branchNameField.transform, 0.12f, 0.42f, 0.88f, 0.6f);
        }

        dialogErrorText = CreateText(box.transform, "DialogError", string.Empty, 20f, TextAlignmentOptions.Center);
        dialogErrorText.color = ErrorTextColor;
        Place(dialogErrorText.rectTransform, 0.05f, askName ? 0.3f : 0.36f, 0.95f, askName ? 0.41f : 0.43f);

        RectTransform buttons = CreateRow(box.transform, "DialogButtons", 12f);
        Place(buttons, 0.12f, 0.06f, 0.88f, askName ? 0.27f : 0.34f);
        Button cancel = CreateButton(buttons, "DialogCancelButton", "Cancel", 0f, CancelDialog);
        cancel.GetComponent<LayoutElement>().flexibleWidth = 1f;
        Button confirm = CreateButton(buttons, "DialogConfirmButton", confirmLabel, 0f, ConfirmDialog);
        confirm.GetComponent<LayoutElement>().flexibleWidth = 1f;
        if (dangerous) Tint(confirm, DangerColor);

        if (branchNameField != null)
        {
            branchNameField.Select();
            branchNameField.ActivateInputField();
        }
    }

    private void ShowDialogError(string message)
    {
        if (dialogErrorText != null) dialogErrorText.text = message;
    }

    private void CloseDialog()
    {
        Discard(dialog);
        dialog = null;
        confirmAction = null;
        branchNameField = null;
        dialogErrorText = null;
        DialogMessage = null;
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
        if (statusText != null)
        {
            statusText.text = message ?? string.Empty;
            statusText.color = isError ? ErrorTextColor : OkTextColor;
        }
    }

    // ---- UI helpers ---------------------------------------------------------------

    // Destroy only happens at the end of the frame; detaching first means a
    // replaced row or dialog is gone from the hierarchy straight away.
    private static void Discard(GameObject target)
    {
        if (target == null) return;
        target.SetActive(false);
        target.transform.SetParent(null, false);
        Destroy(target);
    }

    private Button CreateButton(Transform parent, string objectName, string label, float width, Action onClick)
    {
        Button button;
        if (buttonTemplate != null)
        {
            button = Instantiate(buttonTemplate, parent);
            button.onClick = new Button.ButtonClickedEvent();
        }
        else
        {
            GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            buttonObject.GetComponent<Image>().color = new Color(0.82f, 0.88f, 0.83f, 1f);
            button = buttonObject.GetComponent<Button>();
            TMP_Text caption = CreateText(buttonObject.transform, "Text", label, 24f, TextAlignmentOptions.Center);
            caption.color = new Color(0.196f, 0.196f, 0.196f, 1f);
            Stretch(caption.rectTransform);
        }

        button.name = objectName;
        button.interactable = true;
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.text = label;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 26f;
        }

        LayoutElement layout = button.GetComponent<LayoutElement>();
        if (layout == null) layout = button.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = 56f;
        layout.preferredHeight = 56f;
        layout.flexibleHeight = 0f;
        layout.minWidth = width;
        layout.preferredWidth = width;
        layout.flexibleWidth = 0f;

        button.onClick.AddListener(() => onClick());
        return button;
    }

    private static void Tint(Button button, Color color)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = color;
        colors.highlightedColor = Color.Lerp(color, Color.white, 0.25f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = Color.Lerp(color, Color.black, 0.25f);
        button.colors = colors;
    }

    private TMP_Text CreateText(Transform parent, string objectName, string text, float size, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI label = textObject.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12f;
        label.fontSizeMax = size;
        label.alignment = alignment;
        label.color = Color.white;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform CreateRow(Transform parent, string objectName, float spacing)
    {
        GameObject row = new GameObject(objectName, typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(parent, false);
        HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        return row.GetComponent<RectTransform>();
    }

    private static void Place(RectTransform rect, float minX, float minY, float maxX, float maxY)
    {
        rect.anchorMin = new Vector2(minX, minY);
        rect.anchorMax = new Vector2(maxX, maxY);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rect) => Place(rect, 0f, 0f, 1f, 1f);
}
