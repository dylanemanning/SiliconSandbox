using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// The Controls settings page. Each rebinding is checked against the other controls
/// by a <see cref="KeybindDraft"/> and saved as soon as it is accepted, like the Video
/// and Accessibility pages. Restore defaults resets every control.
/// </summary>
public class ControlsKeybindsMenu : MonoBehaviour
{
    private static readonly string[] SuppressedNavigationPaths =
        { "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d" };

    /// <summary>
    /// True while the menu is waiting for a new binding, and until the input that set
    /// it is released, so other systems (such as Pause) ignore that press.
    /// </summary>
    public static bool IsCapturingInput => capturingMenu != null;
    private static ControlsKeybindsMenu capturingMenu;

    private readonly Dictionary<ControlAction, Button> bindingButtons = new Dictionary<ControlAction, Button>();
    private Button downButton;
    private Button resetWireButton;
    private TMP_Text bindingFeedback;
    private Button restoreDefaultsButton;
    private Button exitButton;
    private MenuTraversal menuTraversal;
    private KeybindDraft draft;
    private ControlAction? rebinding;
    private bool ignoreInputThisFrame;
    private bool waitingForRelease;
    private bool visualsBound;
    private GameObject inputBlocker;
    private GameObject selectionBeforeCapture;
    private InputAction suppressedNavigation;
    private readonly List<int> suppressedNavigationBindings = new List<int>();

    private void Awake()
    {
        EnsureBound();
    }

    private void OnEnable()
    {
        // Switching settings tabs re-enables the page.
        EnsureBound();
        if (draft == null) draft = new KeybindDraft();
        RefreshLabels();
        SuppressWasdNavigation();
    }

    /// <summary>Called whenever the settings menu opens: show the saved controls.</summary>
    public void Initialize()
    {
        EnsureBound();
        ReloadSavedBindings();
    }

    private void EnsureBound()
    {
        if (visualsBound) return;
        BindVisuals();
        visualsBound = true;
    }

    private void Update()
    {
        if (waitingForRelease)
        {
            if (!AnyInputHeld()) EndCapture();
            return;
        }
        if (!rebinding.HasValue) return;
        if (ignoreInputThisFrame)
        {
            ignoreInputThisFrame = false;
            return;
        }

        ControlAction action = rebinding.Value;
        // Escape cancels, except for Pause, whose default is Escape.
        if (action != ControlAction.Pause && KeybindSettings.WasPressedThisFrame(Key.Escape))
        {
            StopRebinding("");
            return;
        }

        bool chord = KeybindSettings.AllowsModifiers(action);
        if (TryGetPressedMouseButton(out int mouseButton))
            Capture(action, new WireMouseChord { MouseButton = mouseButton }, chord);
        else if (TryGetPressedKey(out Key key, chord))
            Capture(action, new WireMouseChord { Key = key }, chord);
    }

    private void Capture(ControlAction action, WireMouseChord binding, bool chord)
    {
        if (chord)
        {
            binding.Control = WireMouseChord.ControlHeld;
            binding.Shift = WireMouseChord.ShiftHeld;
            binding.Alt = WireMouseChord.AltHeld;
        }

        if (draft.TrySet(action, binding, out string error))
        {
            draft.Save();
            StopRebinding("");
        }
        else
            ShowBindingFeedback(error);
    }

    private void BindVisuals()
    {
        bindingButtons[ControlAction.MoveForward] = FindButton("MoveForwardRow/W Button");
        bindingButtons[ControlAction.MoveBackward] = FindButton("MoveBackwardRow/S Button");
        bindingButtons[ControlAction.MoveLeft] = FindButton("MoveLeftRow/A Button");
        bindingButtons[ControlAction.MoveRight] = FindButton("MoveRightRow/D Button");
        bindingButtons[ControlAction.Place] = FindButton("PlaceRow/Right ClickButton");
        bindingButtons[ControlAction.Break] = FindButton("BreakRow/Left ClickButton");
        bindingButtons[ControlAction.Pause] = FindButton("PauseRow/EscapeButton");
        bindingButtons[ControlAction.Jump] = FindButton("JumpRow/SpaceButton");
        downButton = FindButton("FlyDownRow/ShiftButton");
        bindingButtons[ControlAction.Crouch] = downButton;

        Button interactButton = FindButton("InteractRow/InteractButton");
        if (interactButton == null) interactButton = CreateKeyRow("InteractRow", "Interact", "InteractButton");
        bindingButtons[ControlAction.Interact] = interactButton;
        Button sprintButton = FindButton("SprintRow/SprintButton");
        if (sprintButton == null) sprintButton = CreateKeyRow("SprintRow", "Sprint", "SprintButton");
        bindingButtons[ControlAction.Sprint] = sprintButton;
        bindingButtons[ControlAction.ManualWire] = AddRow("ManualWireRow", "Manual wire (click or drag)", "ManualWireButton");
        bindingButtons[ControlAction.DeleteWireRun] = AddRow("DeleteWireRunRow", "Delete wire run", "DeleteWireRunButton");
        bindingButtons[ControlAction.SignalVisibility] = AddRow("SignalVisibilityRow", "Toggle signal labels", "SignalVisibilityButton");
        bindingButtons[ControlAction.InventorySelect] = AddRow("InventorySelectRow", "Inventory select (double-click / drag)", "InventorySelectButton");
        bindingButtons[ControlAction.InventoryQuickSelect] = AddRow("InventoryQuickSelectRow", "Inventory quick select", "InventoryQuickSelectButton");
        resetWireButton = AddRow("ResetWireBindingsRow", "Wire and inventory controls", "ResetWireBindingsButton");
        SetRowCaption(bindingButtons[ControlAction.Jump], "Jump / Fly (Double Tap)");
        SetRowCaption(downButton, "Crouch / Descend while flying");

        foreach (Button bindingButton in bindingButtons.Values) FitRow(bindingButton);
        FitRow(resetWireButton);
        SetLabel(resetWireButton, "Restore defaults");
        AddListener(resetWireButton, RestoreWireAndInventoryDefaults);
        foreach (var pair in bindingButtons)
        {
            ControlAction action = pair.Key;
            AddListener(pair.Value, () => BeginRebinding(action));
        }

        CompactRows();
        CreateBindingFeedback();
        restoreDefaultsButton = FindButton("RestoreDefaultsButton");
        exitButton = FindButton("ExitButton");
        menuTraversal = FindFirstObjectByType<MenuTraversal>();
        SetLabel(restoreDefaultsButton, "Restore defaults");
        SetSettingsActionButtonSize(restoreDefaultsButton);
        SetSettingsActionButtonSize(exitButton);
        AddListener(restoreDefaultsButton, RestoreAllDefaults);
        AddListener(exitButton, ExitControls);
    }

    // Matches the Video and Accessibility pages' footer buttons.
    private static void SetSettingsActionButtonSize(Button button)
    {
        if (button == null) return;

        LayoutElement layout = button.GetComponent<LayoutElement>();
        if (layout == null) layout = button.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = 300f;
        layout.preferredHeight = 50f;

        RectTransform buttonRect = button.GetComponent<RectTransform>();
        buttonRect.sizeDelta = new Vector2(300f, 50f);

        TMP_Text buttonText = button.GetComponentInChildren<TMP_Text>(true);
        if (buttonText != null) buttonText.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // The row container has a fixed height; tighten its spacing so every row keeps a
    // usable height after the runtime rows (Interact, Sprint, wire and inventory) are added.
    private void CompactRows()
    {
        if (downButton == null) return;
        var layout = downButton.transform.parent.parent.GetComponent<VerticalLayoutGroup>();
        if (layout == null) return;
        int rows = layout.transform.childCount;
        if (rows > 13) layout.spacing = Mathf.Min(layout.spacing, 3f);
    }

    private Button CreateKeyRow(string rowName, string caption, string buttonName)
    {
        if (downButton == null) return null;
        Transform template = downButton.transform.parent;
        GameObject row = Instantiate(template.gameObject, template.parent);
        row.name = rowName;
        row.transform.SetSiblingIndex(template.GetSiblingIndex() + 1);
        Button button = row.GetComponentInChildren<Button>(true);
        button.name = buttonName;
        button.onClick = new Button.ButtonClickedEvent();
        SetRowCaption(button, caption);
        return button;
    }

    private Button AddRow(string rowName, string caption, string buttonName)
    {
        if (downButton == null) return null;
        Transform template = downButton.transform.parent;
        Transform row = template.parent.Find(rowName);
        if (row == null)
        {
            row = Instantiate(template.gameObject, template.parent).transform;
            row.name = rowName;
        }
        Button button = row.GetComponentInChildren<Button>(true);
        if (button == null) return null;
        button.name = buttonName;
        button.onClick = new Button.ButtonClickedEvent();
        SetRowCaption(button, caption);
        return button;
    }

    private static void SetRowCaption(Button button, string caption)
    {
        if (button == null) return;
        foreach (TMP_Text label in button.transform.parent.GetComponentsInChildren<TMP_Text>(true))
        {
            if (!label.transform.IsChildOf(button.transform)) label.text = caption;
        }
    }

    /// <summary>
    /// Gives every row the same caption and button layout. The scene's caption is a
    /// narrow box, so captions left at that size wrap into a stack of lines.
    /// </summary>
    private static void FitRow(Button button)
    {
        if (button == null) return;
        foreach (TMP_Text label in button.transform.parent.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.transform.IsChildOf(button.transform)) continue;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(.56f, 1);
            rect.offsetMin = new Vector2(12, 0);
            rect.offsetMax = new Vector2(-12, 0);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }
    }

    private Button FindButton(string path)
    {
        Transform buttonTransform = transform.Find("RuntimeKeybindsPrototype/" + path);
        Button button = buttonTransform == null ? null : buttonTransform.GetComponent<Button>();
        if (button != null) return button;

        string buttonName = path.Substring(path.LastIndexOf('/') + 1);
        foreach (Button childButton in GetComponentsInChildren<Button>(true))
        {
            if (childButton.name == buttonName) return childButton;
        }

        return null;
    }

    private void ExitControls()
    {
        CancelCapture();
        if (PauseManager.TryCloseSettings()) return;
        if (menuTraversal != null) menuTraversal.closeSettings();
    }

    private void ReloadSavedBindings()
    {
        CancelCapture();
        draft = new KeybindDraft();
        ShowBindingFeedback("");
        RefreshLabels();
    }

    private void RestoreAllDefaults() => RestoreDefaults(KeybindSettings.AllActions);

    private void RestoreWireAndInventoryDefaults() => RestoreDefaults(KeybindSettings.WireAndInventoryActions);

    // Restores the given controls together and saves them, or changes nothing if a
    // default would clash with a control that is not being restored.
    private void RestoreDefaults(IEnumerable<ControlAction> actions)
    {
        CancelCapture();
        if (draft.TryRestoreDefaults(actions, out string error))
        {
            draft.Save();
            ShowBindingFeedback("Defaults restored.");
        }
        else
            ShowBindingFeedback(error);
        RefreshLabels();
    }

    private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null) button.onClick.AddListener(action);
    }

    private void BeginRebinding(ControlAction action)
    {
        if (IsCapturingInput && capturingMenu != this) return;
        RefreshLabels();
        rebinding = action;
        waitingForRelease = false;
        ignoreInputThisFrame = true;
        BeginCapture();
        SetLabel(bindingButtons[action], "Press a binding...");
        string cancel = action == ControlAction.Pause ? "" : " Escape cancels.";
        ShowBindingFeedback(KeybindSettings.AllowsModifiers(action)
            ? "Press a key or mouse button; hold modifiers." + cancel
            : "Press a key or mouse button." + cancel);
    }

    private void StopRebinding(string feedback)
    {
        rebinding = null;
        // Keep blocking menu clicks and the Pause key until the captured input is released.
        waitingForRelease = true;
        ShowBindingFeedback(feedback);
        RefreshLabels();
    }

    // While capturing, mouse clicks and keyboard navigation must not reach the menu:
    // the click that sets a binding would otherwise also press the button under the cursor.
    private void BeginCapture()
    {
        capturingMenu = this;
        EnsureInputBlocker();
        if (inputBlocker != null)
        {
            inputBlocker.transform.SetAsLastSibling();
            inputBlocker.SetActive(true);
        }
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null)
        {
            selectionBeforeCapture = eventSystem.currentSelectedGameObject;
            eventSystem.SetSelectedGameObject(null);
        }
    }

    private void EndCapture()
    {
        waitingForRelease = false;
        if (inputBlocker != null) inputBlocker.SetActive(false);
        if (capturingMenu == this) capturingMenu = null;
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null && selectionBeforeCapture != null && selectionBeforeCapture.activeInHierarchy)
            eventSystem.SetSelectedGameObject(selectionBeforeCapture);
        selectionBeforeCapture = null;
    }

    private void CancelCapture()
    {
        rebinding = null;
        ignoreInputThisFrame = false;
        if (capturingMenu == this || waitingForRelease) EndCapture();
    }

    private void EnsureInputBlocker()
    {
        if (inputBlocker != null) return;
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;
        inputBlocker = new GameObject("RebindInputBlocker", typeof(RectTransform), typeof(Image));
        inputBlocker.transform.SetParent(canvas.rootCanvas.transform, false);
        var rect = (RectTransform)inputBlocker.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = inputBlocker.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = true;
        inputBlocker.SetActive(false);
    }

    /// <summary>
    /// The UI's default Navigate action moves the selection with W, A, S and D as well as
    /// the arrow keys. On this page those letters are controls being assigned, so only
    /// the arrow keys navigate while it is open.
    /// </summary>
    private void SuppressWasdNavigation()
    {
        RestoreNavigation();
        InputSystemUIInputModule module = EventSystem.current != null
            ? EventSystem.current.GetComponent<InputSystemUIInputModule>()
            : FindFirstObjectByType<InputSystemUIInputModule>();
        InputAction move = module != null && module.move != null ? module.move.action : null;
        if (move == null) return;

        for (int i = 0; i < move.bindings.Count; i++)
        {
            string path = move.bindings[i].path;
            if (System.Array.IndexOf(SuppressedNavigationPaths, path) < 0) continue;
            move.ApplyBindingOverride(i, "");
            suppressedNavigationBindings.Add(i);
        }
        suppressedNavigation = move;
    }

    private void RestoreNavigation()
    {
        if (suppressedNavigation != null)
            foreach (int index in suppressedNavigationBindings)
                suppressedNavigation.RemoveBindingOverride(index);
        suppressedNavigation = null;
        suppressedNavigationBindings.Clear();
    }

    private void RefreshLabels()
    {
        if (draft == null) return;
        foreach (var pair in bindingButtons)
            SetLabel(pair.Value, FormatBinding(draft[pair.Key]));
    }

    private void OnDisable()
    {
        CancelCapture();
        RestoreNavigation();
        ShowBindingFeedback("");
        RefreshLabels();
    }

    private void OnDestroy()
    {
        if (capturingMenu == this) capturingMenu = null;
        if (inputBlocker != null) Destroy(inputBlocker);
    }

    private void CreateBindingFeedback()
    {
        Transform parent = transform.Find("RuntimeKeybindsPrototype");
        if (parent == null) parent = transform;
        var feedbackObject = new GameObject("WireBindingFeedback", typeof(RectTransform), typeof(TextMeshProUGUI));
        feedbackObject.transform.SetParent(parent, false);
        bindingFeedback = feedbackObject.GetComponent<TMP_Text>();
        TMP_Text source = downButton == null ? null : downButton.GetComponentInChildren<TMP_Text>(true);
        if (source != null) bindingFeedback.font = source.font;
        bindingFeedback.fontSize = 24;
        bindingFeedback.alignment = TextAlignmentOptions.Center;
        bindingFeedback.color = Color.white;
        bindingFeedback.raycastTarget = false;
        RectTransform rect = bindingFeedback.rectTransform;
        rect.anchorMin = new Vector2(.05f, .07f);
        rect.anchorMax = new Vector2(.95f, .12f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void ShowBindingFeedback(string message)
    {
        if (bindingFeedback != null) bindingFeedback.text = message;
    }

    private static void SetLabel(Button button, string value)
    {
        if (button == null) return;
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = value;
    }

    private static string FormatBinding(WireMouseChord binding)
    {
        if (binding.IsMouse || binding.HasModifiers) return binding.ToString();
        return binding.Key == Key.Space ? "Space" : binding.Key.ToString().ToUpperInvariant();
    }

    private static bool AnyInputHeld()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.isPressed) return true;
        for (int button = 0; button < WireMouseChord.MouseButtonCount; button++)
            if (KeybindSettings.IsMouseButtonPressed(button)) return true;
        return false;
    }

    private static bool TryGetPressedMouseButton(out int button)
    {
        for (button = 0; button < WireMouseChord.MouseButtonCount; button++)
            if (KeybindSettings.WasMouseButtonPressedThisFrame(button)) return true;
        button = -1;
        return false;
    }

    private static bool TryGetPressedKey(out Key key, bool skipModifiers = false)
    {
        key = Key.None;
        if (Keyboard.current == null) return false;

        foreach (var keyControl in Keyboard.current.allKeys)
        {
            if (keyControl == null) continue;
            if (skipModifiers && KeybindSettings.IsModifier(keyControl.keyCode)) continue;
            if (keyControl.wasPressedThisFrame)
            {
                key = keyControl.keyCode;
                return true;
            }
        }

        return false;
    }
}
